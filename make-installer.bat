@echo off
setlocal
cd /d "%~dp0"

rem 1. Собираем self-contained WinSetup.exe в dist
call build.bat
if errorlevel 1 exit /b 1

rem 2. Кладём exe, иконку, каталог и иконки в одну папку для Inno Setup
set "STAGE=installer\stage"
if not exist "%STAGE%\icons" mkdir "%STAGE%\icons"
copy /Y "dist\WinSetup.exe" "%STAGE%\WinSetup.exe" >nul
if errorlevel 1 exit /b 1
copy /Y "apps.json" "%STAGE%\apps.json" >nul
if errorlevel 1 exit /b 1
copy /Y "app.ico" "%STAGE%\app.ico" >nul
if errorlevel 1 exit /b 1
robocopy "icons" "%STAGE%\icons" *.png /MIR /NFL /NDL /NJH /NJS /NP >nul
if errorlevel 8 exit /b 1

rem 3. Ищем ISCC.exe (Inno Setup 6 или 7)
set "ISCC="
if exist "%ProgramFiles%\Inno Setup 7\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 7\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not defined ISCC (
  echo Inno Setup ISCC.exe not found. Install Inno Setup 6 or 7.
  exit /b 1
)

if not exist "release" mkdir "release"
"%ISCC%" "installer\WinSetup.iss"
if errorlevel 1 exit /b 1

echo.
echo INSTALLER OK: release\WinSetup-Setup-1.0.0.exe
