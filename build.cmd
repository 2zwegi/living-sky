@echo off
rem No SDK needed: uses the C# compiler that ships with Windows.
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -nologo -nowarn:0675,0414,0169 -unsafe -optimize+ -target:winexe -platform:x64 -win32manifest:app.manifest -out:LivingSky.exe LivingSky.cs
