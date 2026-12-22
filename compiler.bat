@echo off
rem compiler.bat        : ClevoVane.exe
rem compiler.bat simu   : ClevoVaneSimu.exe, materiel simule (ne touche ni aux ventilos ni au turbo)
cd /d "%~dp0"
set CSC=C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe
set OUT=ClevoVane.exe
set DEF=
if /i "%~1"=="simu" set OUT=ClevoVaneSimu.exe
if /i "%~1"=="simu" set DEF=/define:SIMU
"%CSC%" /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 %DEF% /win32icon:fan.ico /win32manifest:app.manifest /resource:fan.ico,ClevoVane.fan.ico /out:%OUT% /r:System.Windows.Forms.dll /r:System.Drawing.dll ClevoVane.cs Materiel.cs Surveillance.cs Profils.cs Historique.cs
if errorlevel 1 (
  echo.
  echo ECHEC de la compilation ^(voir les erreurs ci-dessus^).
  echo Si l'erreur est CS0016 : ferme ClevoVane ^(icone tray - clic droit - Quitter^) puis relance ce fichier.
) else (
  echo.
  echo OK : %OUT% compile.
)
echo.
pause
