# Draws Blink.ico (the app, folder and tray icon). Run again after changing the design.
Add-Type -AssemblyName System.Drawing
$sizes = 16, 20, 24, 32, 48, 64, 256

function New-Color($r, $g, $b) { [Drawing.Color]::FromArgb($r, $g, $b) }

$images = foreach ($size in $sizes) {
    $bmp = New-Object Drawing.Bitmap($size, $size)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform($size / 256, $size / 256)

    # Rounded tile
    $tile = New-Object Drawing.Drawing2D.GraphicsPath
    $tile.AddArc(4, 4, 112, 112, 180, 90)
    $tile.AddArc(140, 4, 112, 112, 270, 90)
    $tile.AddArc(140, 140, 112, 112, 0, 90)
    $tile.AddArc(4, 140, 112, 112, 90, 90)
    $tile.CloseFigure()
    $back = New-Object Drawing.Drawing2D.LinearGradientBrush(
        (New-Object Drawing.Point(0, 0)), (New-Object Drawing.Point(256, 256)),
        (New-Color 36 110 104), (New-Color 14 30 44))
    $g.FillPath($back, $tile)

    # Eye
    $eye = New-Object Drawing.Drawing2D.GraphicsPath
    $eye.AddBezier(26, 128, 76, 52, 180, 52, 230, 128)
    $eye.AddBezier(230, 128, 180, 204, 76, 204, 26, 128)
    $g.FillPath([Drawing.Brushes]::White, $eye)
    $g.FillEllipse((New-Object Drawing.SolidBrush((New-Color 64 196 150))), 78, 78, 100, 100)
    $g.FillEllipse((New-Object Drawing.SolidBrush((New-Color 14 30 44))), 104, 104, 48, 48)
    $g.FillEllipse([Drawing.Brushes]::White, 134, 100, 24, 24)

    $stream = New-Object IO.MemoryStream
    $bmp.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    if ($size -eq 256) { $bmp.Save("$env:TEMP\Blink-icon.png") }
    $g.Dispose(); $bmp.Dispose()
    , $stream.ToArray()
}

# ICO file: header, one directory entry per size, then the PNG images.
$file = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter($file)
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $side = [byte]($sizes[$i] % 256)
    $w.Write($side); $w.Write($side); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $w.Write([byte[]]$image) }
$w.Flush()
[IO.File]::WriteAllBytes("$PSScriptRoot\Blink.ico", $file.ToArray())
