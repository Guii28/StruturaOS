# Builds StruturaOS-Setup.exe (installer + uninstaller in one exe). Run build.ps1 first so StruturaOS.exe and StruturaOS.ico exist next to it.
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF"
$exe = Join-Path $root "StruturaOS.exe"; $ico = Join-Path $root "StruturaOS.ico"
if (-not (Test-Path $exe) -or -not (Test-Path $ico)) { throw "Build the app first (build.ps1) so StruturaOS.exe and StruturaOS.ico exist." }
$out = Join-Path $root "StruturaOS-Setup.exe"
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/out:$out" "/win32icon:$ico" "/resource:$exe,StruturaOS.exe" "/resource:$ico,StruturaOS.ico" `
  "/r:$fw\PresentationFramework.dll" "/r:$fw\PresentationCore.dll" "/r:$fw\WindowsBase.dll" "/r:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\System.Xaml.dll" `
  "/r:System.dll" "/r:System.Core.dll" (Join-Path $here "Setup.cs")
if ($LASTEXITCODE -ne 0) { throw "compile failed" }
"Built $out"

