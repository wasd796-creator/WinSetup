@echo off
setlocal
cd /d "%~dp0"

rem Закрытый крестиком WinSetup остаётся в трее и держит dist\WinSetup.exe — снимаем процесс перед сборкой
taskkill /IM WinSetup.exe /F >nul 2>&1
ping -n 2 127.0.0.1 >nul

set "DOTNET=dotnet"
where dotnet >nul 2>&1 || set "DOTNET=%ProgramFiles%\dotnet\dotnet.exe"

rem Чистим промежуточные файлы: иначе после неудачной публикации инкрементальная сборка
rem пропускает GenerateSingleFileBundle и в dist остаётся exe без вшитого WinSetup.dll
if exist "obj\Release" rmdir /s /q "obj\Release"
if exist "bin\Release" rmdir /s /q "bin\Release"

"%DOTNET%" publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
if errorlevel 1 (
  echo.
  echo BUILD FAILED
  if not defined CI pause
  exit /b 1
)
echo.
echo BUILD OK: dist\WinSetup.exe
