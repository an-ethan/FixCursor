param(
    [Parameter(Mandatory=$true)]
    [string]$SourceImage
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$root = Split-Path $PSScriptRoot -Parent
$assetsDir = Join-Path $root "assets"
if (-not (Test-Path $assetsDir)) { New-Item -ItemType Directory -Path $assetsDir | Out-Null }

$src = [System.Drawing.Bitmap]::FromFile($SourceImage)
$w = $src.Width
$h = $src.Height

# Copy into 32bpp ARGB bitmap
$argb = New-Object System.Drawing.Bitmap($w, $h, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g0 = [System.Drawing.Graphics]::FromImage($argb)
$g0.DrawImage($src, 0, 0, $w, $h)
$g0.Dispose()
$src.Dispose()

# Flood-fill outer white background from borders to transparent using fast LockBits in C#
Add-Type -ReferencedAssemblies System.Drawing @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class IconProcessor {
    public static Bitmap RemoveOuterWhiteAndCrop(Bitmap bmp) {
        int w = bmp.Width;
        int h = bmp.Height;
        Rectangle full = new Rectangle(0, 0, w, h);
        BitmapData data = bmp.LockBits(full, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int stride = data.Stride;
        byte[] buf = new byte[stride * h];
        Marshal.Copy(data.Scan0, buf, 0, buf.Length);

        bool[] visited = new bool[w * h];
        Queue<int> q = new Queue<int>();

        Func<int, int, bool> isNearWhite = (x, y) => {
            int idx = y * stride + x * 4;
            byte b = buf[idx];
            byte g = buf[idx + 1];
            byte r = buf[idx + 2];
            int min = Math.Min(r, Math.Min(g, b));
            int max = Math.Max(r, Math.Max(g, b));
            return min >= 232 && (max - min) <= 22;
        };

        Action<int, int> enqueueIfWhite = (x, y) => {
            int p = y * w + x;
            if (!visited[p] && isNearWhite(x, y)) {
                visited[p] = true;
                q.Enqueue(p);
            }
        };

        for (int x = 0; x < w; x++) { enqueueIfWhite(x, 0); enqueueIfWhite(x, h - 1); }
        for (int y = 0; y < h; y++) { enqueueIfWhite(0, y); enqueueIfWhite(w - 1, y); }

        int[] dx = new int[] { 1, -1, 0, 0 };
        int[] dy = new int[] { 0, 0, 1, -1 };

        while (q.Count > 0) {
            int p = q.Dequeue();
            int x = p % w;
            int y = p / w;
            int idx = y * stride + x * 4;
            buf[idx + 3] = 0; // transparent

            for (int d = 0; d < 4; d++) {
                int nx = x + dx[d];
                int ny = y + dy[d];
                if (nx >= 0 && nx < w && ny >= 0 && ny < h) {
                    int np = ny * w + nx;
                    if (!visited[np] && isNearWhite(nx, ny)) {
                        visited[np] = true;
                        q.Enqueue(np);
                    }
                }
            }
        }

        // Anti-alias soft fringe: 1px pixels adjacent to transparent outer area that are very light
        for (int y = 1; y < h - 1; y++) {
            for (int x = 1; x < w - 1; x++) {
                int p = y * w + x;
                if (visited[p]) continue;
                bool touchesBg = visited[p - 1] || visited[p + 1] || visited[p - w] || visited[p + w];
                if (touchesBg) {
                    int idx = y * stride + x * 4;
                    byte b = buf[idx];
                    byte g = buf[idx + 1];
                    byte r = buf[idx + 2];
                    int lum = (r + g + b) / 3;
                    if (lum > 180) {
                        int alpha = Math.Max(0, Math.Min(255, (255 - lum) * 3));
                        buf[idx + 3] = (byte)alpha;
                    }
                }
            }
        }

        // Find tight bounding box of visible icon
        int minX = w, minY = h, maxX = 0, maxY = 0;
        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                int idx = y * stride + x * 4;
                if (buf[idx + 3] > 20) {
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }
            }
        }

        Marshal.Copy(buf, 0, data.Scan0, buf.Length);
        bmp.UnlockBits(data);

        int cw = Math.Max(1, maxX - minX + 1);
        int ch = Math.Max(1, maxY - minY + 1);
        int side = Math.Max(cw, ch);
        int pad = (int)Math.Round(side * 0.03);
        int outSize = 512;

        Bitmap result = new Bitmap(outSize, outSize, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(result)) {
            g.Clear(Color.Transparent);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            int destPad = (int)Math.Round(outSize * 0.03);
            int destSide = outSize - destPad * 2;
            Rectangle srcRect = new Rectangle(minX, minY, cw, ch);
            Rectangle dstRect = new Rectangle(destPad, destPad, destSide, destSide);
            g.DrawImage(bmp, dstRect, srcRect, GraphicsUnit.Pixel);
        }
        return result;
    }
}
"@

$cleanPng = [IconProcessor]::RemoveOuterWhiteAndCrop($argb)
$argb.Dispose()

$pngPath = Join-Path $assetsDir "app_icon.png"
$cleanPng.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)
Write-Host "Saved transparent PNG: $pngPath"

$icoPath = Join-Path $assetsDir "app.ico"
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$pngBytesList = New-Object System.Collections.Generic.List[byte[]]

foreach ($sz in $sizes) {
    $resized = New-Object System.Drawing.Bitmap($sz, $sz, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($resized)
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.DrawImage($cleanPng, 0, 0, $sz, $sz)
    $g.Dispose()

    $ms = New-Object System.IO.MemoryStream
    $resized.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBytesList.Add($ms.ToArray())
    $ms.Dispose()
    $resized.Dispose()
}

$cleanPng.Dispose()

$fs = New-Object System.IO.FileStream($icoPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]$sizes.Count)

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]
    $data = $pngBytesList[$i]
    $dim = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($dim)
    $bw.Write($dim)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]32)
    $bw.Write([UInt32]$data.Length)
    $bw.Write([UInt32]$offset)
    $offset += $data.Length
}
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $bw.Write($pngBytesList[$i])
}
$bw.Flush()
$bw.Dispose()
$fs.Dispose()
Write-Host "Saved multi-size ICO: $icoPath"
