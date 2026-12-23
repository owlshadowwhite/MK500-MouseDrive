param([switch]$IncludeDecoder)

$ErrorActionPreference = 'Stop'
$decoder = Join-Path $PSScriptRoot 'audio_decoder.dll'
if ($IncludeDecoder -and -not (Test-Path -LiteralPath $decoder -PathType Leaf)) {
    throw 'Place audio_decoder.dll next to package.ps1 before building a package with voice support.'
}

$stage = Join-Path ([IO.Path]::GetTempPath()) ('MK500-' + [guid]::NewGuid())
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    & (Join-Path $PSScriptRoot 'build.cmd') (Join-Path $stage 'MK500.exe')
    if ($LASTEXITCODE -ne 0) { throw 'MK500 build failed.' }
    & (Join-Path $PSScriptRoot 'installer\build_uninstaller.cmd') (Join-Path $stage 'Uninstall.exe')
    if ($LASTEXITCODE -ne 0) { throw 'MK500 uninstaller build failed.' }

    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'installer\Install.cmd'),
        (Join-Path $PSScriptRoot 'installer\Setup.ps1'),
        (Join-Path $PSScriptRoot 'README.md') -Destination $stage
    $packageName = 'MK500-Windows-x64.zip'
    if ($IncludeDecoder) {
        Copy-Item -LiteralPath $decoder -Destination $stage
        $packageName = 'MK500-Windows-x64-with-decoder.zip'
    }

    $dist = Join-Path $PSScriptRoot 'dist'
    New-Item -ItemType Directory -Path $dist -Force | Out-Null
    $archive = Join-Path $dist $packageName
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $archive -Force
    Write-Output $archive
} finally {
    Get-ChildItem -LiteralPath $stage -File | Remove-Item -Force
    Remove-Item -LiteralPath $stage
}
