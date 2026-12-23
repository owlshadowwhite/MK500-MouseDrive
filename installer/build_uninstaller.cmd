@echo off
setlocal
set "framework=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "output=%~1"
if not defined output set "output=%~dp0..\Uninstall.exe"

"%framework%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 ^
  /reference:System.Windows.Forms.dll /reference:System.Drawing.dll ^
  "/out:%output%" "/win32icon:%~dp0..\MK500.ico" ^
  "%~dp0Uninstaller.cs" "%~dp0UninstallEngine.cs"
exit /b %errorlevel%
