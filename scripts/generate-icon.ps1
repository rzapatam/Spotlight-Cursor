param(
    [string]$OutputPath = "$PSScriptRoot\..\src\SpotlightCursor\Assets\app.ico"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$outDir = Split-Path -Parent $OutputPath
if (-not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}

function New-SpotlightBitmap {
    param([int]$Size)

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = $null
    $bgBrush = $null
    $haloFill = $null
    $ringPen = $null
    $arrowBrush = $null
    $arrowPen = $null

    try {
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)

        $pad = [Math]::Max(1.0, $Size * 0.06)
        $rect = New-Object System.Drawing.RectangleF($pad, $pad, ($Size - 2 * $pad), ($Size - 2 * $pad))

        # Dark circular badge background
        $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            $rect,
            [System.Drawing.Color]::FromArgb(255, 24, 30, 44),
            [System.Drawing.Color]::FromArgb(255, 14, 18, 28),
            45.0
        )
        $g.FillEllipse($bgBrush, $rect)

        # Golden spotlight halo ring
        $haloPad = $Size * 0.16
        $haloRect = New-Object System.Drawing.RectangleF($haloPad, $haloPad, ($Size - 2 * $haloPad), ($Size - 2 * $haloPad))
        $haloFill = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(95, 255, 213, 0))
        $g.FillEllipse($haloFill, $haloRect)

        $ringPenWidth = [Math]::Max(1.5, $Size * 0.085)
        $ringPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 255, 213, 0), $ringPenWidth)
        $g.DrawEllipse($ringPen, $haloRect)

        # Crisp white pointer arrow with dark outline
        $s = $Size / 64.0
        $pts = [System.Drawing.PointF[]]@(
            (New-Object System.Drawing.PointF((24 * $s), (18 * $s))),
            (New-Object System.Drawing.PointF((24 * $s), (46 * $s))),
            (New-Object System.Drawing.PointF((31 * $s), (39.5 * $s))),
            (New-Object System.Drawing.PointF((36.5 * $s), (50 * $s))),
            (New-Object System.Drawing.PointF((41 * $s), (47.8 * $s))),
            (New-Object System.Drawing.PointF((35.5 * $s), (37.5 * $s))),
            (New-Object System.Drawing.PointF((45 * $s), (37.5 * $s)))
        )
        $arrowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
        $arrowPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(230, 15, 20, 30), [Math]::Max(1.0, 2.2 * $s))
        $arrowPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
        $g.FillPolygon($arrowBrush, $pts)
        $g.DrawPolygon($arrowPen, $pts)

        return $bmp
    }
    catch {
        if ($bmp) { $bmp.Dispose() }
        throw
    }
    finally {
        if ($arrowPen) { $arrowPen.Dispose() }
        if ($arrowBrush) { $arrowBrush.Dispose() }
        if ($ringPen) { $ringPen.Dispose() }
        if ($haloFill) { $haloFill.Dispose() }
        if ($bgBrush) { $bgBrush.Dispose() }
        if ($g) { $g.Dispose() }
    }
}

$sizes = @(16, 32, 48, 64, 128, 256)
$pngStreams = New-Object System.Collections.Generic.List[byte[]]

foreach ($sz in $sizes) {
    $bmp = $null
    $ms = $null
    try {
        $bmp = New-SpotlightBitmap -Size $sz
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $pngStreams.Add($ms.ToArray())
    }
    finally {
        if ($ms) { $ms.Dispose() }
        if ($bmp) { $bmp.Dispose() }
    }
}

$fs = $null
$bw = $null
try {
    $fs = [System.IO.File]::Create($OutputPath)
    $bw = New-Object System.IO.BinaryWriter($fs)

    # ICONDIR header
    $bw.Write([uint16]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]$sizes.Count)

    $offset = 6 + (16 * $sizes.Count)
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $sz = $sizes[$i]
        $data = $pngStreams[$i]
        $dim = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
        $bw.Write($dim)
        $bw.Write($dim)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([uint16]1)
        $bw.Write([uint16]32)
        $bw.Write([uint32]$data.Length)
        $bw.Write([uint32]$offset)
        $offset += $data.Length
    }

    foreach ($data in $pngStreams) {
        $bw.Write($data)
    }

    $bw.Flush()
}
finally {
    if ($bw) { $bw.Dispose() }
    if ($fs) { $fs.Dispose() }
}

Write-Host "Generated icon at $OutputPath ($((Get-Item $OutputPath).Length) bytes)"
