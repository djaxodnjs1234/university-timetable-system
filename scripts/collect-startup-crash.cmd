@echo off
setlocal
chcp 65001 >nul
if exist "%~dp0TimetableDiagnostics.exe" (
  "%~dp0TimetableDiagnostics.exe" --events-only
  exit /b
)
set "CRASHDIR=%LOCALAPPDATA%\TimetableScheduler\logs"
if defined TIMETABLE_DATA_DIRECTORY set "CRASHDIR=%TIMETABLE_DATA_DIRECTORY%\logs"
if not exist "%CRASHDIR%" mkdir "%CRASHDIR%"
set "CRASHFILE=%CRASHDIR%\startup-crash.txt"
>"%CRASHFILE%" echo TIMETABLE AI Windows crash events
ver >>"%CRASHFILE%" 2>&1
>>"%CRASHFILE%" echo Recent Application Error / Windows Error Reporting events for TimetableScheduler.exe only.
>>"%CRASHFILE%" echo Time range: last 7 days. Maximum: 20 events, newest first.
>>"%CRASHFILE%" echo.
"%SystemRoot%\System32\wevtutil.exe" qe Application /q:"*[System[(EventID=1000 or EventID=1001) and TimeCreated[timediff(@SystemTime) <= 604800000]] and EventData[Data='TimetableScheduler.exe']]" /rd:true /c:20 /f:text >>"%CRASHFILE%" 2>&1
set "CRASH_EXIT=%ERRORLEVEL%"
>>"%CRASHFILE%" echo.
>>"%CRASHFILE%" echo Event query exit code: %CRASH_EXIT%
if "%CRASH_EXIT%"=="0" (
  echo 오류 기록 확인을 마쳤습니다. 아래 파일을 담당 개발자에게 전달해 주세요.
  echo 기록에 오류 항목이 없으면 앱을 다시 실행한 뒤 이 파일을 한 번 더 실행해 주세요.
) else (
  echo Windows 오류 기록을 읽지 못했습니다. 아래 파일을 담당 개발자에게 전달해 주세요.
)
echo "%CRASHFILE%"
echo 기존 실행 기록과 프로젝트 자료는 변경하지 않습니다.
if /i not "%~1"=="/quiet" pause
exit /b %CRASH_EXIT%
