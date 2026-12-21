@echo off
cd /d "%~dp0"
if not exist outputs mkdir outputs
"%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /win32icon:tray.ico /target:winexe /codepage:65001 /optimize+ /out:outputs\GifTray.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Security.dll /r:System.Web.Extensions.dll GifMenu.cs Paste.cs Catalog.cs

if errorlevel 1 exit /b 1
if not exist outputs\Reactions mkdir outputs\Reactions
copy /Y Reactions\*.gif outputs\Reactions\ >nul
