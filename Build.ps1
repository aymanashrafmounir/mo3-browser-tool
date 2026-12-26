param([string]$OutputPath = "$PSScriptRoot\Mo3 Browser Tool.exe")
$ErrorActionPreference = 'Stop'
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$generator = Join-Path $env:TEMP ("Mo3Logo-" + [guid]::NewGuid() + ".exe")
$icon = "$PSScriptRoot\assets\Mo3.ico"
try {
    & $compiler /nologo "/out:$generator" "$PSScriptRoot\tools\Logo.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Logo build failed' }
    & $generator $icon
    if ($LASTEXITCODE -ne 0) { throw 'Logo generation failed' }
} finally {
    if (Test-Path $generator) { Remove-Item -LiteralPath $generator }
}
& $compiler /nologo /optimize+ /target:winexe /reference:System.Management.dll /reference:System.Web.Extensions.dll "/win32icon:$icon" "/out:$OutputPath" "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
