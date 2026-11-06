<#
.SYNOPSIS
    Checks the Surface Hybrid Intelligence - Sales Kit Fall 2026 on this PC before a customer meeting.

.DESCRIPTION
    1. Self-test: tiers, demo availability, router and redaction rules, industry workflows, memory tiers and talk-track sources
       (no models needed).
    2. Probe: what the kit reads from this PC, which demos it opens, and whether this copy is the package made for this PC.
    3. -Live: loads the models this PC needs and runs every open demo and industry workflow once, measured, and reports where each
       model really ran against the plan (downloads only with -AllowDownload). An industry draft that misses a key detail is run
       once more, as the app tells a seller to.
    4. -Screenshots: opens the app for this PC and every sample device (or just -Profiles) without taking focus, checks each
       page through UI Automation and saves screenshots. Add -RunDemos to run this PC's demos and industry workflows through the UI as well.
    5. -Share: writes summary.txt and zips everything to the Desktop, ready to send back.

    Reports and screenshots go to -Out (default: %LOCALAPPDATA%\SurfaceSalesKitFall2026\checks\<time>). Exit 0 when all pass.
    Test-ThisPC.cmd in each package runs: -Live -AllowDownload -Screenshots -RunDemos -Profiles this-pc -Share.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File Test-Kit.ps1 -Live
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Test-Kit.ps1 -Screenshots -Profiles this-pc,snapdragon-x-elite-16
#>
[CmdletBinding()]
param(
    [string]$Exe,
    [string]$Out,
    [switch]$Live,
    [switch]$AllowDownload,
    [switch]$Screenshots,
    [switch]$RunDemos,
    [string[]]$Profiles,
    [switch]$Share
)

$ErrorActionPreference = 'Stop'

function Find-KitExe {
    $nearby = Join-Path $PSScriptRoot 'SurfaceSalesKitFall2026.exe'
    if (Test-Path $nearby) { return $nearby }
    $arch = if ($env:PROCESSOR_ARCHITEW6432) { $env:PROCESSOR_ARCHITEW6432 } else { $env:PROCESSOR_ARCHITECTURE }
    $rid = if ($arch -eq 'ARM64') { 'win-arm64' } else { 'win-x64' }
    $platform = if ($arch -eq 'ARM64') { 'ARM64' } else { 'x64' }
    $root = Split-Path $PSScriptRoot -Parent
    # A developer build first: it passes the package check on any PC, while dist holds one package per silicon family.
    $candidates = @(Join-Path $root "src\SalesKit\bin\$platform\Release\net10.0-windows10.0.26100.0\$rid\SurfaceSalesKitFall2026.exe")
    $candidates += @(Get-ChildItem (Join-Path $root 'dist') -Directory -Filter "SurfaceSalesKitFall2026-*-$($rid.Substring(4))" -ErrorAction SilentlyContinue |
            ForEach-Object { Join-Path $_.FullName 'SurfaceSalesKitFall2026.exe' })
    foreach ($candidate in $candidates) {
        if (Test-Path $candidate) { return $candidate }
    }
    throw 'SurfaceSalesKitFall2026.exe not found. Run tools\Build-Kit.ps1 first, or pass -Exe.'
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
    if (-not $Out) { $Out = Join-Path $env:LOCALAPPDATA ("SurfaceSalesKitFall2026\checks\" + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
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
    $probe = $null
    if (Test-Path $report) {
        $probe = Get-Content $report -Raw | ConvertFrom-Json
        $a = $probe.assessment
        $open = @($a.demos | Where-Object { $_.available } | ForEach-Object { $_.id }) -join ', '
        $detail = "$($a.hardware.model) -> $($a.class); demos: $open"
    }
    Add-Result 'This PC' ($code -eq 0) $detail
    if ($probe -and $probe.packageInfo) {
        $info = $probe.packageInfo
        $copy = if ($info.silicon -eq 'any') { "developer build ($($info.name))" } else { $info.name }
        if ($info.note) { Add-Result 'Package' $false "this copy is $copy, but this PC takes $($info.recommended): use that package" }
        else { Add-Result 'Package' $true "$copy; this PC takes $($info.recommended)" }
    }

    if ($Live) {
        $report = Join-Path $Out 'live-test.json'
        $arguments = @('--live-test', '--report', "`"$report`"")
        if ($AllowDownload) { $arguments += '--allow-download' }
        $code = Invoke-Kit $arguments 1800
        $detail = if ($code -eq -1) { 'timed out after 30 min' } else { "exit $code; see live-test.json" }
        if ($code -ne -1 -and (Test-Path $report)) {
            $l = Get-Content $report -Raw | ConvertFrom-Json
            $runs = @($l.runs)
            $passed = @($runs | Where-Object { $_.ok -eq $true }).Count
            $failedRuns = @($runs | Where-Object { $_.ok -eq $false }).Count
            $skipped = @($runs | Where-Object { $_.skipped }).Count
            # An industry draft that missed a detail is run once more, as the app tells a seller to.
            $second = @($runs | Where-Object { $_.ok -eq $true -and $_.firstTry }).Count
            $detail = "$passed passed$(if ($second) { " ($second on the second try)" }), $failedRuns failed, $skipped skipped (greyed on this PC) in $($l.seconds) s"
        }
        Add-Result 'Live demos' ($code -eq 0) $detail
        if ($code -ne -1 -and (Test-Path $report)) {
            foreach ($p in @((Get-Content $report -Raw | ConvertFrom-Json).placements)) {
                $where = if ($p.actual) { "$($p.actual) via $($p.ep)$(if ($p.loadSeconds) { ", loaded in $($p.loadSeconds) s" })" } else { 'not loaded' }
                $planned = if ($p.matches) { 'as planned' } else { "planned $($p.expected)" }
                Add-Result "Model: $($p.role)" ([bool]$p.matches) "$where ($planned)"
            }
        }
    }

    if ($Screenshots) {
        # powershell.exe -File (and Test-Kit.cmd) passes "a,b" as one string, so lists are split here.
        $profileList = @($Profiles | ForEach-Object { $_ -split '[,\s]+' } | Where-Object { $_ })
        if ($profileList.Count -eq 0) {
            $profileList = @('this-pc')
            $listReport = Join-Path $Out 'profiles.json'
            if ((Invoke-Kit @('--list-profiles', '--report', "`"$listReport`"") 60) -eq 0) {
                # Aliases (old sample names) show the same device as their target, so they are skipped.
                $profileList += @((Get-Content $listReport -Raw | ConvertFrom-Json).profiles | Where-Object { -not $_.alias } | ForEach-Object { $_.id })
            }
        }
        $shots = Join-Path $Out 'screenshots'
        foreach ($profile in $profileList) {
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
    $verdict = if ($failed -eq 0) { "READY: all $($results.Count) checks passed." } else { "NOT READY: $failed of $($results.Count) checks failed." }
    if ($Share) {
        $model = if ($probe) { "$($probe.assessment.hardware.model)" } else { 'unknown PC' }
        $lines = @(
            "Surface Hybrid Intelligence - Sales Kit Fall 2026 check, $(Get-Date -Format 'yyyy-MM-dd HH:mm')"
            "PC:       $model"
            "Class:    $(if ($probe) { "$($probe.assessment.class) ($($probe.assessment.deviceClass))" })"
            "Package:  $(if ($probe) { "$($probe.packageInfo.name) (this PC takes $($probe.packageInfo.recommended))" })"
            "Kit:      $Exe"
            "Windows:  $([Environment]::OSVersion.VersionString), $env:PROCESSOR_ARCHITECTURE process"
            ''
        ) + @($results | ForEach-Object { "{0}  {1,-28} {2}" -f $(if ($_.Ok) { 'PASS' } else { 'FAIL' }), $_.Check, $_.Detail }) + @('', $verdict)
        [IO.File]::WriteAllLines((Join-Path $Out 'summary.txt'), [string[]]$lines)
        $logs = Join-Path $env:LOCALAPPDATA 'SurfaceSalesKitFall2026\logs'
        if (Test-Path $logs) {
            New-Item -ItemType Directory -Force -Path (Join-Path $Out 'logs') | Out-Null
            Get-ChildItem $logs -File | Where-Object { $_.LastWriteTime -gt (Get-Date).AddDays(-1) } | Copy-Item -Destination (Join-Path $Out 'logs') -Force
        }
        $safe = ($model -replace '[^A-Za-z0-9]+', '-').Trim('-')
        $zip = Join-Path ([Environment]::GetFolderPath('Desktop')) ("SurfaceSalesKitFall2026-results-$safe-" + (Get-Date -Format 'yyyyMMdd-HHmm') + '.zip')
        Compress-Archive -Path (Join-Path $Out '*') -DestinationPath $zip -Force
        Write-Host "`nResults saved to $zip (send this file back)."
    }
    Write-Host ''
    if ($failed -eq 0) { Write-Host $verdict -ForegroundColor Green; exit 0 }
    Write-Host "$verdict Logs: %LOCALAPPDATA%\SurfaceSalesKitFall2026\logs" -ForegroundColor Red
    exit 1
}
catch {
    Write-Host "Check error: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
