# Builds Blink.exe with the compiler included in Windows. Exit Blink first.
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$extra = @()
if (Test-Path "$PSScriptRoot\momo.png") { $extra += "/resource:$PSScriptRoot\momo.png,momo.png" }
& "$net\csc.exe" /nologo /target:winexe /optimize+ $extra "/win32icon:$PSScriptRoot\Blink.ico" `
    "/out:$PSScriptRoot\Blink.exe" "/resource:$PSScriptRoot\Settings.xaml,Settings.xaml" "/resource:$PSScriptRoot\Blink.ico,Blink.ico" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Xaml.dll `
    "/r:$net\WPF\WindowsBase.dll" "/r:$net\WPF\PresentationCore.dll" "/r:$net\WPF\PresentationFramework.dll" `
    "$PSScriptRoot\Blink.cs" "$PSScriptRoot\Settings.cs" "$PSScriptRoot\Sounds.cs" "$PSScriptRoot\About.cs"
exit $LASTEXITCODE
