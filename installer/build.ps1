param(
    [ValidateSet('x86', 'x64')][string[]]$Architectures = @('x86', 'x64'),
    [ValidateSet('zh-CN', 'en-US')][string[]]$Culture = @('zh-CN'),
    [string]$ArtifactsPath
)

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $project = 'src/DiskBeat/DiskBeat.csproj'
    $version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version
    $wix = 'artifacts/.wix/wix.exe'
    $wixVersion = '4.0.6'
    if (!(Test-Path $wix)) {
        dotnet tool install wix --version $wixVersion --tool-path artifacts/.wix --allow-roll-forward
        if ($LASTEXITCODE) { throw 'WiX tool installation failed.' }
    }
    $ui = "WixToolset.UI.wixext/$wixVersion"
    & $wix extension list $ui | Out-Null
    if ($LASTEXITCODE) {
        & $wix extension add $ui
        if ($LASTEXITCODE) { throw 'WiX UI extension installation failed.' }
    }

    foreach ($arch in $Architectures) {
        $payload = "publish/$version/win-$arch"
        $profile = 'Win' + $arch.ToUpperInvariant()
        $options = @()
        if ($ArtifactsPath) { $options = @('--artifacts-path', "$ArtifactsPath/$arch") }
        dotnet publish $project -c Release -p:PublishProfile=$profile -o $payload @options
        if ($LASTEXITCODE) { throw "Publish failed: $arch" }

        # Check the bundled apphost, not just the installer metadata.
        $file = [IO.BinaryReader]::new([IO.File]::OpenRead((Resolve-Path "$payload/DiskBeat.exe")))
        try {
            $file.BaseStream.Position = 0x3c
            $file.BaseStream.Position = $file.ReadInt32()
            if ($file.ReadUInt32() -ne 0x4550) { throw "Invalid PE header for $arch" }
            $machine = $file.ReadUInt16()
            if ($machine -ne @{ x86 = 0x014c; x64 = 0x8664 }[$arch]) { throw "Wrong PE architecture for $arch" }
        } finally { $file.Dispose() }

        foreach ($language in $Culture) {
            $suffix = if ($language -eq 'en-US') { '-en-US' } else { '' }
            $msi = "publish/DiskBeat-$version-win-$arch$suffix.msi"
            & $wix build installer/DiskBeat.wxs -arch $arch -ext $ui -culture $language -loc "installer/$language.wxl" `
                -d "Version=$version" -d "Payload=$payload" -pdbtype none -out $msi
            if ($LASTEXITCODE) { throw "Installer build failed: $arch $language" }
            Get-FileHash $msi -Algorithm SHA256
        }
    }
} finally { Pop-Location }
