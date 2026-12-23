param([switch]$Uninstall)

$ErrorActionPreference = 'Stop'
$installDir = Join-Path $env:LOCALAPPDATA 'MK500 Button Helper'
$app = Join-Path $installDir 'MK500.exe'
$uninstaller = Join-Path $installDir 'Uninstall.exe'
$startup = [Environment]::GetFolderPath('Startup', 'Create')
$shortcutPath = Join-Path $startup 'MK500 Button Helper.lnk'
$regPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MK500ButtonHelper'
$shell = New-Object -ComObject WScript.Shell
$sessionId = (Get-Process -Id $PID).SessionId

function Stop-Mk500Processes {
    $ev = $null
    if ([System.Threading.EventWaitHandle]::TryOpenExisting('Local\HanvonMK500Shutdown', [ref]$ev)) {
        try { $ev.Set() | Out-Null } catch {} finally { $ev.Dispose() }
        Start-Sleep -Milliseconds 900
    }
    for ($pass = 0; $pass -lt 3; $pass++) {
        $procs = Get-Process -Name MK500 -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq $sessionId }
        if (-not $procs) { break }
        $procs | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 250
    }
}

if ($Uninstall) {
    $localUninstaller = Join-Path $PSScriptRoot 'Uninstall.exe'
    if (Test-Path -LiteralPath $uninstaller -PathType Leaf) {
        Start-Process -FilePath $uninstaller -Wait
        exit
    }
    if (Test-Path -LiteralPath $localUninstaller -PathType Leaf) {
        Start-Process -FilePath $localUninstaller -Wait
        exit
    }
    Stop-Mk500Processes
    if (Test-Path -LiteralPath $shortcutPath) { Remove-Item -LiteralPath $shortcutPath -Force }
    if (Test-Path -LiteralPath $regPath) { Remove-Item -LiteralPath $regPath -Recurse -Force }
    foreach ($name in 'MK500.exe', 'Uninstall.exe', 'audio_decoder.dll', 'ai_apps.cfg', 'antigravity.path', 'fastfly.path', 'mk500-verify.log', 'mk500-watch.log') {
        $file = Join-Path $installDir $name
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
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

Stop-Mk500Processes
New-Item -ItemType Directory -Path $installDir -Force | Out-Null
Copy-Item -LiteralPath $source -Destination $app -Force

$sourceUninstaller = Join-Path $PSScriptRoot 'Uninstall.exe'
if (Test-Path -LiteralPath $sourceUninstaller -PathType Leaf) {
    Copy-Item -LiteralPath $sourceUninstaller -Destination $uninstaller -Force
}
$decoder = Join-Path $PSScriptRoot 'audio_decoder.dll'
if (Test-Path -LiteralPath $decoder -PathType Leaf) {
    Copy-Item -LiteralPath $decoder -Destination $installDir -Force
}

$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $app
$shortcut.WorkingDirectory = $installDir
$shortcut.Save()

$sizeKb = [int][Math]::Ceiling(((Get-ChildItem -LiteralPath $installDir -File | Measure-Object Length -Sum).Sum) / 1KB)
New-Item -Path $regPath -Force | Out-Null
Set-ItemProperty -Path $regPath -Name 'DisplayName' -Value '汉王 MK500 按键助手'
Set-ItemProperty -Path $regPath -Name 'DisplayVersion' -Value '1.2.0'
Set-ItemProperty -Path $regPath -Name 'Publisher' -Value 'MK500-MouseDrive'
Set-ItemProperty -Path $regPath -Name 'InstallLocation' -Value $installDir
Set-ItemProperty -Path $regPath -Name 'DisplayIcon' -Value $app
Set-ItemProperty -Path $regPath -Name 'NoModify' -Type DWord -Value 1
Set-ItemProperty -Path $regPath -Name 'NoRepair' -Type DWord -Value 1
Set-ItemProperty -Path $regPath -Name 'EstimatedSize' -Type DWord -Value $sizeKb
if (Test-Path -LiteralPath $uninstaller -PathType Leaf) {
    Set-ItemProperty -Path $regPath -Name 'UninstallString' -Value "`"$uninstaller`""
    Set-ItemProperty -Path $regPath -Name 'QuietUninstallString' -Value "`"$uninstaller`" --silent"
}

Start-Process -FilePath $app -WorkingDirectory $installDir
Write-Host "Installed MK500 Button Helper to $installDir"
