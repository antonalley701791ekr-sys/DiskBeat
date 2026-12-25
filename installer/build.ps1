param([ValidateSet('x86', 'x64')][string[]]$Architectures = @('x86', 'x64'))

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $project = 'src/DiskBeat/DiskBeat.csproj'
    $version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version
    $wix = 'artifacts/.wix/wix.exe'
    if (!(Test-Path $wix)) {
        dotnet tool install wix --version 4.0.6 --tool-path artifacts/.wix --allow-roll-forward
        if ($LASTEXITCODE) { throw 'WiX tool installation failed.' }
    }

    foreach ($arch in $Architectures) {
        $payload = "publish/$version/win-$arch"
        $msi = "publish/DiskBeat-$version-win-$arch.msi"
        $profile = 'Win' + $arch.ToUpperInvariant()
        dotnet publish $project -c Release -p:PublishProfile=$profile -o $payload
        if ($LASTEXITCODE) { throw "Publish failed: $arch" }

        # Check the bundled apphost, not just the installer metadata.
        $file = [IO.BinaryReader]::new([IO.File]::OpenRead((Resolve-Path "$payload/DiskBeat.exe")))
        try {
            $file.BaseStream.Position = 0x3c
            $file.BaseStream.Position = $file.ReadInt32() + 4
            $machine = $file.ReadUInt16()
            if ($machine -ne @{ x86 = 0x014c; x64 = 0x8664 }[$arch]) { throw "Wrong PE architecture for $arch" }
        } finally { $file.Dispose() }

        & $wix build installer/DiskBeat.wxs -arch $arch -d "Version=$version" -d "Payload=$payload" -pdbtype none -out $msi
        if ($LASTEXITCODE) { throw "Installer build failed: $arch" }
        Get-FileHash $msi -Algorithm SHA256
    }
} finally { Pop-Location }
