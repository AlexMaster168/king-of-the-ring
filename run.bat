@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

rem run.bat          - запустить игру (если билда нет, сначала соберёт)
rem run.bat rebuild  - пересобрать и запустить
rem run.bat editor   - открыть проект в редакторе Unity

if /i "%~1"=="editor" (
    set "UNITY=%UNITY_PATH%"
    if not defined UNITY_PATH set "UNITY=C:\Program Files\Unity\Hub\Editor\6000.0.77f1\Editor\Unity.exe"
    goto :editor
)

if /i "%~1"=="rebuild" (
    call "%~dp0build.bat" || exit /b 1
) else if not exist "Build\Windows\KingOfTheRing.exe" (
    echo [run] Билда ещё нет, собираю...
    call "%~dp0build.bat" || exit /b 1
)

echo [run] Запускаю игру...
start "" "%~dp0Build\Windows\KingOfTheRing.exe"
exit /b 0

:editor
if not exist "%UNITY%" (
    echo [run] Unity не найден: %UNITY%
    exit /b 1
)
echo [run] Открываю проект в редакторе Unity...
start "" "%UNITY%" -projectPath "%~dp0."
exit /b 0
