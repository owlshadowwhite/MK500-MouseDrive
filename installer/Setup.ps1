param([switch]$Uninstall)

$ErrorActionPreference = 'Stop'
$installDir = Join-Path $env:LOCALAPPDATA 'MK500 Button Helper'
$app = Join-Path $installDir 'MK500.exe'
$startup = [Environment]::GetFolderPath('Startup', 'Create')
$shortcutPath = Join-Path $startup 'MK500 Button Helper.lnk'
$shell = New-Object -ComObject WScript.Shell

$sessionId = (Get-Process -Id $PID).SessionId
if (Get-Process -Name MK500 -ErrorAction SilentlyContinue | Where-Object SessionId -eq $sessionId) {
    throw 'Close the MK500 tray helper and end the MK500.exe watcher in Task Manager, then try again.'
}

if ($Uninstall) {
    if (Test-Path -LiteralPath $shortcutPath) {
        $shortcut = $shell.CreateShortcut($shortcutPath)
        if ($shortcut.TargetPath -eq $app) { Remove-Item -LiteralPath $shortcutPath }
    }
    foreach ($name in 'MK500.exe', 'audio_decoder.dll', 'mk500-verify.log', 'mk500-watch.log') {
        $file = Join-Path $installDir $name
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
    }
    if ((Test-Path -LiteralPath $installDir) -and -not (Get-ChildItem -LiteralPath $installDir -Force)) {
        Remove-Item -LiteralPath $installDir
    }
    Write-Host 'MK500 Button Helper was uninstalled.'
    exit
}

$source = Join-Path $PSScriptRoot 'MK500.exe'
if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
    throw 'Extract the entire ZIP archive before running Install.cmd.'
}

New-Item -ItemType Directory -Path $installDir -Force | Out-Null
Copy-Item -LiteralPath $source -Destination $app -Force
$decoder = Join-Path $PSScriptRoot 'audio_decoder.dll'
if (Test-Path -LiteralPath $decoder -PathType Leaf) {
    Copy-Item -LiteralPath $decoder -Destination $installDir -Force
}

$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $app
$shortcut.WorkingDirectory = $installDir
$shortcut.Save()
Start-Process -FilePath $app -WorkingDirectory $installDir
Write-Host "Installed MK500 Button Helper to $installDir"
