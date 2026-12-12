@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 2
"%CSC%" /nologo /target:winexe /platform:x86 /optimize+ /win32icon:app.ico /win32manifest:VR.manifest /out:VR.exe Ventanas.cs
if errorlevel 1 exit /b 1
if /i not "%~1"=="test" exit /b 0
"%CSC%" /nologo /target:exe /platform:x86 /define:TEST /main:Tests /win32icon:app.ico /win32manifest:VR.manifest /out:Pruebas.exe Ventanas.cs Pruebas.cs
if errorlevel 1 exit /b 1
Pruebas.exe
exit /b %errorlevel%
