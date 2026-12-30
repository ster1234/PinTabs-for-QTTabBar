@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "QT=%SystemRoot%\Microsoft.NET\assembly\GAC_MSIL\QTPluginLib\v4.0_1.0.0.0__78a0cde69b47ca25\QTPluginLib.dll"
if not exist "%CSC%" (echo Missing .NET Framework 4.x compiler. & goto fail)
if not exist "%QT%" (echo Missing QTPluginLib. Check the Quizo QTTabBar installation. & goto fail)
if not exist "bin" mkdir "bin"
if not exist "bin" goto fail
"%CSC%" /nologo /target:library /optimize+ /platform:anycpu /codepage:65001 /reference:Accessibility.dll /reference:"%QT%" /out:"bin\PinTabs19.dll" "src\PinTabs19.cs"
if errorlevel 1 goto fail
echo Built bin\PinTabs19.dll
popd
exit /b 0
:fail
popd
exit /b 1
