# Generates Gelato canvas print files (image wrap, 2 cm frame) for every product and size.
#
# For each product's master (docs/product-print-masters.csv) and each CanvasSize, the file is the
# front face plus 49 mm per side (34 mm wrap + 15 mm bleed - see docs/gelato-canvas-catalog.md).
# The master is used at full width and centre-cropped in height (the trimmed strips fold behind
# the frame); files above MaxDpi are downscaled. Output: <OutDir>\<collection>\<slug>\<slug>_<W>x<H>cm.jpg
# plus manifest.csv. Re-running skips files that already exist.
param(
    [string]$MastersDir = 'C:\ComfyUI_windows_portable\ComfyUI\output',
    [string]$OutDir = 'C:\Gelato',
    [string]$MapCsv = (Join-Path $PSScriptRoot '..\docs\product-print-masters.csv'),
    [int]$MaxDpi = 300,
    [int]$JpegQuality = 95
)
Add-Type -AssemblyName System.Drawing

$WrapPerSideMm = 49

# Front-face sizes in cm (portrait), matching CatalogSeeder's CanvasSizes.
$Sizes = @(
    @{ W = 20; H = 30 }, @{ W = 30; H = 45 }, @{ W = 40; H = 60 }, @{ W = 50; H = 70 },
    @{ W = 50; H = 75 }, @{ W = 60; H = 90 }, @{ W = 70; H = 100 }
)

$jpegCodec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$encoderParams = New-Object System.Drawing.Imaging.EncoderParameters 1
$encoderParams.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), ([long]$JpegQuality)

New-Item -ItemType Directory -Force $OutDir | Out-Null
$manifestPath = Join-Path $OutDir 'manifest.csv'
$manifest = [System.Collections.Generic.List[object]]::new()
if (Test-Path $manifestPath) { Import-Csv $manifestPath | ForEach-Object { $manifest.Add($_) } }

$rows = Import-Csv $MapCsv
$n = 0
foreach ($row in $rows) {
    $n++
    $collection = Split-Path $row.Product -Parent
    $slug = [IO.Path]::GetFileNameWithoutExtension($row.Product)
    $dir = Join-Path $OutDir (Join-Path $collection $slug)
    New-Item -ItemType Directory -Force $dir | Out-Null

    $pending = $Sizes | Where-Object { -not (Test-Path (Join-Path $dir "${slug}_$($_.W)x$($_.H)cm.jpg")) }
    if (-not $pending) { Write-Host "[$n/$($rows.Count)] $slug - already done"; continue }

    $master = New-Object System.Drawing.Bitmap (Join-Path $MastersDir $row.Master)
    try {
        foreach ($s in $pending) {
            $fileWmm = $s.W * 10 + 2 * $WrapPerSideMm
            $fileHmm = $s.H * 10 + 2 * $WrapPerSideMm

            # Full master width; centre-crop the height to the file's aspect ratio.
            $cropW = $master.Width
            $cropH = [int][Math]::Round($cropW * $fileHmm / $fileWmm)
            if ($cropH -gt $master.Height) { throw "$($row.Master) is too short for $($s.W)x$($s.H) - aspect assumption broken" }
            $cropY = [int](($master.Height - $cropH) / 2)

            $dpi = $cropW / ($fileWmm / 25.4)
            $outW = $cropW; $outH = $cropH
            if ($dpi -gt $MaxDpi) {
                $dpi = $MaxDpi
                $outW = [int][Math]::Round($fileWmm / 25.4 * $MaxDpi)
                $outH = [int][Math]::Round($fileHmm / 25.4 * $MaxDpi)
            }

            $out = New-Object System.Drawing.Bitmap $outW, $outH, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
            $g = [System.Drawing.Graphics]::FromImage($out)
            $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $g.DrawImage($master,
                (New-Object System.Drawing.Rectangle 0, 0, $outW, $outH),
                (New-Object System.Drawing.Rectangle 0, $cropY, $cropW, $cropH),
                [System.Drawing.GraphicsUnit]::Pixel)
            $g.Dispose()
            $out.SetResolution([single]$dpi, [single]$dpi)

            $file = Join-Path $dir "${slug}_$($s.W)x$($s.H)cm.jpg"
            $out.Save($file, $jpegCodec, $encoderParams)
            $out.Dispose()

            $manifest.Add([pscustomobject]@{
                Product = $row.Product; Master = $row.Master; FrontCm = "$($s.W)x$($s.H)"; FileMm = "${fileWmm}x${fileHmm}"
                Pixels = "${outW}x${outH}"; Dpi = [Math]::Round($dpi); File = $file.Substring($OutDir.Length + 1)
                SizeMB = [Math]::Round((Get-Item $file).Length / 1MB, 1)
            })
        }
    } finally { $master.Dispose() }
    $manifest | Export-Csv $manifestPath -NoTypeInformation -Encoding utf8
    Write-Host "[$n/$($rows.Count)] $slug - $(@($pending).Count) files"
}
Write-Host "done: $($manifest.Count) files in $OutDir"
