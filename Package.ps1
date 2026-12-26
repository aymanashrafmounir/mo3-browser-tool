param([string]$Compiler = 'makensis.exe')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$null = New-Item -ItemType Directory -Force dist
& $Compiler /V2 tools\setup.nsi
if ($LASTEXITCODE) { throw 'NSIS failed' }
$stage = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid()))
Copy-Item src\bin\Tymra.exe,LICENSE,docs\Lucide-LICENSE.txt,docs\Notices.md -Destination $stage
$null = New-Item -ItemType File -Path (Join-Path $stage 'portable.flag')
$zip = 'dist\Tymra-Portable-2.0.0-win-x64.zip'
Compress-Archive -Path "$stage\*" -DestinationPath $zip -Force
Get-FileHash $zip,'dist\Tymra-Setup-2.0.0-win-x64.exe' | ForEach-Object {
    "$($_.Hash)  $([IO.Path]::GetFileName($_.Path))"
} | Set-Content dist\SHA256SUMS.txt -Encoding ASCII
