<#
.SYNOPSIS
    Publishes the Surface Hybrid Intelligence - Sales Kit Fall 2026 as one self-contained package per silicon family.

.DESCRIPTION
    Snapdragon-arm64  Surface Pro and Surface Laptop with Snapdragon X or X2, and Surface Pro 9 with 5G (Microsoft SQ3)
    Intel-x64         Surfaces with Intel or AMD processors and no NVIDIA GPU
    NVIDIA-arm64      Surface Laptop Ultra (NVIDIA RTX Spark)
    NVIDIA-x64        Surface Laptop Studio and Surface Book with an NVIDIA GPU

    The two Arm64 packages hold the same app, and so do the two x64 packages. The family stamped into each (KitSilicon)
    sets the notes it shows and the package its probe reports, so a tester can tell at once whether a PC got the right one.
    NVIDIA-arm64 is built on Foundry Local 2.3.1, the first release that loads Qwen3.8 27B (a CUDA-only build); the others
    stay on 2.1.0 until they are re-verified on their silicon.

    1. Publishes a self-contained Release build per package to dist\SurfaceSalesKitFall2026-<package>\, so a Surface needs no
       .NET or Windows App SDK install. Publishing a package first removes its old folder and zip.
    2. Adds Test-ThisPC.cmd (the one-click check for testers), Install-Shortcut and Test-Kit (each with a .cmd), the README,
       docs\TEST-PLAN.md, docs\SELLER-GUIDE.md, and README-FIRST.txt, whose device list comes from the published app's own
       sample devices.
    3. Start check: runs the self-test, lists the sample devices, checks that the probe names the package, and opens the window
       on a sample device of the package's family, checking every page through UI Automation without taking focus.
       x64 packages run under emulation on Arm64 Windows; Arm64 packages can't run on x64 Windows, so they are skipped there.
    4. With -Zip, writes dist\SurfaceSalesKitFall2026-<package>-<version>.zip as well.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Kit.ps1 -Zip
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Kit.ps1 -Package Intel-x64 -Dotnet C:\tools\dotnet\dotnet.exe
#>
[CmdletBinding()]
param(
    [ValidateSet('Snapdragon-arm64', 'Intel-x64', 'NVIDIA-arm64', 'NVIDIA-x64')]
    [string[]]$Package = @('Snapdragon-arm64', 'Intel-x64', 'NVIDIA-arm64', 'NVIDIA-x64'),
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

# Who each package is for, the sample device whose window the start check opens, and the Foundry Local SDK it is built on.
$packages = @{
    'Snapdragon-arm64' = @{ Title = 'Snapdragon (Arm64)'; Sample = 'snapdragon-x-elite-16'; FoundryLocal = '2.1.0'
        For = 'Surface Pro and Surface Laptop with Snapdragon X or Snapdragon X2, and Surface Pro 9 with 5G (Microsoft SQ3).' }
    'Intel-x64'        = @{ Title = 'Intel (x64, also for AMD)'; Sample = 'intel-lunar-lake-16'; FoundryLocal = '2.1.0'
        For = 'Surfaces with an Intel processor (Core Ultra, Core or Pentium) or an AMD processor, and no NVIDIA GPU.' }
    'NVIDIA-arm64'     = @{ Title = 'NVIDIA (Arm64, Surface Laptop Ultra)'; Sample = 'nvidia-n1x-64'; FoundryLocal = '2.3.1'
        For = 'Surface Laptop Ultra (NVIDIA RTX Spark).' }
    'NVIDIA-x64'       = @{ Title = 'NVIDIA (x64, Surface Laptop Studio and Surface Book)'; Sample = 'nvidia-dgpu-24'; FoundryLocal = '2.1.0'
        For = 'Surface Laptop Studio, Surface Laptop Studio 2 and Surface Book with an NVIDIA GPU.' }
}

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
    $running = Get-Process -Name SurfaceSalesKitFall2026 -ErrorAction SilentlyContinue | Where-Object {
        try { $_.Path -and $_.Path.StartsWith($folder, [StringComparison]::OrdinalIgnoreCase) } catch { $false }
    }
    if ($running) { throw "The kit is running from $folder (PID $(@($running.Id) -join ', ')). Close it and run this again." }
}

function Write-Cmd([string]$path, [string[]]$lines) {
    [IO.File]::WriteAllText($path, (($lines -join "`r`n") + "`r`n"), (New-Object Text.ASCIIEncoding))
}

function Copy-KitFiles([string]$target) {
    foreach ($script in 'Install-Shortcut.ps1', 'Test-Kit.ps1') {
        Copy-Item (Join-Path $PSScriptRoot $script) $target -Force
        # Double-clicked (no arguments), the window stays open so the result can be read.
        Write-Cmd (Join-Path $target ([IO.Path]::ChangeExtension($script, '.cmd'))) @(
            '@echo off'
            "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"%~dp0$script`" %*"
            'set "KIT_EXIT=%ERRORLEVEL%"'
            'if "%~1"=="" pause'
            'exit /b %KIT_EXIT%'
        )
    }
    Write-Cmd (Join-Path $target 'Test-ThisPC.cmd') @(
        '@echo off'
        'title Surface Hybrid Intelligence - Sales Kit Fall 2026 - test this PC'
        'echo Testing the Surface Hybrid Intelligence - Sales Kit Fall 2026 on this PC.'
        'echo The first run downloads the models this PC needs, so stay plugged in and on Wi-Fi.'
        'echo Kit windows open and close by themselves. Leave the PC alone until this window says READY or NOT READY.'
        'echo.'
        'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Test-Kit.ps1" -Live -AllowDownload -Screenshots -RunDemos -Profiles this-pc -Share'
        'set "KIT_EXIT=%ERRORLEVEL%"'
        'echo.'
        'pause'
        'exit /b %KIT_EXIT%'
    )
    Copy-Item (Join-Path $root 'README.md') $target -Force
    foreach ($doc in 'TEST-PLAN.md', 'SELLER-GUIDE.md') {
        $path = Join-Path $root "docs\$doc"
        if (Test-Path $path) { Copy-Item $path $target -Force }
    }
}

function Format-Placement([string]$placement) {
    if (-not $placement) { return 'greyed' }
    $model, $lane = $placement -split '@', 2
    return "$model on the $($lane.ToUpperInvariant())"
}

function Format-Industry([string]$industry, [string]$draft) {
    if ($industry -and $industry -eq $draft) { return 'the everyday model, shared' }
    return Format-Placement $industry
}

function Write-ReadmeFirst([string]$target, [string]$name, [string]$version, [object[]]$profiles) {
    $info = $packages[$name]
    $lines = @(
        "Surface Hybrid Intelligence - Sales Kit Fall 2026 $version"
        "$($info.Title) package ($name)"
        ''
        'FOR THESE SURFACES'
        "  $($info.For)"
        '  Not sure? Open SurfaceSalesKitFall2026.exe: the Your Surface page names the package this PC takes, and Test-ThisPC.cmd checks it.'
        ''
        'BEFORE YOU EXTRACT'
        '  Right-click the zip, select Properties, tick Unblock, then OK. The kit is not code-signed yet, so without this'
        '  Windows asks before each part of it runs. Extract to a local folder such as C:\Demos, not a OneDrive-synced'
        '  Desktop or Documents (syncing 200 MB slows the PC while it is tested). Nothing to install, no admin rights.'
        ''
        'TEST THIS PC'
        '  1. Plug in, join Wi-Fi, and close apps that use the GPU or NPU.'
        '  2. Double-click Test-ThisPC.cmd. The first run downloads the models this PC needs from Foundry Local (several GB).'
        '     Kit windows open and close by themselves. Leave the PC alone until the window says READY or NOT READY.'
        '  3. Send back the results zip it saves to the Desktop: SurfaceSalesKitFall2026-results-<PC>-<time>.zip.'
        '  TEST-PLAN.md has the full plan and what to look for on each Surface.'
        ''
        'PRESENT'
        '  Double-click Install-Shortcut.cmd once to add the kit to Start, or open SurfaceSalesKitFall2026.exe.'
        '  Before the meeting, open Your Surface and select Get ready until the header shows Local AI ready.'
        '  After that the demos run offline.'
    )
    $mine = @($profiles | Where-Object { -not $_.alias -and $_.package -eq $name -and $_.id -notlike '*-emulated' })
    if ($mine.Count -gt 0) {
        $lines += @(
            ''
            "WHAT EACH SURFACE SHOULD SHOW (the kit's own plan for its sample devices; confirm on the exact SKU)"
            '  Tiers are Everyday, Copilot+ and Builder: Y open, P partly open, N greyed.'
        )
        foreach ($p in $mine) {
            $marks = $p.tiers.ToCharArray()
            $lines += @(
                ''
                "  $($p.title)"
                "      $($p.class); tiers Everyday $($marks[0]), Copilot+ $($marks[1]), Builder $($marks[2])"
                "      NPU demo: $(Format-Placement $p.expected.npu). Code demo: $(Format-Placement $p.expected.code). Everyday model: $(Format-Placement $p.expected.draft)."
                "      Industry workflows: $(Format-Industry $p.expected.industry $p.expected.draft)."
                "      Sample device: $($p.id)"
            )
        }
    }
    [IO.File]::WriteAllText((Join-Path $target 'README-FIRST.txt'), (($lines -join "`r`n") + "`r`n"), (New-Object Text.UTF8Encoding $true))
}

function Invoke-Hidden([string]$exePath, [string[]]$arguments, [int]$timeoutSeconds) {
    $process = Start-Process $exePath -ArgumentList $arguments -PassThru -WindowStyle Hidden
    # Caching the handle keeps the exit code readable after WaitForExit.
    $null = $process.Handle
    if (-not $process.WaitForExit($timeoutSeconds * 1000)) { $process.Kill(); return -1 }
    $process.WaitForExit()
    return $process.ExitCode
}

function Read-Report([string]$path) {
    if (-not (Test-Path $path)) { return $null }
    return Get-Content $path -Raw | ConvertFrom-Json
}

function Get-SampleDevices([string]$exePath) {
    $report = Join-Path $env:TEMP "saleskit-profiles-$PID.json"
    if (Test-Path $report) { Remove-Item $report -Force }
    $code = Invoke-Hidden $exePath @('--list-profiles', '--report', "`"$report`"") 60
    $list = Read-Report $report
    if ($code -ne 0 -or -not $list) { throw "$exePath did not list its sample devices (exit $code)." }
    Remove-Item $report -Force
    return @($list.profiles)
}

function Test-StartCheck([string]$name, [string]$exePath) {
    $folder = Split-Path $exePath -Parent
    foreach ($required in 'SurfaceSalesKitFall2026.pri', 'App.xbf', 'Microsoft.UI.Xaml.Controls.pri') {
        if (-not (Test-Path (Join-Path $folder $required))) { throw "The $name package is missing $required, so its window can't open." }
    }
    $work = Join-Path $env:TEMP "saleskit-check-$name"
    if (Test-Path $work) { Remove-Item $work -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $work | Out-Null

    $code = Invoke-Hidden $exePath @('--self-test', '--report', "`"$work\self-test.json`"") 120
    $self = Read-Report "$work\self-test.json"
    if ($code -ne 0 -or -not $self) { throw "The $name package failed its self-test (exit $code; $($self.failed) checks failed)." }

    $code = Invoke-Hidden $exePath @('--probe', '--report', "`"$work\probe.json`"") 60
    $probe = Read-Report "$work\probe.json"
    if ($code -ne 0 -or -not $probe) { throw "The $name package's probe did not run (exit $code)." }
    if ($probe.packageInfo.name -ne $name) { throw "The $name package calls itself $($probe.packageInfo.name), so its silicon stamp did not reach the build." }

    # Opens the window on a sample device of this family (no models, no focus taken) and checks every page through UI Automation.
    $sample = $packages[$name].Sample
    $shots = Join-Path $work 'ui'
    $process = Start-Process $exePath -ArgumentList '--simulate', $sample, '--screenshot', "`"$shots`"", '--window-size', '1280x800' -PassThru
    $null = $process.Handle
    if (-not $process.WaitForExit(180000)) { $process.Kill(); throw "The $name package's window did not finish its UI check in 3 minutes." }
    $process.WaitForExit()
    $ui = Read-Report (Join-Path $shots "$sample-ui.json")
    if ($process.ExitCode -ne 0 -or -not $ui) { throw "The $name package's window failed its UI check on $sample (exit $($process.ExitCode); $($ui.failed) checks failed)." }
    Remove-Item $work -Recurse -Force
    return "self-test $($self.passed) checks; probe names $($probe.packageInfo.name) (this PC takes $($probe.packageInfo.recommended)); window on $sample passed $($ui.passed) UI checks"
}

$dotnetExe = Find-Dotnet
$version = Get-KitVersion
$armWindows = (Get-CimInstance Win32_OperatingSystem).OSArchitecture -match 'ARM'
New-Item -ItemType Directory -Force -Path $Out | Out-Null
Write-Host "Surface Hybrid Intelligence - Sales Kit Fall 2026 $version  (.NET: $dotnetExe)"

$built = @()
foreach ($name in $Package) {
    $family, $arch = $name -split '-', 2
    $rid = "win-$arch"
    $platform = if ($arch -eq 'arm64') { 'ARM64' } else { 'x64' }
    $folder = Join-Path $Out "SurfaceSalesKitFall2026-$name"
    Assert-NotRunningFrom $folder
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
    $zipPath = Join-Path $Out "SurfaceSalesKitFall2026-$name-$version.zip"
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }

    $sdk = $packages[$name].FoundryLocal
    Write-Host "Publishing $name (Foundry Local $sdk)..."
    & $dotnetExe publish $project -c Release -r $rid --self-contained true "-p:Platform=$platform" "-p:KitSilicon=$family" "-p:FoundryLocalVersion=$sdk" -o $folder -nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $name (exit $LASTEXITCODE)." }
    $exe = Join-Path $folder 'SurfaceSalesKitFall2026.exe'
    if (-not (Test-Path $exe)) { throw "Publish for $name produced no SurfaceSalesKitFall2026.exe." }
    $sdkDll = Join-Path $folder 'Microsoft.AI.Foundry.Local.dll'
    $sdkBuilt = if (Test-Path $sdkDll) { [Reflection.AssemblyName]::GetAssemblyName($sdkDll).Version.ToString(3) } else { 'none' }
    if ($sdkBuilt -ne $sdk) { throw "The $name package holds Foundry Local $sdkBuilt, not $sdk." }
    Copy-KitFiles $folder
    $runnable = $arch -eq 'x64' -or $armWindows

    if ($SkipStartCheck) { Write-Host '  start check skipped' }
    elseif (-not $runnable) { Write-Host '  start check skipped: Arm64 packages run only on Arm64 Windows' -ForegroundColor Yellow }
    else { Write-Host "  start check: $(Test-StartCheck $name $exe)" }
    $built += [pscustomobject]@{ Name = $name; Folder = $folder; Exe = $exe; Zip = $zipPath; Runnable = $runnable }
}

# Every package lists the same sample devices, so the README-FIRST device lists come from one that runs here.
$lister = $built | Where-Object Runnable | Select-Object -First 1
$profiles = if ($lister) { Get-SampleDevices $lister.Exe } else { @() }
if (-not $lister) { Write-Host 'README-FIRST.txt has no device list: no package here can run on this PC.' -ForegroundColor Yellow }
foreach ($item in $built) {
    Write-ReadmeFirst $item.Folder $item.Name $version $profiles
    $sizeMb = [math]::Round(((Get-ChildItem $item.Folder -Recurse -File | Measure-Object Length -Sum).Sum / 1MB), 0)
    Write-Host "$($item.Folder) ($sizeMb MB)"
    if ($Zip) {
        Compress-Archive -Path (Join-Path $item.Folder '*') -DestinationPath $item.Zip -CompressionLevel Optimal
        Write-Host ("  {0} ({1:N0} MB)" -f $item.Zip, ((Get-Item $item.Zip).Length / 1MB))
    }
}
Write-Host 'BUILD OK' -ForegroundColor Green
exit 0
