@echo off
cd /d "%~dp0"
set CSC=C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 /win32icon:fan.ico /win32manifest:app.manifest /resource:fan.ico,FanControl.fan.ico /out:FanControl.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll FanControl.cs
if errorlevel 1 (
  echo.
  echo ECHEC de la compilation ^(voir les erreurs ci-dessus^).
  echo Si l'erreur est CS0016 : ferme FanControl ^(icone tray - clic droit - Quitter^) puis relance ce fichier.
) else (
  echo.
  echo OK : FanControl.exe compile.
)
echo.
pause
