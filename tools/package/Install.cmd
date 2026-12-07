@echo off
chcp 65001 >nul
rem Установка CardLife Revival: перетащите папку игры на этот файл или запустите и введите путь.
set "GAME=%~1"
if "%GAME%"=="" set /p "GAME=Папка игры CardLife (где Cardlife.exe): "
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1" -GamePath "%GAME%"
pause
