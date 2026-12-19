@echo off
cd /d "%~dp0"
set "CC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CC%" /nologo /codepage:65001 /optimize+ /target:winexe /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:..\VeloxHIL.exe Core.cs App.cs World.cs || exit /b 1
"%CC%" /nologo /codepage:65001 /optimize+ /r:System.Drawing.dll /out:..\Series.exe Core.cs Batch.cs World.cs || exit /b 1
"%CC%" /nologo /codepage:65001 /optimize+ /r:System.Drawing.dll /out:..\Evolution.exe Core.cs Evolution.cs World.cs
