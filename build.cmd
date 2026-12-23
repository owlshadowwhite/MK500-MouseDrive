@echo off
setlocal
set "framework=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "winmd=%SystemRoot%\System32\WinMetadata"
set "output=%~1"
if not defined output set "output=%~dp0MK500.exe"

"%framework%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 ^
  /reference:System.Windows.Forms.dll /reference:System.Drawing.dll ^
  /reference:System.Runtime.WindowsRuntime.dll /reference:System.Runtime.InteropServices.WindowsRuntime.dll ^
  /reference:System.Threading.Tasks.dll "/reference:%framework%\System.Runtime.dll" ^
  "/reference:%winmd%\Windows.Foundation.winmd" "/reference:%winmd%\Windows.Devices.winmd" ^
  "/reference:%winmd%\Windows.Storage.winmd" "/out:%output%" "/win32icon:%~dp0MK500.ico" ^
  "%~dp0MK500.cs" "%~dp0WindowsActions.cs" "%~dp0BluetoothButtons.cs" "%~dp0ConnectionWatcher.cs" ^
  "%~dp0MouseMicrophone.cs" "%~dp0VirtualAudioCable.cs" "%~dp0CaptureRoute.cs" "%~dp0MousePresence.cs" ^
  "%~dp0MouseReports.cs" "%~dp0ReceiverButtons.cs" "%~dp0AiAppConfig.cs" "%~dp0AppLauncher.cs" "%~dp0AiAppSelectorForm.cs"
exit /b %errorlevel%
