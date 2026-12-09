@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

rem Путь к Unity можно переопределить переменной окружения UNITY_PATH
set "UNITY=%UNITY_PATH%"
if not defined UNITY set "UNITY=C:\Program Files\Unity\Hub\Editor\6000.0.77f1\Editor\Unity.exe"
if not exist "%UNITY%" (
    echo [build] Unity не найден: %UNITY%
    echo [build] Задай путь: set UNITY_PATH=C:\...\Unity.exe
    exit /b 1
)

if not exist Logs mkdir Logs
echo [build] Собираю Windows-билд, это пара минут...
"%UNITY%" -batchmode -nographics -quit -projectPath "%~dp0." -executeMethod BuildScript.BuildWindows -buildOutput "%~dp0Build\Windows\KingOfTheRing.exe" -logFile "%~dp0Logs\build.log"
if errorlevel 1 (
    echo [build] ОШИБКА сборки. Лог: Logs\build.log
    echo [build] Если проект открыт в редакторе Unity - закрой редактор, batch-сборка с ним не уживается.
    findstr /c:"error CS" "%~dp0Logs\build.log"
    exit /b 1
)
echo [build] Готово: Build\Windows\KingOfTheRing.exe
exit /b 0
