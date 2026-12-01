[CmdletBinding()]
param(
    [string]$Dotnet = 'dotnet',
    [switch]$SkipKitBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$kit = Join-Path $root 'dist\SurfaceSalesKitFall2026-NVIDIA-arm64'
$payload = Join-Path $root 'dist\Ultra24Setup-payload'
$output = Join-Path $root 'dist\Ultra24Setup'
$exeName = 'SurfaceSalesKitFall2026-Ultra24-Toolkit-Setup.exe'
if (-not $SkipKitBuild) {
    & (Join-Path $PSScriptRoot 'Build-Kit.ps1') -Package NVIDIA-arm64 -Dotnet $Dotnet
    if ($LASTEXITCODE -ne 0) { throw 'The NVIDIA ARM64 package did not build.' }
}
foreach ($required in 'SurfaceSalesKitFall2026.exe', 'SurfaceSalesKitFall2026.pri', 'App.xbf', 'Install-Shortcut.ps1', 'Assets\AppIcon.ico') {
    if (-not (Test-Path (Join-Path $kit $required))) { throw "The published kit is missing $required." }
}
New-Item -ItemType Directory -Force $payload, $output | Out-Null
$archive = Join-Path $payload 'kit.zip'
if (Test-Path $archive) { Remove-Item -LiteralPath $archive -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($kit, $archive, [IO.Compression.CompressionLevel]::Optimal, $false)
$commit = & git -C $root rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw 'Could not identify the application source commit.' }
$files = @(Get-ChildItem $kit -Recurse -File | Sort-Object FullName | ForEach-Object {
    [ordered]@{
        path = $_.FullName.Substring($kit.Length + 1)
        length = $_.Length
        sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
})
$manifest = [ordered]@{
    sourceCommit = $commit.Trim()
    version = (Get-Item (Join-Path $kit 'SurfaceSalesKitFall2026.exe')).VersionInfo.ProductVersion.Split('+')[0]
    payloadSha256 = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    files = $files
}
$manifest | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $payload 'manifest.json') -Encoding UTF8
& $Dotnet publish (Join-Path $PSScriptRoot 'Ultra24Setup\Ultra24Setup.csproj') -c Release -r win-arm64 `
    --self-contained true "-p:PayloadDirectory=$payload" -o $output --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'The setup executable did not build.' }
$exe = Join-Path $output $exeName
$checks = Start-Process $exe -ArgumentList '--self-test' -Wait -PassThru -NoNewWindow
if ($checks.ExitCode -ne 0) { throw 'The setup target/placement checks failed.' }
$verify = Start-Process $exe -ArgumentList '--verify-payload' -Wait -PassThru -NoNewWindow
if ($verify.ExitCode -ne 0) { throw 'The embedded setup payload failed verification.' }
$hash = Get-FileHash -LiteralPath $exe -Algorithm SHA256
"$($hash.Hash.ToLowerInvariant())  $exeName" | Set-Content (Join-Path $output "$exeName.sha256") -Encoding ASCII
Write-Host "SETUP OK: $exe ($([math]::Round((Get-Item $exe).Length / 1MB, 1)) MB)"
