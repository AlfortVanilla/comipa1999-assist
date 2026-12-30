@echo off
cd /d "%~dp0"
if not exist "tool\main.ps1" (
  echo.
  echo 先に zip を右クリックして「すべて展開」をしてから、
  echo 展開したフォルダーの中の「かんたん準備.bat」を開いてください。
  echo.
  pause
  exit /b 1
)
echo 画面を開いています。この黒い窓は、終わるまで閉じないでください。
powershell -NoProfile -ExecutionPolicy Bypass -File "tool\main.ps1"
if errorlevel 1 pause
