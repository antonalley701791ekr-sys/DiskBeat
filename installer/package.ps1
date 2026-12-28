#requires -Version 7.0
# Build from a clean Git checkout. Nothing here writes to GitHub or installs the app.
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $version = ([xml](Get-Content src/DiskBeat/DiskBeat.csproj -Raw)).Project.PropertyGroup.Version
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a numeric release version.' }
    $commit = git rev-parse --verify HEAD
    if ($LASTEXITCODE -or !$commit) { throw 'A Git checkout is required.' }
    $changes = git status --porcelain
    if ($LASTEXITCODE -or $changes) { throw 'Commit or set aside local changes before packaging.' }
    $release = "publish/$version/release"
    if (Test-Path -LiteralPath $release) { throw "Refusing to replace $release." }

    # Isolate obj/bin, even when the system clock or an old cache is ahead of HEAD.
    $work = "artifacts/package/$([guid]::NewGuid().ToString('N'))"
    $stage = (New-Item -ItemType Directory -Path "$work/dist").FullName
    & "$PSScriptRoot/build.ps1" -Culture zh-CN,en-US -ArtifactsPath "$work/build"
    $wix = 'artifacts/.wix/wix.exe'
    foreach ($arch in 'x64','x86') {
        $stem = "DiskBeat-$version-win-$arch"
        $exe = Get-Item -LiteralPath "publish/$version/win-$arch/DiskBeat.exe"
        if ($exe.VersionInfo.ProductVersion -ne "$version+$commit") { throw "Stale $arch executable." }
        $inputs = @('DiskBeat.exe','LICENSE','licenses/DotNet.txt','licenses/DotNet-ThirdParty.txt','licenses/NAudio.txt')
        $hashes = @{}
        $zipPath = "$stage/$stem-portable.zip"
        $zip = [IO.Compression.ZipFile]::Open($zipPath, 'Create')
        try {
            foreach ($name in $inputs) {
                $source = if ($name -eq 'DiskBeat.exe') { $exe.FullName } else { Convert-Path -LiteralPath $name }
                $hashes[$name] = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $source, $name) | Out-Null
            }
        } finally { $zip.Dispose() }
        $zip = [IO.Compression.ZipFile]::OpenRead($zipPath)
        try {
            if (Compare-Object $inputs $zip.Entries.FullName) { throw "Unexpected contents of $zipPath." }
            foreach ($entry in $zip.Entries) {
                $stream = $entry.Open()
                try {
                    $actual = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
                    if ($actual -ne $hashes[$entry.FullName]) { throw "ZIP payload mismatch: $($entry.FullName)" }
                } finally { $stream.Dispose() }
            }
        } finally { $zip.Dispose() }

        foreach ($suffix in '','-en-US') {
            $msi = "$stem$suffix.msi"
            $lang = if ($suffix) { '1033' } else { '2052' }
            Copy-Item -LiteralPath "publish/$msi" -Destination $stage
            $extract = "$work/$stem$suffix"
            & $wix msi decompile "$stage/$msi" -x $extract -o "$extract/content.wxs"
            if ($LASTEXITCODE) { throw "Cannot extract $msi." }
            $meta = ([xml](Get-Content -LiteralPath "$extract/content.wxs" -Raw)).Wix.Package
            if ($meta.Version -ne $version -or $meta.Language -ne $lang -or $meta.Name -ne 'DiskBeat') {
                throw "Incorrect metadata: $msi"
            }
            $files = Get-ChildItem -LiteralPath "$extract/File" -File | Get-FileHash -Algorithm SHA256
            if ((Compare-Object @($hashes.Values) $files.Hash) -or
                (Get-FileHash -LiteralPath "$extract/File/DiskBeatExe").Hash -ne $hashes['DiskBeat.exe']) {
                throw "MSI payload mismatch: $msi"
            }
        }
        Write-Host "Verified $arch ZIP and both MSI payloads at $commit"
    }

    & "$PSScriptRoot/test-msi.ps1" -Directory $stage
    $head = git rev-parse --verify HEAD
    $changes = git status --porcelain
    if ($LASTEXITCODE -or $changes -or $head -ne $commit) { throw 'Source changed during packaging.' }
    $packages = Get-ChildItem -LiteralPath $stage -File | Sort-Object Name
    if ($packages.Count -ne 6) { throw 'Expected exactly six packages.' }
    # The public download tables must match the actual ZIPs, localized MSIs and manifest.
    $download = "https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v$version"
    foreach ($readme in 'README.md','README.en.md') {
        $text = Get-Content -LiteralPath $readme -Raw
        foreach ($asset in ($packages.Name + 'SHA256SUMS.txt')) {
            if (!$text.Contains("]($download/$asset)")) { throw "Missing download in ${readme}: $asset" }
        }
    }
    Write-Host 'Verified both README download tables against the release files.'
    $sums = foreach ($file in $packages) {
        "{0}  {1}" -f (Get-FileHash -LiteralPath $file.FullName).Hash.ToLowerInvariant(), $file.Name
    }
    New-Item -ItemType Directory -Path $release | Out-Null
    $packages | Copy-Item -Destination $release
    Set-Content -LiteralPath "$release/SHA256SUMS.txt" -Value (($sums -join "`n") + "`n") -Encoding ascii -NoNewline
    Write-Host "Ready: $release"
} finally { Pop-Location }
