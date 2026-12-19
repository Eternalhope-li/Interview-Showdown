param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [int]$CropX = 680,
    [int]$CropY = 0,
    [int]$CropSize = 1152
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing.Common

$sourcePath = Join-Path $ProjectRoot "Assets\Resources\Art\Seedream\hero_steam_title.png"
$outputDirectory = Join-Path $ProjectRoot "Assets\Art\Branding"
if (-not (Test-Path -LiteralPath $sourcePath)) {
    throw "Missing branding source image: $sourcePath"
}
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null

$sizes = @(1024, 512, 256, 192, 144, 128, 96, 72, 64, 48, 36, 32, 24, 16)
$source = [System.Drawing.Image]::FromFile($sourcePath)
try {
    if ($CropX -lt 0 -or $CropY -lt 0 -or
        $CropX + $CropSize -gt $source.Width -or
        $CropY + $CropSize -gt $source.Height) {
        throw "Branding crop rectangle is outside the source image."
    }

    $sourceRectangle = New-Object System.Drawing.Rectangle($CropX, $CropY, $CropSize, $CropSize)
    foreach ($size in $sizes) {
        $name = if ($size -eq 512) { "app_icon.png" } else { "app_icon_$size.png" }
        $outputPath = Join-Path $outputDirectory $name
        $bitmap = New-Object System.Drawing.Bitmap(
            $size,
            $size,
            [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $bitmap.SetResolution(96, 96)
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try {
                $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
                $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
                $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
                $destinationRectangle = New-Object System.Drawing.Rectangle(0, 0, $size, $size)
                $graphics.DrawImage(
                    $source,
                    $destinationRectangle,
                    $sourceRectangle,
                    [System.Drawing.GraphicsUnit]::Pixel)
            } finally {
                $graphics.Dispose()
            }
            $bitmap.Save($outputPath, [System.Drawing.Imaging.ImageFormat]::Png)
        } finally {
            $bitmap.Dispose()
        }
        Write-Host "Generated: $outputPath"
    }
} finally {
    $source.Dispose()
}
