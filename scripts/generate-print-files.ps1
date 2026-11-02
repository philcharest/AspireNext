# Generates Gelato canvas print files (2 cm frame) for every product and size.
#
# For each product's master (docs/product-print-masters.csv) and each CanvasSize, the file is the
# front face plus 49 mm per side (34 mm wrap + 15 mm bleed - see docs/gelato-canvas-catalog.md).
# Gelato's API has no wrap option - it prints the file as given - so the wrap style is baked in here,
# matching each product's WrapStyle:
#   -Wrap Image  (default) The master is used at full width and centre-cropped in height (the trimmed
#                strips fold behind the frame); the artwork continues around the sides.
#                Output: <slug>_<W>x<H>cm.jpg
#   -Wrap Mirror The whole master (centre-cropped to the front face's shape) goes on the front; each
#                49 mm border is a mirror image of the adjacent edge. Output: <slug>_<W>x<H>cm_mirror.jpg
# Files above MaxDpi are downscaled. Output goes to <OutDir>\<collection>\<slug>\ plus manifest.csv.
# Re-running skips files that already exist.
param(
    [ValidateSet('Image', 'Mirror')]
    [string]$Wrap = 'Image',
    [string]$MastersDir = 'C:\ComfyUI_windows_portable\ComfyUI\output',
    [string]$OutDir = 'C:\Gelato',
    [string]$MapCsv = (Join-Path $PSScriptRoot '..\docs\product-print-masters.csv'),
    [int]$MaxDpi = 300,
    [int]$JpegQuality = 95
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$WrapPerSideMm = 49
$Suffix = if ($Wrap -eq 'Mirror') { '_mirror' } else { '' }

# Front-face sizes in cm (portrait), matching CatalogSeeder's CanvasSizes.
$Sizes = @(
    @{ W = 20; H = 30 }, @{ W = 30; H = 45 }, @{ W = 40; H = 60 }, @{ W = 50; H = 70 },
    @{ W = 50; H = 75 }, @{ W = 60; H = 90 }, @{ W = 70; H = 100 }
)

$jpegCodec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$encoderParams = New-Object System.Drawing.Imaging.EncoderParameters 1
$encoderParams.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), ([long]$JpegQuality)

function New-Canvas([int]$w, [int]$h) {
    $bmp = New-Object System.Drawing.Bitmap $w, $h, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    return $bmp, $g
}

function Get-Dpi([double]$srcPx, [double]$mm) { [Math]::Min($MaxDpi, $srcPx / ($mm / 25.4)) }
function MmToPx([double]$mm, [double]$dpi) { [int][Math]::Round($mm / 25.4 * $dpi) }

# Image wrap: full master width, height centre-cropped to the whole file's shape.
function New-ImageWrapFile($master, [int]$fileWmm, [int]$fileHmm) {
    $cropW = $master.Width
    $cropH = [int][Math]::Round($cropW * $fileHmm / $fileWmm)
    if ($cropH -gt $master.Height) { throw "master is too short for ${fileWmm}x${fileHmm}mm - aspect assumption broken" }
    $dpi = Get-Dpi $cropW $fileWmm
    $out, $g = New-Canvas (MmToPx $fileWmm $dpi) (MmToPx $fileHmm $dpi)
    $g.DrawImage($master,
        (New-Object System.Drawing.Rectangle 0, 0, $out.Width, $out.Height),
        (New-Object System.Drawing.Rectangle 0, ([int](($master.Height - $cropH) / 2)), $cropW, $cropH),
        [System.Drawing.GraphicsUnit]::Pixel)
    $g.Dispose()
    return $out, $dpi
}

# Mirror wrap: the master centre-cropped to the FRONT face's shape fills the front; the borders are
# mirrored copies of the front's edges (corners flipped both ways), so the edges meet seamlessly.
function New-MirrorWrapFile($master, [int]$frontWmm, [int]$frontHmm) {
    $frontRatio = $frontWmm / $frontHmm
    if ($frontRatio -gt ($master.Width / $master.Height)) {
        $srcW = $master.Width; $srcH = [int][Math]::Round($srcW / $frontRatio)
    } else {
        $srcH = $master.Height; $srcW = [int][Math]::Round($srcH * $frontRatio)
    }
    $src = New-Object System.Drawing.Rectangle ([int](($master.Width - $srcW) / 2)), ([int](($master.Height - $srcH) / 2)), $srcW, $srcH

    $dpi = Get-Dpi $srcW $frontWmm
    $fw = MmToPx $frontWmm $dpi; $fh = MmToPx $frontHmm $dpi; $b = MmToPx $WrapPerSideMm $dpi

    $front, $fg = New-Canvas $fw $fh
    $fg.DrawImage($master, (New-Object System.Drawing.Rectangle 0, 0, $fw, $fh), $src, [System.Drawing.GraphicsUnit]::Pixel)
    $fg.Dispose()

    $out, $g = New-Canvas ($fw + 2 * $b) ($fh + 2 * $b)
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
    # TileFlipXY stops edge pixels bleeding in from outside each source strip while resampling.
    $attrs = New-Object System.Drawing.Imaging.ImageAttributes
    $attrs.SetWrapMode([System.Drawing.Drawing2D.WrapMode]::TileFlipXY)
    $pixel = [System.Drawing.GraphicsUnit]::Pixel
    function Pt($x, $y) { New-Object System.Drawing.Point $x, $y }
    function Rect($x, $y, $w, $h) { New-Object System.Drawing.Rectangle $x, $y, $w, $h }
    # DrawImage(image, [upper-left, upper-right, lower-left], srcRect): swapping points flips the copy.
    $g.DrawImage($front, [System.Drawing.Point[]]@((Pt $b $b), (Pt ($b + $fw) $b), (Pt $b ($b + $fh))), (Rect 0 0 $fw $fh), $pixel, $attrs)
    $g.DrawImage($front, [System.Drawing.Point[]]@((Pt $b $b), (Pt 0 $b), (Pt $b ($b + $fh))), (Rect 0 0 $b $fh), $pixel, $attrs)                                   # left
    $g.DrawImage($front, [System.Drawing.Point[]]@((Pt (2 * $b + $fw) $b), (Pt ($b + $fw) $b), (Pt (2 * $b + $fw) ($b + $fh))), (Rect ($fw - $b) 0 $b $fh), $pixel, $attrs) # right
    $g.DrawImage($front, [System.Drawing.Point[]]@((Pt $b $b), (Pt ($b + $fw) $b), (Pt $b 0)), (Rect 0 0 $fw $b), $pixel, $attrs)                                     # top
    $g.DrawImage($front, [System.Drawing.Point[]]@((Pt $b (2 * $b + $fh)), (Pt ($b + $fw) (2 * $b + $fh)), (Pt $b ($b + $fh))), (Rect 0 ($fh - $b) $fw $b), $pixel, $attrs) # bottom
    $g.DrawImage($front, [System.Drawing.Point[]]@((Pt $b $b), (Pt 0 $b), (Pt $b 0)), (Rect 0 0 $b $b), $pixel, $attrs)                                              # top-left
    $g.DrawImage($front, [System.Drawing.Point[]]@((Pt (2 * $b + $fw) $b), (Pt ($b + $fw) $b), (Pt (2 * $b + $fw) 0)), (Rect ($fw - $b) 0 $b $b), $pixel, $attrs)     # top-right
    $g.DrawImage($front, [System.Drawing.Point[]]@((Pt $b (2 * $b + $fh)), (Pt 0 (2 * $b + $fh)), (Pt $b ($b + $fh))), (Rect 0 ($fh - $b) $b $b), $pixel, $attrs)     # bottom-left
    $g.DrawImage($front, [System.Drawing.Point[]]@((Pt (2 * $b + $fw) (2 * $b + $fh)), (Pt ($b + $fw) (2 * $b + $fh)), (Pt (2 * $b + $fw) ($b + $fh))), (Rect ($fw - $b) ($fh - $b) $b $b), $pixel, $attrs) # bottom-right
    $g.Dispose(); $attrs.Dispose(); $front.Dispose()
    return $out, $dpi
}

New-Item -ItemType Directory -Force $OutDir | Out-Null
$manifestPath = Join-Path $OutDir 'manifest.csv'
$manifest = [System.Collections.Generic.List[object]]::new()
if (Test-Path $manifestPath) {
    # Rows written before mirror wrap existed have no Wrap column - they're all image wrap.
    Import-Csv $manifestPath | ForEach-Object {
        $manifest.Add([pscustomobject]@{
            Product = $_.Product; Master = $_.Master; Wrap = if ($_.Wrap) { $_.Wrap } else { 'Image' }
            FrontCm = $_.FrontCm; FileMm = $_.FileMm; Pixels = $_.Pixels; Dpi = $_.Dpi; File = $_.File; SizeMB = $_.SizeMB
        })
    }
}

$rows = @(Import-Csv $MapCsv)
$n = 0
foreach ($row in $rows) {
    $n++
    $collection = Split-Path $row.Product -Parent
    $slug = [IO.Path]::GetFileNameWithoutExtension($row.Product)
    $dir = Join-Path $OutDir (Join-Path $collection $slug)
    New-Item -ItemType Directory -Force $dir | Out-Null

    $pending = $Sizes | Where-Object { -not (Test-Path (Join-Path $dir "${slug}_$($_.W)x$($_.H)cm$Suffix.jpg")) }
    if (-not $pending) { Write-Host "[$n/$($rows.Count)] $slug - already done"; continue }

    $master = New-Object System.Drawing.Bitmap (Join-Path $MastersDir $row.Master)
    try {
        foreach ($s in $pending) {
            $fileWmm = $s.W * 10 + 2 * $WrapPerSideMm
            $fileHmm = $s.H * 10 + 2 * $WrapPerSideMm
            $out, $dpi = if ($Wrap -eq 'Mirror') { New-MirrorWrapFile $master ($s.W * 10) ($s.H * 10) }
                         else { New-ImageWrapFile $master $fileWmm $fileHmm }
            $out.SetResolution([single]$dpi, [single]$dpi)

            $file = Join-Path $dir "${slug}_$($s.W)x$($s.H)cm$Suffix.jpg"
            $out.Save($file, $jpegCodec, $encoderParams)
            $manifest.Add([pscustomobject]@{
                Product = $row.Product; Master = $row.Master; Wrap = $Wrap; FrontCm = "$($s.W)x$($s.H)"
                FileMm = "${fileWmm}x${fileHmm}"; Pixels = "$($out.Width)x$($out.Height)"; Dpi = [Math]::Round($dpi)
                File = $file.Substring($OutDir.Length + 1); SizeMB = [Math]::Round((Get-Item $file).Length / 1MB, 1)
            })
            $out.Dispose()
        }
    } finally { $master.Dispose() }
    $manifest | Export-Csv $manifestPath -NoTypeInformation -Encoding utf8
    Write-Host "[$n/$($rows.Count)] $slug - $(@($pending).Count) $Wrap-wrap files"
}
Write-Host "done: $($manifest.Count) files in $OutDir"
