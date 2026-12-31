@echo off
rem 双击即可编译：产物在 bin\Release\奥法循环验证器_S3.exe
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
echo.
pause
