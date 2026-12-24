@echo off
setlocal
cd /d "%~dp0"
set "CSC=%windir%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist bin mkdir bin
"%CSC%" /nologo /target:winexe /optimize+ /out:bin\NetSpeedMeter.exe /r:System.dll,System.Drawing.dll,System.Windows.Forms.dll NetSpeedMeter.cs
if errorlevel 1 exit /b 1
if /i not "%~1"=="test" exit /b 0
set "TESTDIR=bin\tests-%RANDOM%-%RANDOM%"
mkdir "%TESTDIR%" || exit /b 1
copy /y bin\NetSpeedMeter.exe "%TESTDIR%\" >nul || exit /b 1
"%CSC%" /nologo /r:bin\NetSpeedMeter.exe /out:%TESTDIR%\Test.exe Test.cs
if errorlevel 1 exit /b 1
%TESTDIR%\Test.exe %2
exit /b %errorlevel%
