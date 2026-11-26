@echo off
setlocal
rem Ferme une instance deja lancee : le mode mono-instance se contenterait
rem de rouvrir sa fenetre, et une nouvelle version ne serait jamais chargee.
taskkill /IM OpenCodeSkin.exe /F >nul 2>&1
rem Laisse Windows liberer le fichier et le mutex avant de relancer.
ping -n 2 127.0.0.1 >nul
rem Supprime les anciennes copies laissees par une mise a jour a chaud.
del "%~dp0dist\OpenCodeSkin.exe.old" >nul 2>&1
del "%~dp0dist\OpenCodeSkin.old.exe" >nul 2>&1
start "" "%~dp0dist\OpenCodeSkin.exe"
