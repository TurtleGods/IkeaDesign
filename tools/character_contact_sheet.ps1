$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot
$directory = Join-Path $root '.tools/character'
$font = [System.Drawing.Font]::new('Segoe UI', 17)
$brush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::White)

function Write-Sheet($path, $rows) {
    $tileWidth = 420
    $tileHeight = 480
    $labelHeight = 42
    $bitmap = [System.Drawing.Bitmap]::new($tileWidth * 3, ($tileHeight + $labelHeight) * $rows.Count)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.Clear([System.Drawing.Color]::FromArgb(40,43,48))
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $views = @('front','three-quarter','profile')
    try {
        for ($row=0; $row -lt $rows.Count; $row++) {
            for ($col=0; $col -lt 3; $col++) {
                $source = Join-Path $directory ($rows[$row].Folder + '/' + $rows[$row].Prefix + $views[$col] + '.png')
                $picture = [System.Drawing.Image]::FromFile($source)
                try {
                    $left = $col * $tileWidth
                    $top = $row * ($tileHeight + $labelHeight)
                    $graphics.DrawString(($rows[$row].Label + ' / ' + $views[$col]), $font, $brush, $left+12, $top+7)
                    $graphics.DrawImage($picture, $left, $top+$labelHeight, $tileWidth, $tileHeight)
                } finally { $picture.Dispose() }
            }
        }
        $bitmap.Save((Join-Path $directory $path), [System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
}

try {
    Write-Sheet 'face-refined/portrait-views.png' @(@{ Folder='face-refined'; Prefix=''; Label='Refined' })
    Write-Sheet 'face-refined/proportion-comparison.png' @(
        @{ Folder='face-before'; Prefix='clay-'; Label='Before' },
        @{ Folder='face-refined'; Prefix='clay-'; Label='After' }
    )
} finally { $font.Dispose(); $brush.Dispose() }
