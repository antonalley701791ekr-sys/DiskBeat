#requires -Version 7.0
# Default: query MSI databases read-only. Never install on a contributor's machine.
param(
    [string]$Directory = (Join-Path $PSScriptRoot '../publish'),
    [switch]$HostedLifecycle
)
$ErrorActionPreference = 'Stop'
if ($HostedLifecycle -and ($env:GITHUB_ACTIONS -ne 'true' -or $env:DISKBEAT_RUNNER -ne 'github-hosted' -or
    $env:RUNNER_OS -ne 'Windows' -or !$env:RUNNER_TEMP)) {
    throw 'Installation tests require a disposable GitHub-hosted Windows runner.'
}

$version = ([xml](Get-Content "$PSScriptRoot/../src/DiskBeat/DiskBeat.csproj" -Raw)).Project.PropertyGroup.Version
$upgrade = '{980CBED3-23B9-47DF-A1BE-CAFB289B3B63}'
$installer = New-Object -ComObject WindowsInstaller.Installer

function Read-Field($Database, [string]$Query) {
    $view = $Database.OpenView($Query)
    try {
        [void]$view.Execute()
        $record = $view.Fetch()
        if ($null -ne $record) { return $record.StringData(1) }
    } finally { [void]$view.Close() }
}

# Check the actual tables Windows Installer executes, not the WiX source or its decompiled approximation.
function Test-Database($Path, $Template) {
    $db = $installer.OpenDatabase($Path, 0)
    if ($db.SummaryInformation(0).Property(7) -ne $Template -or
        (Read-Field $db "SELECT ``Value`` FROM ``Property`` WHERE ``Property``='ProductVersion'") -ne $version -or
        (Read-Field $db "SELECT ``Value`` FROM ``Property`` WHERE ``Property``='UpgradeCode'") -ne $upgrade -or
        (Read-Field $db "SELECT ``Value`` FROM ``Property`` WHERE ``Property``='ALLUSERS'")) {
        throw "Unexpected platform, language, version, upgrade family or install scope: $Path"
    }
    $sequence = @{}
    foreach ($action in 'InstallInitialize','RemoveExistingProducts','InstallFiles','InstallFinalize') {
        $sequence[$action] = [int](Read-Field $db "SELECT ``Sequence`` FROM ``InstallExecuteSequence`` WHERE ``Action``='$action'")
    }
    if (!(0 -lt $sequence.InstallInitialize -and $sequence.InstallInitialize -lt $sequence.RemoveExistingProducts -and
        $sequence.RemoveExistingProducts -lt $sequence.InstallFiles -and $sequence.InstallFiles -lt $sequence.InstallFinalize)) {
        throw "Previous version must be removed inside the rollback boundary before copying files: $Path"
    }
    $launch = Read-Field $db "SELECT ``Condition`` FROM ``ControlEvent`` WHERE ``Dialog_``='ExitDialog' AND ``Control_``='Finish' AND ``Event``='DoAction' AND ``Argument``='LaunchDiskBeat'"
    if ($launch -ne 'NOT Installed AND WIXUI_EXITDIALOGOPTIONALCHECKBOX = 1' -or
        (Read-Field $db "SELECT ``Target`` FROM ``CustomAction`` WHERE ``Action``='LaunchDiskBeat'") -ne '--settings' -or
        (Read-Field $db "SELECT ``Sequence`` FROM ``InstallExecuteSequence`` WHERE ``Action``='LaunchDiskBeat'")) {
        throw "Launch must respect the Finish checkbox, never during a silent install: $Path"
    }
    $code = Read-Field $db "SELECT ``Value`` FROM ``Property`` WHERE ``Property``='ProductCode'"
    if (!$code -or [guid]$code -eq [guid]::Empty) { throw "Missing product identity: $Path" }
    return $code
}

$packages = @{}
foreach ($arch in 'x86','x64') {
    foreach ($culture in 'en-US','zh-CN') {
        $suffix = if ($culture -eq 'en-US') { '-en-US' } else { '' }
        $platform = if ($arch -eq 'x86') { 'Intel' } else { 'x64' }
        $language = if ($culture -eq 'en-US') { 1033 } else { 2052 }
        $file = Get-Item -LiteralPath "$Directory/DiskBeat-$version-win-$arch$suffix.msi"
        $code = Test-Database $file.FullName "$platform;$language"
        $packages["$arch-$culture"] = @{ Path = $file.FullName; Code = $code; Arch = $arch }
    }
}
if (($packages.Values.Code | Sort-Object -Unique).Count -ne 4) { throw 'MSI variants must have distinct product codes.' }
Write-Host "PASS: four $version MSI databases, per-user scope, upgrade sequencing and UI-only launch."
if (!$HostedLifecycle) { return }

$default = Join-Path $env:LOCALAPPDATA 'DiskBeat'
$custom = Join-Path $env:RUNNER_TEMP 'DiskBeat test 中文'
$profileFile = Join-Path $default 'settings.json'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'DiskBeat.lnk'
$key = 'HKCU:\Software\DiskBeat'
if (@($installer.RelatedProducts($upgrade)).Count -or (Test-Path $key) -or (Test-Path $default) -or
    (Test-Path $custom) -or (Test-Path $shortcut) -or (Get-Process DiskBeat -ErrorAction SilentlyContinue)) {
    throw 'Refusing to touch pre-existing DiskBeat state.'
}

function Invoke-Setup($Package, $Operation, $Folder) {
    $log = Join-Path $env:RUNNER_TEMP "DiskBeat-$($Package.Code)-$Operation.log"
    $arguments = @("/$Operation", ('"{0}"' -f $Package.Path), '/qn', '/norestart', '/L*v', ('"{0}"' -f $log))
    if ($Folder) { $arguments += ('INSTALLFOLDER="{0}"' -f $Folder) }
    $process = Start-Process "$env:SystemRoot\System32\msiexec.exe" -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 0) { throw "Windows Installer /$Operation failed: $($process.ExitCode)" }
    if (Get-Process DiskBeat -ErrorAction SilentlyContinue) { throw 'Silent operation launched the desktop app.' }
}

function Test-Installed($Name, $Expected, [switch]$Move) {
    $package = $packages[$Name]
    Invoke-Setup $package 'i' $(if ($Move) { $Expected })
    $products = @($installer.RelatedProducts($upgrade))
    if ($products.Count -ne 1 -or $products[0] -ne $package.Code) { throw "Incorrect installed product after $Name" }
    $folder = Get-ItemPropertyValue -LiteralPath $key -Name InstallPath
    if ($folder.TrimEnd('\') -ne $Expected) { throw "Incorrect install path after $Name" }
    $exe = Join-Path $Expected 'DiskBeat.exe'
    $source = Join-Path $Directory "$version/win-$($package.Arch)/DiskBeat.exe"
    if ((Get-FileHash -LiteralPath $exe).Hash -ne (Get-FileHash -LiteralPath $source).Hash) { throw "Incorrect executable after $Name" }
    if (!(Test-Path -LiteralPath $shortcut -PathType Leaf)) { throw "Missing shortcut after $Name" }
    # WScript.Shell converts target paths through the ANSI code page. Read the
    # Unicode link via Explorer so non-ASCII install folders survive unchanged.
    $shell = New-Object -ComObject Shell.Application
    $menu = $shell.NameSpace([Environment]::GetFolderPath('Programs'))
    $link = $menu.ParseName('DiskBeat.lnk').GetLink()
    if ($link.Path -ne $exe -or $link.Arguments -ne '--settings') {
        throw "Broken Start menu shortcut after ${Name}: expected '$exe --settings', got '$($link.Path) $($link.Arguments)'"
    }
    if ((Get-FileHash -LiteralPath $profileFile).Hash -ne $profileHash) { throw "Profile changed after $Name" }
    Write-Host "PASS: $Name, one product, expected directory, executable, shortcut and intact settings."
}

# Simulate an existing portable profile. All files live on the disposable runner.
New-Item -ItemType Directory -Path $default | Out-Null
Set-Content -LiteralPath $profileFile -Value '{"DiskBand":true,"VirtualDriveCount":3}' -Encoding utf8NoBOM
$profileHash = (Get-FileHash -LiteralPath $profileFile).Hash
Test-Installed 'x86-en-US' $default
Test-Installed 'x86-zh-CN' $custom -Move
if (Test-Path "$default/DiskBeat.exe") { throw 'Old executable left behind after relocation.' }
Test-Installed 'x64-en-US' $custom
Test-Installed 'x64-zh-CN' $custom
Invoke-Setup $packages['x64-zh-CN'] 'x' $null
if (@($installer.RelatedProducts($upgrade)).Count -or (Test-Path $shortcut) -or (Test-Path "$custom/DiskBeat.exe") -or
    (Get-ItemPropertyValue -LiteralPath $key -Name InstallPath -ErrorAction SilentlyContinue) -or
    (Get-FileHash -LiteralPath $profileFile).Hash -ne $profileHash) { throw 'Uninstall left installed state or changed user settings.' }
Write-Host 'PASS: silent uninstall removed app and shortcut without deleting settings.'
