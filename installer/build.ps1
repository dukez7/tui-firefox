# Builds dist/TUI-Firefox-Setup.exe with the C# compiler that ships with Windows; the CSS and user.js are embedded.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
New-Item -ItemType Directory -Force "$root\dist" | Out-Null
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize /codepage:65001 /win32icon:"$PSScriptRoot\icon.ico" `
    /out:"$root\dist\TUI-Firefox-Setup.exe" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    /resource:"$root\chrome\userChrome.css,userChrome.css" `
    /resource:"$root\chrome\userContent.css,userContent.css" `
    /resource:"$root\user.js,user.js" `
    "$PSScriptRoot\Setup.cs"
if ($LASTEXITCODE) { throw "csc failed with exit code $LASTEXITCODE" }
Write-Host "Built $root\dist\TUI-Firefox-Setup.exe"
