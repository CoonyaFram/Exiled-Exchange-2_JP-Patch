@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "F=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%F%\csc.exe" set "F=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
pushd "%~dp0"
if errorlevel 1 exit /b 1
"%F%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /win32icon:EE2-JP.ico /out:"..\EE2-JP.exe" /resource:Window.xaml,Window.xaml /resource:..\lib\release.json,release.json /r:"%F%\WPF\WindowsBase.dll" /r:"%F%\WPF\PresentationCore.dll" /r:"%F%\WPF\PresentationFramework.dll" /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll Engine.cs Installations.cs Portable.cs Status.cs Window.cs
set "result=%errorlevel%"
popd
exit /b %result%
