param(
    [string]$SourcePng = (Join-Path $PSScriptRoot '..\src\CyberManager.UI\Assets\CyberManager.png'),
    [string]$OutputIco = (Join-Path $PSScriptRoot '..\src\CyberManager.UI\Assets\CyberManager.ico'),
    [string]$PreviewDir = ''
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# Rebuilds CyberManager.ico from the 1024 px master PNG.
#
# A plain downscale of the master fades the 13 px teal border to less than one
# pixel at 16..64 px, so the taskbar outline reads dim and broken next to the
# tray icon. Each small frame therefore keeps the master's interior (header,
# window body, pulse) clipped inside a solid teal ring of at least one pixel,
# with rounded corners and a fully opaque edge.

$teal = [System.Drawing.Color]::FromArgb(255, 36, 155, 179)
$sizes = 16, 20, 24, 32, 40, 48, 64, 256

function New-RoundedRectPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$topRadius, [single]$bottomRadius) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    if ($topRadius -le 0.01 -and $bottomRadius -le 0.01) {
        $path.AddRectangle((New-Object System.Drawing.RectangleF($x, $y, $w, $h)))
        return $path
    }
    $tr = [Math]::Max(0, $topRadius)
    $br = [Math]::Max(0, $bottomRadius)
    $path.StartFigure()
    $path.AddLine($x + $tr, $y, $x + $w - $tr, $y)
    if ($tr -gt 0.01) { $path.AddArc($x + $w - 2 * $tr, $y, 2 * $tr, 2 * $tr, 270, 90) }
    $path.AddLine($x + $w, $y + $tr, $x + $w, $y + $h - $br)
    if ($br -gt 0.01) { $path.AddArc($x + $w - 2 * $br, $y + $h - 2 * $br, 2 * $br, 2 * $br, 0, 90) }
    $path.AddLine($x + $w - $br, $y + $h, $x + $br, $y + $h)
    if ($br -gt 0.01) { $path.AddArc($x, $y + $h - 2 * $br, 2 * $br, 2 * $br, 90, 90) }
    $path.AddLine($x, $y + $h - $br, $x, $y + $tr)
    if ($tr -gt 0.01) { $path.AddArc($x, $y, 2 * $tr, 2 * $tr, 180, 90) }
    $path.CloseFigure()
    return $path
}

function Get-Downscaled([System.Drawing.Image]$source, [int]$size) {
    $bitmap = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $attributes = New-Object System.Drawing.Imaging.ImageAttributes
    $attributes.SetWrapMode([System.Drawing.Drawing2D.WrapMode]::TileFlipXY)
    $dest = New-Object System.Drawing.Rectangle(0, 0, $size, $size)
    $graphics.DrawImage($source, $dest, 0, 0, $source.Width, $source.Height, [System.Drawing.GraphicsUnit]::Pixel, $attributes)
    $graphics.Dispose()
    $attributes.Dispose()
    return $bitmap
}

function New-IconFrame([System.Drawing.Image]$source, [int]$size) {
    $down = Get-Downscaled $source $size
    $frame = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($frame)
    $graphics.Clear([System.Drawing.Color]::Transparent)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality

    $radius = [Math]::Max(2.0, [Math]::Round(43.0 * $size / 1024.0, [MidpointRounding]::AwayFromZero))
    $border = [Math]::Max(1.0, [Math]::Round(13.0 * $size / 1024.0, [MidpointRounding]::AwayFromZero))

    $outer = New-RoundedRectPath 0 0 $size $size $radius $radius
    $brush = New-Object System.Drawing.SolidBrush($teal)
    $graphics.FillPath($brush, $outer)

    $innerRadius = [Math]::Max(0.0, $radius - $border)
    $inner = New-RoundedRectPath $border 0 ($size - 2 * $border) ($size - $border) 0 $innerRadius
    $graphics.SetClip($inner, [System.Drawing.Drawing2D.CombineMode]::Replace)
    $graphics.DrawImageUnscaled($down, 0, 0)
    $graphics.ResetClip()

    $brush.Dispose()
    $outer.Dispose()
    $inner.Dispose()
    $graphics.Dispose()
    $down.Dispose()
    return $frame
}

$master = [System.Drawing.Image]::FromFile([IO.Path]::GetFullPath($SourcePng))
if ($master.Width -ne 1024 -or $master.Height -ne 1024) {
    $width = $master.Width
    $height = $master.Height
    $master.Dispose()
    throw "Expected a 1024x1024 master PNG, got ${width}x${height}."
}

$frames = @()
foreach ($size in $sizes) {
    $frame = New-IconFrame $master $size
    $stream = New-Object System.IO.MemoryStream
    $frame.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $frames += [pscustomobject]@{ Size = $size; Data = $stream.ToArray() }
    $stream.Dispose()
    if ($PreviewDir) {
        New-Item -ItemType Directory -Force -Path $PreviewDir | Out-Null
        $frame.Save((Join-Path $PreviewDir ("frame-{0}x{0}.png" -f $size)), [System.Drawing.Imaging.ImageFormat]::Png)
    }
    $frame.Dispose()
}
$master.Dispose()

$stream = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter($stream)
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($frame in $frames) {
    $dimension = if ($frame.Size -ge 256) { [byte]0 } else { [byte]$frame.Size }
    $writer.Write($dimension)
    $writer.Write($dimension)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([uint16]0)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$frame.Data.Length)
    $writer.Write([uint32]$offset)
    $offset += $frame.Data.Length
}
foreach ($frame in $frames) { $writer.Write($frame.Data) }
$writer.Flush()
$target = [IO.Path]::GetFullPath($OutputIco)
[System.IO.File]::WriteAllBytes($target, $stream.ToArray())
$writer.Dispose()
$stream.Dispose()
Write-Output "Wrote $target ($((Get-Item $target).Length) bytes, $($frames.Count) frames)"
