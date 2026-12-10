$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$releaseDirectory = Join-Path $PSScriptRoot 'release'
$archivePath = Join-Path $releaseDirectory 'Homeform-Windows.zip'
$runtimeDirectory = Join-Path $releaseDirectory 'data_Homeform_windows_x86_64'
$files = @(
    Get-Item -LiteralPath (Join-Path $releaseDirectory 'Homeform-Windows.exe')
    Get-Item -LiteralPath (Join-Path $releaseDirectory 'Homeform-Windows.pck')
) + @(Get-ChildItem -LiteralPath $runtimeDirectory -File -Recurse | Where-Object { $_.Extension -ne '.TMP' })

$aiDirectory = Join-Path $releaseDirectory 'ai'
if (Test-Path -LiteralPath $aiDirectory) {
    $files += @(Get-ChildItem -LiteralPath $aiDirectory -File -Recurse)
}

if (Test-Path -LiteralPath $archivePath) {
    Remove-Item -LiteralPath $archivePath -Force
}

$archive = [System.IO.Compression.ZipFile]::Open($archivePath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in $files) {
        $entryName = [System.IO.Path]::GetRelativePath($releaseDirectory, $file.FullName).Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $archive, $file.FullName, $entryName, [System.IO.Compression.CompressionLevel]::Optimal
        ) | Out-Null
    }
}
finally {
    $archive.Dispose()
}

Write-Output "Created $archivePath with $($files.Count) files."
