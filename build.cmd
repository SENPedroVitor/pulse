@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /win32icon:pulse.ico /r:System.Web.Extensions.dll /out:Pulso.exe Pulso.cs
exit /b %errorlevel%
