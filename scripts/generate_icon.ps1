Add-Type -AssemblyName System.Drawing

function New-CursorBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$size

    # Rounded square gradient background (Indigo -> Cyan)
    $pad = $s * 0.06
    $w = $s - (2.0 * $pad)
    $rect = New-Object System.Drawing.RectangleF($pad, $pad, $w, $w)
    $radius = $s * 0.24
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2.0
    $rx = $rect.Right - $d
    $by = $rect.Bottom - $d
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rx, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rx, $by, $d, $d, 0, 90)
    $path.AddArc($rect.X, $by, $d, $d, 90, 90)
    $path.CloseFigure()

    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)),
        (New-Object System.Drawing.PointF($s, $s)),
        [System.Drawing.Color]::FromArgb(255, 37, 99, 235),
        [System.Drawing.Color]::FromArgb(255, 6, 182, 212)
    )
    $g.FillPath($bgBrush, $path)

    # Subtle radar rings in top-left around cursor tip
    $tipX = $s * 0.30
    $tipY = $s * 0.24
    $ringPen1 = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 255, 255, 255), [Math]::Max(1.0, $s * 0.045))
    $r1 = $s * 0.16
    $g.DrawEllipse($ringPen1, $tipX - $r1, $tipY - $r1, $r1 * 2, $r1 * 2)

    if ($size -ge 32) {
        $ringPen2 = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(75, 255, 255, 255), [Math]::Max(1.0, $s * 0.03))
        $r2 = $s * 0.26
        $g.DrawEllipse($ringPen2, $tipX - $r2, $tipY - $r2, $r2 * 2, $r2 * 2)
        $ringPen2.Dispose()
    }

    # Crisp white pointer arrow
    $pts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF(($s * 0.30), ($s * 0.23))),
        (New-Object System.Drawing.PointF(($s * 0.30), ($s * 0.78))),
        (New-Object System.Drawing.PointF(($s * 0.45), ($s * 0.65))),
        (New-Object System.Drawing.PointF(($s * 0.56), ($s * 0.85))),
        (New-Object System.Drawing.PointF(($s * 0.67), ($s * 0.79))),
        (New-Object System.Drawing.PointF(($s * 0.56), ($s * 0.59))),
        (New-Object System.Drawing.PointF(($s * 0.75), ($s * 0.58)))
    )

    # Soft shadow behind cursor
    $shadowOffset = [Math]::Max(1.0, $s * 0.03)
    $shadowPts = @()
    foreach ($p in $pts) {
        $shadowPts += New-Object System.Drawing.PointF(($p.X + $shadowOffset), ($p.Y + $shadowOffset))
    }
    $shadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(70, 15, 23, 42))
    $g.FillPolygon($shadowBrush, [System.Drawing.PointF[]]$shadowPts)

    $whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $g.FillPolygon($whiteBrush, $pts)

    $outlinePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(220, 15, 23, 42), [Math]::Max(1.0, $s * 0.032))
    $outlinePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPolygon($outlinePen, $pts)

    $outlinePen.Dispose()
    $whiteBrush.Dispose()
    $shadowBrush.Dispose()
    $ringPen1.Dispose()
    $bgBrush.Dispose()
    $path.Dispose()
    $g.Dispose()
    return $bmp
}

$assetsDir = Join-Path (Split-Path $PSScriptRoot -Parent) "assets"
if (-not (Test-Path $assetsDir)) { New-Item -ItemType Directory -Path $assetsDir | Out-Null }
$icoPath = Join-Path $assetsDir "app.ico"

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$pngBytesList = New-Object System.Collections.Generic.List[byte[]]

foreach ($sz in $sizes) {
    $bmp = New-CursorBitmap $sz
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBytesList.Add($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

$fs = New-Object System.IO.FileStream($icoPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR header
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]$sizes.Count)

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]
    $data = $pngBytesList[$i]
    $dim = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($dim)             # Width
    $bw.Write($dim)             # Height
    $bw.Write([byte]0)          # ColorCount
    $bw.Write([byte]0)          # Reserved
    $bw.Write([UInt16]1)        # Planes
    $bw.Write([UInt16]32)       # BitCount
    $bw.Write([UInt32]$data.Length) # BytesInRes
    $bw.Write([UInt32]$offset)  # ImageOffset
    $offset += $data.Length
}

for ($i = 0; $i -lt $sizes.Count; $i++) {
    $bw.Write($pngBytesList[$i])
}

$bw.Flush()
$bw.Dispose()
$fs.Dispose()
Write-Host "Generated $icoPath"
