$ErrorActionPreference = 'Stop'
$portable = Join-Path $PSScriptRoot '.tools\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe'
if (Test-Path -LiteralPath $portable) {
    & $portable --path (Join-Path $PSScriptRoot 'native')
} else {
    $installed = Get-Command godot -ErrorAction SilentlyContinue
    if (-not $installed) { throw 'Install Godot 4.7.2 .NET or download its portable editor into .tools.' }
    & $installed.Source --path (Join-Path $PSScriptRoot 'native')
}
