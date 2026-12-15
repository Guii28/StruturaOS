# Builds StruturaOS.exe with the C# compiler that ships with Windows (no SDK needed).
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = @("$fw\WPF\PresentationFramework.dll","$fw\WPF\PresentationCore.dll","$fw\WPF\WindowsBase.dll","$fw\System.Xaml.dll","$fw\System.dll","$fw\System.Core.dll","$fw\System.Management.dll") | ForEach-Object { "/r:`"$_`"" }
$ico = if (Test-Path "$PSScriptRoot\StruturaOS.ico") { "/win32icon:`"$PSScriptRoot\StruturaOS.ico`"" } else { "" }
& "$fw\csc.exe" /nologo $ico /target:winexe /platform:x64 /optimize+ /out:"$PSScriptRoot\StruturaOS.exe" @refs "$PSScriptRoot\StruturaOS.cs"
if ($LASTEXITCODE -eq 0) { "Built StruturaOS.exe" }
