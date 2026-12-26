@echo off
chcp 65001 >nul
setlocal
title HTSW工具箱 SolidWorks 插件安装
net session >nul 2>&1
if errorlevel 1 (
  echo 正在请求管理员权限...
  powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$p = Start-Process -FilePath '%~f0' -Verb RunAs -PassThru; $p.WaitForExit(); exit $p.ExitCode"
  exit /b %errorlevel%
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0安装.ps1" %*
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" (
  echo.
  echo 安装/卸载失败，退出码 %RC%。
  echo 请查看上方错误信息，按任意键关闭本窗口。
) else (
  echo.
  echo 安装/卸载完成。请确认上方安装结果，按任意键关闭本窗口。
)
pause >nul
exit /b %RC%