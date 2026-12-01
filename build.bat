@echo off
setlocal
cd /d "%~dp0"

set CSC=%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%windir%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo [ERROR] csc.exe not found. Need .NET Framework 4.x.
    pause
    exit /b 1
)

echo Building...
"%CSC%" /nologo /target:winexe /codepage:65001 /optimize+ /platform:anycpu ^
    /out:"naiwa-pet.exe" ^
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Core.dll ^
    src\NaiwaPet.cs

if errorlevel 1 (
    echo [ERROR] Build failed.
    pause
    exit /b 1
)

echo.
echo Build OK: naiwa-pet.exe
echo Run it by double-clicking naiwa-pet.exe
pause
