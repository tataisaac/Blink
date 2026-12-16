# Builds Blink.exe, then the installer dist\Blink-Setup-<version>.exe (needs Inno Setup 6).
& "$PSScriptRoot\build.ps1"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { Write-Error "Inno Setup 6 is not installed (https://jrsoftware.org/isinfo.php)."; exit 1 }

Push-Location $PSScriptRoot
& $iscc /Q "$PSScriptRoot\Blink.iss"
$code = $LASTEXITCODE
Pop-Location
exit $code
