param(
    [switch]$Preview
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$blender = Join-Path $root '.tools/character/blender-4.2.23-windows-x64/blender.exe'
$assets = Join-Path $root '.tools/character/assets'
$resources = Join-Path $root '.tools/character/cfg'
$output = Join-Path $root '.tools/character/out-detail'
$script = Join-Path $PSScriptRoot 'build_character.py'
$nativeAssets = Join-Path $root 'native/Assets'

foreach ($required in @($blender, $assets, $resources, $script)) {
    if (-not (Test-Path -LiteralPath $required)) {
        throw "Required character build input is missing: $required"
    }
}

New-Item -ItemType Directory -Force -Path $output | Out-Null
$env:BLENDER_USER_RESOURCES = $resources

foreach ($pose in @('stand', 'sit')) {
    $file = if ($pose -eq 'stand') { 'character.glb' } else { 'character-sit.glb' }
    $destination = Join-Path $output $file
    $previewDirectory = if ($Preview) { Join-Path $root ".tools/character/preview-$pose-detail" } else { '' }
    $arguments = @('-b', '--python', $script, '--', $assets, $destination, $previewDirectory, $pose, 'parted')
    & $blender @arguments
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $destination)) {
        throw "Blender failed to build the $pose character"
    }
    $nativeFile = if ($pose -eq 'stand') { 'character-suit-170.glb' } else { 'character-suit-170-sit.glb' }
    Copy-Item -LiteralPath $destination -Destination (Join-Path $nativeAssets $nativeFile) -Force
    Write-Host "Built $pose model and installed $nativeFile"
}

Write-Host "Editable Blender files: $output"
Write-Host 'Reimport native/ in Godot to refresh the character.'
