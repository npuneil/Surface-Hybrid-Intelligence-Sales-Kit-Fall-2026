<#
.SYNOPSIS
    Publishes the Surface Hybrid Intelligence Sales Kit, one self-contained folder per processor type.

.DESCRIPTION
    1. Publishes a self-contained Release build per runtime to dist\SurfaceSalesKit-<runtime>\, so a Surface needs no
       .NET or Windows App SDK install. Publishing a runtime first removes its old folder and zip.
    2. Adds Install-Shortcut and Test-Kit (each with a .cmd for double-click use) and the README next to the app.
    3. Starts each published app (under emulation for the other processor type): lists its sample devices, then opens its
       window on a sample device and checks every page through UI Automation, without taking focus.
    4. With -Zip, writes dist\SurfaceSalesKit-<runtime>-<version>.zip as well.

    win-arm64 is for Snapdragon and NVIDIA RTX Spark Surfaces; win-x64 is for Intel Surfaces.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Kit.ps1 -Zip
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Kit.ps1 -Runtime win-x64 -Dotnet C:\tools\dotnet\dotnet.exe
#>
[CmdletBinding()]
param(
    [ValidateSet('win-arm64', 'win-x64')]
    [string[]]$Runtime = @('win-arm64', 'win-x64'),
    [string]$Out,
    [string]$Dotnet,
    [switch]$Zip,
    [switch]$SkipStartCheck
)

$ErrorActionPreference = 'Stop'
trap {
    Write-Host "BUILD FAILED: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src\SalesKit\SalesKit.csproj'
if (-not $Out) { $Out = Join-Path $root 'dist' }
$Out = [IO.Path]::GetFullPath($Out)

function Find-Dotnet {
    $candidates = @()
    if ($Dotnet) { $candidates += $Dotnet }
    $onPath = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($onPath) { $candidates += $onPath.Source }
    if ($env:DOTNET_ROOT) { $candidates += Join-Path $env:DOTNET_ROOT 'dotnet.exe' }
    $candidates += (Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'), (Join-Path $env:ProgramFiles 'dotnet\dotnet.exe')
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path $candidate)) {
            $sdks = & $candidate --list-sdks 2>$null
            if ($sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 10 }) { return $candidate }
        }
    }
    throw 'No .NET 10 SDK found. Install it from https://dot.net, or pass -Dotnet <path to dotnet.exe>.'
}

function Get-KitVersion {
    $match = Select-String -Path $project -Pattern '<Version>([^<]+)</Version>' | Select-Object -First 1
    if ($match) { return $match.Matches[0].Groups[1].Value }
    return '0.0.0'
}

function Assert-NotRunningFrom([string]$folder) {
    $running = Get-Process -Name SurfaceSalesKit -ErrorAction SilentlyContinue | Where-Object {
        try { $_.Path -and $_.Path.StartsWith($folder, [StringComparison]::OrdinalIgnoreCase) } catch { $false }
    }
    if ($running) { throw "The kit is running from $folder (PID $(@($running.Id) -join ', ')). Close it and run this again." }
}

function Copy-KitFiles([string]$target) {
    foreach ($script in 'Install-Shortcut.ps1', 'Test-Kit.ps1') {
        Copy-Item (Join-Path $PSScriptRoot $script) $target -Force
        # Double-clicked (no arguments), the window stays open so the result can be read.
        $cmd = (@(
            '@echo off'
            "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"%~dp0$script`" %*"
            'set "KIT_EXIT=%ERRORLEVEL%"'
            'if "%~1"=="" pause'
            'exit /b %KIT_EXIT%'
        ) -join "`r`n") + "`r`n"
        [IO.File]::WriteAllText((Join-Path $target ([IO.Path]::ChangeExtension($script, '.cmd'))), $cmd, (New-Object Text.ASCIIEncoding))
    }
    Copy-Item (Join-Path $root 'README.md') $target -Force
}

function Test-StartCheck([string]$rid, [string]$exePath) {
    $folder = Split-Path $exePath -Parent
    foreach ($required in 'SurfaceSalesKit.pri', 'App.xbf', 'Microsoft.UI.Xaml.Controls.pri') {
        if (-not (Test-Path (Join-Path $folder $required))) { throw "The published $rid kit is missing $required, so its window can't open." }
    }
    $report = Join-Path $env:TEMP "saleskit-list-$rid.json"
    if (Test-Path $report) { Remove-Item $report -Force }
    $process = Start-Process $exePath -ArgumentList '--list-profiles', '--report', "`"$report`"" -Wait -PassThru -WindowStyle Hidden
    if ($process.ExitCode -ne 0 -or -not (Test-Path $report)) { throw "The published $rid app did not start cleanly (exit $($process.ExitCode))." }
    $count = @((Get-Content $report -Raw | ConvertFrom-Json).profiles).Count
    Remove-Item $report -Force
    if ($count -lt 1) { throw "The published $rid app listed no sample devices." }

    # Opens the window on a sample device (no models, no focus taken) and checks every page through UI Automation.
    $shots = Join-Path $env:TEMP "saleskit-ui-$rid"
    if (Test-Path $shots) { Remove-Item $shots -Recurse -Force }
    $process = Start-Process $exePath -ArgumentList '--simulate', 'pro9-intel', '--screenshot', "`"$shots`"", '--window-size', '1280x800' -PassThru
    if (-not $process.WaitForExit(180000)) { $process.Kill(); throw "The published $rid app's window did not finish its UI check in 3 minutes." }
    $ui = Join-Path $shots 'pro9-intel-ui.json'
    if ($process.ExitCode -ne 0 -or -not (Test-Path $ui)) { throw "The published $rid app's window failed its UI check (exit $($process.ExitCode))." }
    $checks = Get-Content $ui -Raw | ConvertFrom-Json
    Remove-Item $shots -Recurse -Force
    return "lists $count sample devices; window passed $($checks.passed) UI checks"
}

$dotnetExe = Find-Dotnet
$version = Get-KitVersion
New-Item -ItemType Directory -Force -Path $Out | Out-Null
Write-Host "Surface Hybrid Intelligence Sales Kit $version  (.NET: $dotnetExe)"

foreach ($rid in $Runtime) {
    $platform = if ($rid -eq 'win-arm64') { 'ARM64' } else { 'x64' }
    $folder = Join-Path $Out "SurfaceSalesKit-$rid"
    $zipPath = Join-Path $Out "SurfaceSalesKit-$rid-$version.zip"
    Assert-NotRunningFrom $folder
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }

    Write-Host "Publishing $rid..."
    & $dotnetExe publish $project -c Release -r $rid --self-contained true "-p:Platform=$platform" -o $folder -nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $rid (exit $LASTEXITCODE)." }
    $exe = Join-Path $folder 'SurfaceSalesKit.exe'
    if (-not (Test-Path $exe)) { throw "Publish for $rid produced no SurfaceSalesKit.exe." }
    Copy-KitFiles $folder

    if ($SkipStartCheck) { Write-Host "  start check skipped" }
    else { Write-Host "  start check: $(Test-StartCheck $rid $exe)" }

    $sizeMb = [math]::Round(((Get-ChildItem $folder -Recurse -File | Measure-Object Length -Sum).Sum / 1MB), 0)
    Write-Host "  $folder ($sizeMb MB)"
    if ($Zip) {
        Compress-Archive -Path (Join-Path $folder '*') -DestinationPath $zipPath -CompressionLevel Optimal
        Write-Host ("  {0} ({1:N0} MB)" -f $zipPath, ((Get-Item $zipPath).Length / 1MB))
    }
}
Write-Host 'BUILD OK' -ForegroundColor Green
exit 0
