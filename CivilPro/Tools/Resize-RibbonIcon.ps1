param(
    [Parameter(Mandatory = $true)]
    [string]$SourceImage,
    [Parameter(Mandatory = $true)]
    [string]$DestinationFolder,
    [string]$Name = 'Solid-Export_Icon'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Path $DestinationFolder -Force | Out-Null

# Always use the original artwork, rather than enlarging a 16-pixel export.
$sourceBitmap = [System.Drawing.Image]::FromFile((Resolve-Path -LiteralPath $SourceImage).Path)
try {
    foreach ($size in @(32, 16)) {
        $filename = if ($size -eq 32) { "$Name.png" } else { "${Name}_16.png" }
        $outputPath = Join-Path $DestinationFolder $filename
        $bitmap = New-Object System.Drawing.Bitmap $size, $size
        $graphics = $null
        try {
            # WPF interprets pixel dimensions using DPI. 96 DPI makes this a
            # 32x32 logical-pixel image for the large ribbon button.
            $bitmap.SetResolution(96, 96)
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            $graphics.Clear([System.Drawing.Color]::Transparent)
            $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
            $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

            $scale = [Math]::Min($size / $sourceBitmap.Width, $size / $sourceBitmap.Height)
            $width = [single]($sourceBitmap.Width * $scale)
            $height = [single]($sourceBitmap.Height * $scale)
            $x = [single](($size - $width) / 2)
            $y = [single](($size - $height) / 2)
            $graphics.DrawImage($sourceBitmap, $x, $y, $width, $height)
            $bitmap.Save($outputPath, [System.Drawing.Imaging.ImageFormat]::Png)
            Get-Item -LiteralPath $outputPath
        }
        finally {
            if ($null -ne $graphics) { $graphics.Dispose() }
            $bitmap.Dispose()
        }
    }
}
finally {
    $sourceBitmap.Dispose()
}
