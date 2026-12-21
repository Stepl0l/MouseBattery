@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /win32icon:mouse.ico /resource:mouse.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:MouseBattery.exe MouseBattery.cs
pause
