@echo off
setlocal
chcp 65001 >nul
echo TIMETABLE AI 진단 기록을 모으고 있습니다.
echo 프로젝트 DB와 백업 파일은 포함하지 않으며 자동 전송하지 않습니다.
"%~dp0TimetableDiagnostics.exe"
set "DIAGNOSTIC_EXIT=%ERRORLEVEL%"
pause
exit /b %DIAGNOSTIC_EXIT%
