param([string]$OutputPath = (Join-Path $PSScriptRoot 'assets/dot-studio.ico'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$sizes = @(16,24,32,48,64,128,256)
$images = @()
foreach ($size in $sizes) {
    $bitmap = New-Object System.Drawing.Bitmap($size,$size)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(245,245,233))
    $stream = New-Object System.IO.MemoryStream
    try {
        $g.Clear([System.Drawing.Color]::FromArgb(20,20,20))
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $scale = [single]($size / 1024.0)
        $g.ScaleTransform($scale,$scale)
        $saved = $g.Save()
        $g.TranslateTransform(512,512)
        $g.RotateTransform(-45)
        $g.TranslateTransform(-512,-512)
        $points = [System.Drawing.PointF[]]@(
            (New-Object System.Drawing.PointF(192,512)),
            (New-Object System.Drawing.PointF(304,424)),
            (New-Object System.Drawing.PointF(304,600))
        )
        $g.FillPolygon($brush,$points)
        $g.FillRectangle($brush,336,424,344,176)
        $g.FillRectangle($brush,712,424,120,176)
        $g.Restore($saved)
        $g.FillRectangle($brush,700,604,64,64)
        $g.FillRectangle($brush,604,700,64,64)
        $g.FillRectangle($brush,700,700,64,64)
        $g.FillRectangle($brush,796,796,64,64)
        $bitmap.Save($stream,[System.Drawing.Imaging.ImageFormat]::Png)
        $images += ,($stream.ToArray())
    } finally {
        $stream.Dispose(); $brush.Dispose(); $g.Dispose(); $bitmap.Dispose()
    }
}
$file = [System.IO.File]::Create($OutputPath)
$writer = New-Object System.IO.BinaryWriter($file)
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i=0; $i -lt $sizes.Count; $i++) {
        $dimension = [byte]($sizes[$i] % 256)
        $writer.Write($dimension); $writer.Write($dimension)
        $writer.Write([byte]0); $writer.Write([byte]0)
        $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([uint32]$images[$i].Length); $writer.Write([uint32]$offset)
        $offset += $images[$i].Length
    }
    foreach ($bytes in $images) { $writer.Write([byte[]]$bytes) }
} finally { $writer.Dispose(); $file.Dispose() }
