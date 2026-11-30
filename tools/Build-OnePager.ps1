<#
.SYNOPSIS
    Builds the seller one-pager, docs\SELLER-ONE-PAGER.pdf and .png, from docs\SELLER-ONE-PAGER.html.

.DESCRIPTION
    Prints the page with Microsoft Edge in headless mode to a one-page US Letter PDF, and saves a PNG preview at twice the
    page's size. Edge runs with a temporary profile, so it never hands the job to an Edge window that's already open.

    The page is fixed to one Letter page and clips anything that runs past it, so the build first asks Edge where the last
    line of the fine print ends. It lays the page out at the PNG's scale for this, since Edge wraps text there as it does in
    the PDF, and a little differently at 100% scale. The build fails if the fine print ends lower than -MaxBottom inches
    from the top of the page, if the PDF isn't exactly one Letter page, or if the PNG isn't 1632 x 2112 pixels. An Edge run
    that takes longer than -TimeoutSeconds is stopped and tried once more.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-OnePager.ps1
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-OnePager.ps1 -Out C:\Temp\onepager
#>
[CmdletBinding()]
param(
    [string]$Out,
    [string]$Edge,
    [double]$MaxBottom = 10.75,
    [ValidateRange(1, 600)]
    [int]$TimeoutSeconds = 60
)

$ErrorActionPreference = 'Stop'
trap {
    Write-Host "ONE-PAGER FAILED: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
$root = Split-Path $PSScriptRoot -Parent
$source = Join-Path $root 'docs\SELLER-ONE-PAGER.html'
if (-not $Out) { $Out = Join-Path $root 'docs' }
if (-not $Edge) {
    $Edge = @(
        (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe'),
        (Join-Path $env:ProgramFiles 'Microsoft\Edge\Application\msedge.exe')
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $Edge) { throw 'Microsoft Edge was not found. Pass -Edge with the path to msedge.exe.' }
}
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$pdf = Join-Path (Resolve-Path $Out).Path 'SELLER-ONE-PAGER.pdf'
$png = Join-Path (Resolve-Path $Out).Path 'SELLER-ONE-PAGER.png'
$uri = ([Uri](Resolve-Path $source).Path).AbsoluteUri
$profileDir = Join-Path ([IO.Path]::GetTempPath()) ('saleskit-onepager-' + [guid]::NewGuid().ToString('N'))

# Stops this build's headless Edge processes, which are the only ones that use its temporary profile.
function Stop-BuildEdge {
    $leaf = Split-Path $profileDir -Leaf
    Get-CimInstance Win32_Process -Filter "Name = '$(Split-Path $Edge -Leaf)'" -ErrorAction SilentlyContinue |
        Where-Object { $_.CommandLine -and $_.CommandLine.Contains($leaf) } |
        ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
}

# Runs headless Edge on the page and returns what it writes to stdout. Edge now and then stays open after it's done, so a
# run that takes over a minute is stopped and tried once more.
function Invoke-Edge([string[]]$EdgeArgs) {
    $all = @('--headless=new', '--disable-gpu', '--no-first-run', '--no-default-browser-check', '--disable-extensions',
        "--user-data-dir=$profileDir") + $EdgeArgs + @($uri)
    for ($try = 1; ; $try++) {
        $psi = New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName = $Edge
        $psi.Arguments = ($all | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' '
        $psi.UseShellExecute = $false
        $psi.CreateNoWindow = $true
        $psi.RedirectStandardOutput = $true
        $psi.RedirectStandardError = $true
        $p = [System.Diagnostics.Process]::Start($psi)
        $stdout = $p.StandardOutput.ReadToEndAsync()
        $stderr = $p.StandardError.ReadToEndAsync()
        if ($p.WaitForExit($TimeoutSeconds * 1000)) { break }
        Stop-BuildEdge
        if ($try -ge 2) { throw "Edge didn't finish within $TimeoutSeconds seconds, twice ($($EdgeArgs -join ' '))." }
        Write-Host "Edge didn't finish within $TimeoutSeconds seconds; trying again." -ForegroundColor Yellow
    }
    $p.WaitForExit()
    [void]$stdout.Wait(30000)
    [void]$stderr.Wait(5000)
    if ($p.ExitCode -ne 0) {
        $err = if ($stderr.IsCompleted) { $stderr.Result.Trim() } else { '' }
        throw "Edge exited with code $($p.ExitCode) ($($EdgeArgs -join ' ')). $err"
    }
    if ($stdout.IsCompleted) { $stdout.Result } else { '' }
}

try {
    $dom = Invoke-Edge @('--window-size=816,1056', '--force-device-scale-factor=2', '--dump-dom')
    if ($dom -notmatch 'data-last-line-bottom-in="([0-9.]+)"') {
        throw "Couldn't read where the fine print ends from Edge's --dump-dom output."
    }
    $bottom = [double]::Parse($Matches[1], [Globalization.CultureInfo]::InvariantCulture)
    if ($bottom -gt $MaxBottom) {
        throw ('The fine print ends {0:N2} in from the top of the page, below the {1:N2} in limit. Shorten the page.' -f $bottom, $MaxBottom)
    }

    Remove-Item -LiteralPath $pdf, $png -Force -ErrorAction SilentlyContinue
    Invoke-Edge @('--no-pdf-header-footer', "--print-to-pdf=$pdf") | Out-Null
    Invoke-Edge @('--window-size=816,1056', '--force-device-scale-factor=2', '--hide-scrollbars', "--screenshot=$png") | Out-Null
}
finally {
    for ($i = 0; $i -lt 10 -and (Test-Path $profileDir); $i++) {
        Remove-Item -LiteralPath $profileDir -Recurse -Force -ErrorAction SilentlyContinue
        if (Test-Path $profileDir) { Start-Sleep -Milliseconds 500 }
    }
}

if (-not (Test-Path $pdf)) { throw "Edge didn't write $pdf." }
if (-not (Test-Path $png)) { throw "Edge didn't write $png." }
$pdfText = [IO.File]::ReadAllText($pdf, [Text.Encoding]::GetEncoding(28591))
$pages = [regex]::Matches($pdfText, '/Type\s*/Page(?![A-Za-z])').Count
if ($pages -ne 1) { throw "The PDF has $pages pages, not 1." }
if ($pdfText -notmatch '/MediaBox\s*\[\s*0\s+0\s+612\s+792\s*\]') { throw 'The PDF page is not US Letter (612 x 792 points).' }
$head = [IO.File]::ReadAllBytes($png)[16..23] | ForEach-Object { [int]$_ }
$width = ($head[0] -shl 24) -bor ($head[1] -shl 16) -bor ($head[2] -shl 8) -bor $head[3]
$height = ($head[4] -shl 24) -bor ($head[5] -shl 16) -bor ($head[6] -shl 8) -bor $head[7]
if ($width -ne 1632 -or $height -ne 2112) { throw "The PNG is $width x $height pixels, not 1632 x 2112." }

Write-Host ('ONE-PAGER OK: 1 Letter page; the fine print ends {0:N2} in from the top (limit {1:N2} in).' -f $bottom, $MaxBottom) -ForegroundColor Green
Write-Host ('  {0} ({1:N0} KB)' -f $pdf, ((Get-Item $pdf).Length / 1KB))
Write-Host ('  {0} ({1} x {2}, {3:N0} KB)' -f $png, $width, $height, ((Get-Item $png).Length / 1KB))
