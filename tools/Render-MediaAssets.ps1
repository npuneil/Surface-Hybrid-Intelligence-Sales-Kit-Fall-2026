<#
.SYNOPSIS
Renders the photo and voice samples for the kit's photo and voice demos into src\SalesKit\Assets\media.

.DESCRIPTION
Every sample is fictional and made on this PC. The photos are drawn with System.Drawing (handwriting fonts on a clipboard), and the
voice notes are read by Windows text-to-speech voices. Next to each sample the script writes <name>.txt with the exact words on the
photo or in the recording. The kit measures word accuracy against that file, so this script is the one place those words are written.

Run it with Windows PowerShell 5.1, which has the Windows Runtime speech API; from PowerShell 7 it starts itself again in 5.1.
The handwriting's small wobbles are seeded, so the photos only change when this script does.
#>
[CmdletBinding()]
param([string]$OutDir = '')

$ErrorActionPreference = 'Stop'
if (-not $OutDir) { $OutDir = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '..\src\SalesKit\Assets\media' }
if ($PSVersionTable.PSEdition -ne 'Desktop') {
    $windowsPowerShell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    & $windowsPowerShell -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -OutDir $OutDir
    exit $LASTEXITCODE
}

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$OutDir = [IO.Path]::GetFullPath($OutDir)
$null = New-Item -ItemType Directory -Force -Path $OutDir
$utf8 = New-Object System.Text.UTF8Encoding $false

# ---- Samples ---------------------------------------------------------------------------------------------------------------------

$photos = @(
    @{
        Name = 'store-214-clipboard'; Font = 'Ink Free'; Ink = @(28, 52, 150); Header = $null; Seed = 214
        Lines = @(
            'Store 214 walk - Tue 7:40 - Aisha K.',
            'Doors open 9:00',
            'Aisle 7 endcap: old promo signs, fall signs in back room',
            'SKU 88213 (blue 20 oz bottle) shelf empty, system says 36',
            'Pallet blocking fire exit by receiving door 2 - clear before open!',
            'Self-checkout 5 + 6 down since Sun, INC-4471 open with IT',
            'Cooler 3 at 44 F (needs 41 or below), dairy moved to cooler 4',
            'Jordan out sick - only 3 cashiers until noon',
            'Customer asked price match on headphones - staff unsure')
    },
    @{
        Name = 'line-2-shift-log'; Font = 'Segoe Print'; Ink = @(34, 46, 112); Header = 'FABRIKAM PLANT 3 - LINE 2 SHIFT LOG'; Seed = 2207
        Lines = @(
            'Night shift 11/03 - Luis Ortega',
            '02:15 burrs on brackets, part FB-2207 (hourly check)',
            'Lot L-5531: about 1,200 parts since 23:40,',
            '400 already packed for Contoso Motors',
            'Die 14 at 182,000 hits - sharpening due at 180,000',
            '02:30 line stopped, parts since 23:40 held in cage B',
            '03:10 recheck: same burr on 6 of 20 samples',
            'Spare die 14B in, first 50 parts after restart OK',
            'Need by 08:00: customer notification decision,',
            'sort of held parts, root cause with tooling')
    }
)

# Reference is how the words are written; Spoken only spells out what a voice would otherwise read wrongly (say, "D-3" as "D minus 3").
# Phonemes give a voice the sounds of a word (SAPI phones) where its own reading makes Whisper misspell it.
$voices = @(
    @{
        Name = 'lopez-dictation'; Voice = 'Mark'
        Reference = 'This is Dr. Sam Patel at Riverside Family Clinic, dictating a visit note for Maria Lopez, age 61. She came in today ' +
            'for a follow-up on blood pressure and type 2 diabetes. Blood pressure today is 148 over 92, down from 152 over 95 at her ' +
            'last visit. Her A1C is 7.4, down from 7.9 in May. Plan: increase lisinopril from 10 milligrams to 20 milligrams once daily, ' +
            'and continue metformin 500 milligrams twice daily with meals. Order a blood test for kidney function and potassium in 2 ' +
            'weeks, after the dose change. She reports a dry cough some evenings, and she will let us know if it gets worse. She should ' +
            'walk 30 minutes, 5 days a week, and cut back on salty takeout. Follow-up visit in 3 months, or sooner if her home blood ' +
            'pressure is over 160 over 100.'
        Spoken = $null
        # With Mark's own reading of the word, Whisper large-v3 turbo writes "Lysinopril"; with these sounds it writes "lisinopril".
        Phonemes = @{ 'lisinopril' = 'l ih s ih 1 n ax p r ih l' }
    },
    @{
        Name = 'eastgate-voice-note'; Voice = 'Zira'
        Reference = 'Inspection notes for City Power & Light, Eastgate substation. This is Priya Nair. Transformer T2: the oil level is ' +
            'low on the sight glass, and there is a small oil stain under the radiator valve. Top oil temperature is 71 degrees Celsius ' +
            'at 60 percent load. Transformer T1 is normal. Breaker D-3: the counter is at 9,812 operations, and the last service record ' +
            'is from 2023. I heard a slow close on test. Fence: there is a gap of about 8 inches under the north gate, with animal ' +
            'tracks inside. Battery bank: one cell is at 2.02 volts, and the others are 2.18 to 2.21 volts. Rain is expected Thursday, ' +
            'so the T2 valve should be checked before then.'
        Spoken = @{ 'City Power & Light' = 'City Power and Light'; 'T2' = 'T 2'; 'T1' = 'T 1'; 'D-3' = 'D 3' }
    }
)

# ---- Photos ----------------------------------------------------------------------------------------------------------------------

function New-Color([int]$r, [int]$g, [int]$b, [int]$a = 255) { [System.Drawing.Color]::FromArgb($a, $r, $g, $b) }

function New-RoundedPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $path
}

function Get-FontFamily([string]$name) {
    try { New-Object System.Drawing.FontFamily $name }
    catch { throw "The font '$name' is not installed on this PC; it ships with Windows 11." }
}

function New-NotePhoto($photo) {
    $W = 896; $H = 672
    $rand = New-Object System.Random $photo.Seed
    $bitmap = New-Object System.Drawing.Bitmap $W, $H, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAlias

    # Desk: a warm wood gradient with faint grain.
    $desk = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 0), (New-Object System.Drawing.Point $W, $H), (New-Color 112 86 62), (New-Color 70 52 38)
    $g.FillRectangle($desk, 0, 0, $W, $H)
    for ($i = 0; $i -lt 70; $i++) {
        $y = $rand.Next(-20, $H + 20)
        $pen = New-Object System.Drawing.Pen (New-Color 40 26 16 ($rand.Next(10, 26))), ([single]($rand.Next(1, 4)))
        $points = for ($x = -40; $x -le $W + 40; $x += 112) { New-Object System.Drawing.PointF $x, ([single]($y + 6 * [Math]::Sin(($x + $i * 37) / 140.0))) }
        $g.DrawCurve($pen, [System.Drawing.PointF[]]$points)
        $pen.Dispose()
    }

    # Everything on the desk sits slightly askew, as in a quick phone photo.
    $g.TranslateTransform($W / 2, $H / 2); $g.RotateTransform(-1.2); $g.TranslateTransform(-$W / 2, -$H / 2)

    $boardX = 26; $boardY = 22; $boardW = 844; $boardH = 720
    $shadow = New-Object System.Drawing.SolidBrush (New-Color 0 0 0 90)
    $g.FillPath($shadow, (New-RoundedPath ($boardX + 9) ($boardY + 11) $boardW $boardH 26))
    $board = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, $boardY), (New-Object System.Drawing.Point 0, ($boardY + $boardH)), (New-Color 184 140 96), (New-Color 150 108 70)
    $g.FillPath($board, (New-RoundedPath $boardX $boardY $boardW $boardH 26))
    $g.DrawPath((New-Object System.Drawing.Pen (New-Color 112 78 48), 2), (New-RoundedPath $boardX $boardY $boardW $boardH 26))

    $paperX = 58; $paperY = 74; $paperW = 780; $paperH = 660
    $g.FillRectangle((New-Object System.Drawing.SolidBrush (New-Color 0 0 0 60)), $paperX + 4, $paperY + 6, $paperW, $paperH)
    $g.FillRectangle((New-Object System.Drawing.SolidBrush (New-Color 251 248 238)), $paperX, $paperY, $paperW, $paperH)

    $marginX = $paperX + 62
    $textX = $marginX + 14
    $textRight = $paperX + $paperW - 24
    $firstRule = if ($photo.Header) { $paperY + 100 } else { $paperY + 72 }
    $bottom = 646

    # The largest handwriting that fits the longest line across the page and every line down it.
    $family = Get-FontFamily $photo.Font
    $format = [System.Drawing.StringFormat]::GenericTypographic
    $size = 30.0
    while ($true) {
        $font = New-Object System.Drawing.Font $family, ([single]$size), ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
        $widest = ($photo.Lines | ForEach-Object { $g.MeasureString($_, $font, (New-Object System.Drawing.PointF 0, 0), $format).Width } | Measure-Object -Maximum).Maximum
        $lineHeight = [Math]::Ceiling($size * 1.72)
        if (($widest -le ($textRight - $textX - 6) -and ($firstRule + ($photo.Lines.Count - 1) * $lineHeight) -le $bottom) -or $size -le 16) { break }
        $font.Dispose()
        $size -= 0.5
    }

    $rule = New-Object System.Drawing.Pen (New-Color 168 196 226), 1.4
    for ($y = $firstRule; $y -lt $paperY + $paperH; $y += $lineHeight) { $g.DrawLine($rule, [single]($paperX + 2), [single]$y, [single]($paperX + $paperW - 2), [single]$y) }
    $g.DrawLine((New-Object System.Drawing.Pen (New-Color 226 140 140), 2), [single]$marginX, [single]$paperY, [single]$marginX, [single]($paperY + $paperH))

    if ($photo.Header) {
        $printed = New-Object System.Drawing.Font (Get-FontFamily 'Segoe UI Semibold'), ([single]21), ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
        $g.DrawString($photo.Header, $printed, (New-Object System.Drawing.SolidBrush (New-Color 44 44 48)), [single]$textX, [single]($paperY + 34), $format)
    }

    $ascent = $size * $family.GetCellAscent([System.Drawing.FontStyle]::Regular) / $family.GetEmHeight([System.Drawing.FontStyle]::Regular)
    $ink = New-Object System.Drawing.SolidBrush (New-Color $photo.Ink[0] $photo.Ink[1] $photo.Ink[2])
    for ($i = 0; $i -lt $photo.Lines.Count; $i++) {
        $state = $g.Save()
        $g.TranslateTransform([single]($textX + $rand.Next(-3, 5)), [single]($firstRule + $i * $lineHeight - 5 + $rand.Next(-2, 2)))
        $g.RotateTransform([single](($rand.NextDouble() - 0.5) * 1.1))
        $g.DrawString($photo.Lines[$i], $font, $ink, [single]0, [single](-$ascent), $format)
        $g.Restore($state)
    }

    # Metal clip over the top of the page.
    $clipX = $W / 2 - 112
    $metal = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 6), (New-Object System.Drawing.Point 0, 96), (New-Color 226 228 232), (New-Color 126 130 138)
    $g.FillPath($shadow, (New-RoundedPath ($clipX + 5) 12 224 84 16))
    $g.FillPath($metal, (New-RoundedPath $clipX 6 224 84 16))
    $g.DrawPath((New-Object System.Drawing.Pen (New-Color 96 100 108), 2), (New-RoundedPath $clipX 6 224 84 16))
    $g.FillPath((New-Object System.Drawing.SolidBrush (New-Color 70 74 82)), (New-RoundedPath ($clipX + 70) 22 84 18 9))
    $g.ResetTransform()

    # Soft light falloff toward the corners.
    $ellipse = New-Object System.Drawing.Drawing2D.GraphicsPath
    $ellipse.AddEllipse([single](-$W * 0.23), [single](-$H * 0.23), [single]($W * 1.46), [single]($H * 1.46))
    $vignette = New-Object System.Drawing.Drawing2D.PathGradientBrush $ellipse
    $vignette.CenterColor = New-Color 0 0 0 0
    $vignette.SurroundColors = [System.Drawing.Color[]]@(New-Color 0 0 0 80)
    $g.FillRectangle($vignette, 0, 0, $W, $H)

    $path = Join-Path $OutDir "$($photo.Name).png"
    $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bitmap.Dispose()

    $text = (@($photo.Header) + $photo.Lines | Where-Object { $_ }) -join "`r`n"
    [IO.File]::WriteAllText((Join-Path $OutDir "$($photo.Name).txt"), $text + "`r`n", $utf8)
    [pscustomobject]@{ Sample = "$($photo.Name).png"; Detail = "$W x $H, $($photo.Font) at $size px, $($photo.Lines.Count) lines"; KB = [Math]::Round((Get-Item $path).Length / 1KB) }
}

# ---- Voices ----------------------------------------------------------------------------------------------------------------------

$null = [Windows.Media.SpeechSynthesis.SpeechSynthesizer, Windows.Media.SpeechSynthesis, ContentType = WindowsRuntime]
$asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1

function Wait-WinRT($operation, [type]$resultType) {
    $task = $asTask.MakeGenericMethod($resultType).Invoke($null, @($operation))
    $null = $task.Wait(-1)
    $task.Result
}

function Get-WavInfo([byte[]]$data) {
    $pos = 12; $info = @{}
    while ($pos + 8 -le $data.Length) {
        $id = [Text.Encoding]::ASCII.GetString($data, $pos, 4)
        $size = [BitConverter]::ToUInt32($data, $pos + 4)
        if ($id -eq 'fmt ') {
            $info.Channels = [BitConverter]::ToUInt16($data, $pos + 10)
            $info.Rate = [BitConverter]::ToInt32($data, $pos + 12)
            $info.Bits = [BitConverter]::ToUInt16($data, $pos + 22)
        }
        elseif ($id -eq 'data') { $info.DataBytes = [Math]::Min([long]$size, $data.Length - $pos - 8) }
        $pos += 8 + $size + ($size -band 1)
    }
    $info.Seconds = $info.DataBytes / ($info.Rate * $info.Channels * $info.Bits / 8)
    $info
}

function New-VoiceNote($note) {
    $voice = [Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices |
        Where-Object { $_.DisplayName -like "*$($note.Voice)*" -and $_.Language -like 'en-*' } | Select-Object -First 1
    if (-not $voice) { throw "The Windows voice '$($note.Voice)' is not installed on this PC." }
    $spoken = $note.Reference
    if ($note.Spoken) { foreach ($pair in $note.Spoken.GetEnumerator()) { $spoken = $spoken.Replace($pair.Key, $pair.Value) } }

    $synth = New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer
    $synth.Voice = $voice
    if ($note.Phonemes) {
        $ssml = [Security.SecurityElement]::Escape($spoken)
        foreach ($pair in $note.Phonemes.GetEnumerator()) {
            $ssml = $ssml.Replace($pair.Key, "<phoneme alphabet=""x-microsoft-sapi"" ph=""$($pair.Value)"">$($pair.Key)</phoneme>")
        }
        $operation = $synth.SynthesizeSsmlToStreamAsync("<speak version=""1.0"" xmlns=""http://www.w3.org/2001/10/synthesis"" xml:lang=""$($voice.Language)"">$ssml</speak>")
    }
    else { $operation = $synth.SynthesizeTextToStreamAsync($spoken) }
    $stream = Wait-WinRT $operation ([Windows.Media.SpeechSynthesis.SpeechSynthesisStream])
    $copy = New-Object System.IO.MemoryStream
    [System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($stream.GetInputStreamAt(0)).CopyTo($copy)
    $bytes = $copy.ToArray()
    $stream.Dispose(); $synth.Dispose()

    $path = Join-Path $OutDir "$($note.Name).wav"
    [IO.File]::WriteAllBytes($path, $bytes)
    [IO.File]::WriteAllText((Join-Path $OutDir "$($note.Name).txt"), $note.Reference + "`r`n", $utf8)
    $info = Get-WavInfo $bytes
    [pscustomobject]@{
        Sample = "$($note.Name).wav"
        Detail = "$($voice.DisplayName), $([Math]::Round($info.Seconds, 1)) s, $($info.Rate) Hz, $($info.Bits)-bit, $($info.Channels) ch"
        KB = [Math]::Round($bytes.Length / 1KB)
    }
}

$results = @($photos | ForEach-Object { New-NotePhoto $_ }) + @($voices | ForEach-Object { New-VoiceNote $_ })
$results | Format-Table -AutoSize | Out-String -Width 200 | Write-Host
Write-Host "Samples and their words are in $OutDir"
