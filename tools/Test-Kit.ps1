<#
.SYNOPSIS
    Checks the Surface Hybrid Intelligence Sales Kit on this PC before a customer meeting.

.DESCRIPTION
    1. Self-test: tiers, demo availability, router and redaction rules, and talk-track sources (no models needed).
    2. Probe: what the kit reads from this PC and which demos it opens.
    3. -Live: loads the models this PC needs and runs every open demo once, measured (downloads only with -AllowDownload).
    4. -Screenshots: opens the app for this PC and every sample device without taking focus, checks each page through
       UI Automation and saves screenshots. Add -RunDemos to run this PC's demos through the UI as well.

    Reports and screenshots go to -Out (default: %LOCALAPPDATA%\SurfaceSalesKit\checks\<time>). Exit 0 when all pass.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File Test-Kit.ps1 -Live
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Test-Kit.ps1 -Screenshots -RunDemos
#>
[CmdletBinding()]
param(
    [string]$Exe,
    [string]$Out,
    [switch]$Live,
    [switch]$AllowDownload,
    [switch]$Screenshots,
    [switch]$RunDemos
)

$ErrorActionPreference = 'Stop'

function Find-KitExe {
    $nearby = Join-Path $PSScriptRoot 'SurfaceSalesKit.exe'
    if (Test-Path $nearby) { return $nearby }
    $arch = if ($env:PROCESSOR_ARCHITEW6432) { $env:PROCESSOR_ARCHITEW6432 } else { $env:PROCESSOR_ARCHITECTURE }
    $rid = if ($arch -eq 'ARM64') { 'win-arm64' } else { 'win-x64' }
    $platform = if ($arch -eq 'ARM64') { 'ARM64' } else { 'x64' }
    $root = Split-Path $PSScriptRoot -Parent
    foreach ($candidate in @(
            (Join-Path $root "dist\SurfaceSalesKit-$rid\SurfaceSalesKit.exe"),
            (Join-Path $root "src\SalesKit\bin\$platform\Release\net10.0-windows10.0.26100.0\$rid\SurfaceSalesKit.exe"))) {
        if (Test-Path $candidate) { return $candidate }
    }
    throw 'SurfaceSalesKit.exe not found. Run tools\Build-Kit.ps1 first, or pass -Exe.'
}

function Invoke-Kit([string[]]$arguments, [int]$timeoutSeconds) {
    $process = Start-Process $Exe -ArgumentList $arguments -PassThru -NoNewWindow
    # Caching the handle keeps the exit code readable after WaitForExit.
    $null = $process.Handle
    if (-not $process.WaitForExit($timeoutSeconds * 1000)) {
        $process.Kill()
        return -1
    }
    $process.WaitForExit()
    return $process.ExitCode
}

$results = New-Object System.Collections.Generic.List[object]
function Add-Result([string]$name, [bool]$ok, [string]$detail) {
    $results.Add([pscustomobject]@{ Check = $name; Ok = $ok; Detail = $detail })
    $label = if ($ok) { 'PASS' } else { 'FAIL' }
    $color = if ($ok) { 'Green' } else { 'Red' }
    Write-Host ("{0}  {1,-28} {2}" -f $label, $name, $detail) -ForegroundColor $color
}

try {
    if (-not $Exe) { $Exe = Find-KitExe }
    $Exe = (Resolve-Path $Exe).Path
    if (-not $Out) { $Out = Join-Path $env:LOCALAPPDATA ("SurfaceSalesKit\checks\" + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
    New-Item -ItemType Directory -Force -Path $Out | Out-Null
    Write-Host "Kit: $Exe"
    Write-Host "Reports: $Out`n"

    $report = Join-Path $Out 'self-test.json'
    $code = Invoke-Kit @('--self-test', '--report', "`"$report`"") 120
    $detail = if (Test-Path $report) { $r = Get-Content $report -Raw | ConvertFrom-Json; "$($r.passed) of $($r.passed + $r.failed) checks" } else { "exit $code" }
    Add-Result 'Self-test' ($code -eq 0) $detail

    $report = Join-Path $Out 'probe.json'
    $code = Invoke-Kit @('--probe', '--report', "`"$report`"") 60
    $detail = "exit $code"
    if (Test-Path $report) {
        $a = (Get-Content $report -Raw | ConvertFrom-Json).assessment
        $open = @($a.demos | Where-Object { $_.available } | ForEach-Object { $_.id }) -join ', '
        $detail = "$($a.hardware.model) -> $($a.class); demos: $open"
    }
    Add-Result 'This PC' ($code -eq 0) $detail

    if ($Live) {
        $report = Join-Path $Out 'live-test.json'
        $arguments = @('--live-test', '--report', "`"$report`"")
        if ($AllowDownload) { $arguments += '--allow-download' }
        $code = Invoke-Kit $arguments 1800
        Add-Result 'Live demos' ($code -eq 0) $(if ($code -eq -1) { 'timed out after 30 min' } else { "exit $code; see live-test.json" })
    }

    if ($Screenshots) {
        $profiles = @('this-pc')
        $listReport = Join-Path $Out 'profiles.json'
        if ((Invoke-Kit @('--list-profiles', '--report', "`"$listReport`"") 60) -eq 0) {
            $profiles += @((Get-Content $listReport -Raw | ConvertFrom-Json).profiles | ForEach-Object { $_.id })
        }
        $shots = Join-Path $Out 'screenshots'
        foreach ($profile in $profiles) {
            $arguments = @('--screenshot', "`"$shots`"", '--window-size', '1600x1000')
            if ($profile -ne 'this-pc') { $arguments += @('--simulate', $profile) }
            elseif ($RunDemos) { $arguments += '--run-demos' }
            $code = Invoke-Kit $arguments 1200
            $json = Join-Path $shots "$profile-ui.json"
            $detail = if (Test-Path $json) { $u = Get-Content $json -Raw | ConvertFrom-Json; "$($u.passed) of $($u.passed + $u.failed) UI checks, $(@($u.captures).Count) screenshots" } else { "exit $code" }
            Add-Result "Screens: $profile" ($code -eq 0) $detail
        }
    }

    $failed = @($results | Where-Object { -not $_.Ok }).Count
    Write-Host ''
    if ($failed -eq 0) { Write-Host "READY: all $($results.Count) checks passed." -ForegroundColor Green; exit 0 }
    Write-Host "NOT READY: $failed of $($results.Count) checks failed. Logs: %LOCALAPPDATA%\SurfaceSalesKit\logs" -ForegroundColor Red
    exit 1
}
catch {
    Write-Host "Check error: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
