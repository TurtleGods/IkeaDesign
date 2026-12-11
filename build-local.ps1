param(
    [ValidateSet('Windows', 'macOS', 'Both')]
    [string]$Platform = 'Both'
)

$ErrorActionPreference = 'Stop'
$godot = Join-Path $PSScriptRoot '.tools/godot/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'
if (-not (Test-Path -LiteralPath $godot)) { throw 'Portable Godot .NET editor is missing. See README.md.' }
$projectDirectory = Join-Path $PSScriptRoot 'native'
$releaseDirectory = Join-Path $PSScriptRoot 'release'
New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null

& dotnet build (Join-Path $projectDirectory 'Homeform.csproj')
if ($LASTEXITCODE -ne 0) { throw 'C# build failed.' }
if ($Platform -in 'Windows', 'Both') {
    & $godot --headless --path $projectDirectory --export-release 'Windows Desktop' (Join-Path $releaseDirectory 'Homeform-Windows.exe')
    if ($LASTEXITCODE -ne 0) { throw 'Windows export failed.' }
    & (Join-Path $PSScriptRoot 'package-windows.ps1')
    $launchArguments = @('--headless', '--quit-after', '30', '--log-file', ('"' + (Join-Path $releaseDirectory 'windows-launch-check.log') + '"'))
    $launchCheck = Start-Process -FilePath (Join-Path $releaseDirectory 'Homeform-Windows.exe') -ArgumentList $launchArguments -WindowStyle Hidden -PassThru
    if (-not $launchCheck.WaitForExit(60000)) { $launchCheck.Kill(); throw 'Exported Windows app launch timed out.' }
    if ($launchCheck.ExitCode -ne 0) { throw 'Exported Windows app failed to launch.' }
}
if ($Platform -in 'macOS', 'Both') {
    & $godot --headless --path $projectDirectory --export-release 'macOS' (Join-Path $releaseDirectory 'Homeform-macOS.zip')
    if ($LASTEXITCODE -ne 0) { throw 'macOS export failed.' }
}
foreach ($name in @('Windows', 'macOS') | Where-Object { $Platform -eq 'Both' -or $_ -eq $Platform }) {
    $archive = Join-Path $releaseDirectory "Homeform-$name.zip"
    $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $([System.IO.Path]::GetFileName($archive))" | Set-Content -LiteralPath "$archive.sha256" -Encoding ascii
    Get-Item -LiteralPath $archive | Select-Object FullName, Length, LastWriteTime
}
