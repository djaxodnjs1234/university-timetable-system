@echo off
setlocal
chcp 65001 >nul
set "CHECKDIR=%LOCALAPPDATA%\TimetableScheduler\logs"
if defined TIMETABLE_DATA_DIRECTORY set "CHECKDIR=%TIMETABLE_DATA_DIRECTORY%\logs"
if not exist "%CHECKDIR%" mkdir "%CHECKDIR%"
set "CHECKFILE=%CHECKDIR%\startup-check.txt"
>"%CHECKFILE%" echo TIMETABLE AI startup check
ver >>"%CHECKFILE%" 2>&1
reg query "HKLM\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64" /v Version /reg:64 >>"%CHECKFILE%" 2>&1
for %%F in (TimetableScheduler.exe TimetableScheduler.runtimeconfig.json hostfxr.dll hostpolicy.dll coreclr.dll Microsoft.WindowsAppRuntime.dll Microsoft.UI.Xaml.dll TimetableScheduler.pri) do (
  if not exist "%~dp0%%F" echo MISSING: %%F >>"%CHECKFILE%"
)
if not exist "%~dp0TimetableScheduler.exe" (
  echo 설치된 프로그램 파일을 찾을 수 없습니다. Setup을 다시 실행해 주세요.
  echo 기록: "%CHECKFILE%"
  pause
  exit /b 1
)
set "DOTNET_HOST_TRACE=1"
set "DOTNET_HOST_TRACEFILE=%CHECKDIR%\startup-host.txt"
type nul >"%DOTNET_HOST_TRACEFILE%"
echo 프로그램을 실행하며 시작 기록을 남깁니다.
echo 프로그램 창이 열리면 확인 후 앱을 닫아 주세요.
echo 창이 뜨지 않으면 아래 폴더의 기록을 담당 개발자에게 전달해 주세요.
echo 기록 폴더: "%CHECKDIR%"
start "" /wait "%~dp0TimetableScheduler.exe"
set "APP_EXIT=%ERRORLEVEL%"
echo App exit code: %APP_EXIT% >>"%CHECKFILE%"
if exist "%~dp0실행오류수집.cmd" call "%~dp0실행오류수집.cmd" /quiet
echo 프로그램 종료 코드: %APP_EXIT%
echo 기록 폴더: "%CHECKDIR%"
pause
exit /b %APP_EXIT%
