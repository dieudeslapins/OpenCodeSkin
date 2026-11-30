@echo off
setlocal EnableExtensions
set "ROOT=%~dp0"
set "EXE=%ROOT%dist\OpenCodeSkin.exe"

rem Ferme une instance deja lancee : le mode mono-instance se contenterait
rem de rouvrir sa fenetre, et une nouvelle version ne serait jamais chargee.
taskkill /IM OpenCodeSkin.exe /F >nul 2>&1
rem Laisse Windows liberer le fichier et le mutex avant de relancer.
ping -n 2 127.0.0.1 >nul
rem Supprime les anciennes copies laissees par une mise a jour a chaud.
del "%EXE%.old" >nul 2>&1
del "%ROOT%dist\OpenCodeSkin.old.exe" >nul 2>&1

if exist "%EXE%" goto run

echo.
echo L'executable dist\OpenCodeSkin.exe est absent de ce dossier.
echo.

rem Essaie de compiler automatiquement si le SDK .NET est installe.
set "DOTNET="
where dotnet >nul 2>&1 && set "DOTNET=dotnet"
if not defined DOTNET if exist "%LOCALAPPDATA%\dotnet-sdk\dotnet.exe" set "DOTNET=%LOCALAPPDATA%\dotnet-sdk\dotnet.exe"
if not defined DOTNET goto no_sdk

echo SDK .NET detecte : compilation de l'application, cela peut prendre
echo une ou deux minutes la premiere fois...
echo.
"%DOTNET%" publish "%ROOT%src\OpenCodeSkin\OpenCodeSkin.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o "%ROOT%dist"
if errorlevel 1 goto build_failed
if not exist "%EXE%" goto build_failed
echo.
echo Compilation terminee.
goto run

:no_sdk
echo Aucun SDK .NET n'a ete trouve sur ce PC. Deux solutions :
echo.
echo   1. Installer le SDK .NET 8 :
echo        https://dotnet.microsoft.com/download/dotnet/8.0
echo      puis relancer ce fichier : il compilera l'application tout seul.
echo.
echo   2. Telecharger la version deja compilee :
echo        https://github.com/dieudeslapins/OpenCodeSkin/actions
echo      Ouvrir le dernier build reussi, telecharger l'archive
echo      OpenCodeSkin-win-x64, puis copier OpenCodeSkin.exe dans :
echo        %ROOT%dist\
echo.
pause
exit /b 1

:build_failed
echo.
echo La compilation a echoue. Verifie que le SDK .NET 8 est bien installe,
echo ou telecharge la version deja compilee depuis :
echo   https://github.com/dieudeslapins/OpenCodeSkin/actions
echo.
pause
exit /b 1

:run
start "" "%EXE%"
endlocal
exit /b 0
