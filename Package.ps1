param([string]$Compiler = 'makensis.exe', [string]$Binary = "$PSScriptRoot\src\bin\Tymra.exe", [switch]$Sign)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$version = & ./tools/Version.ps1
$Binary = (Resolve-Path $Binary).Path
if ([Reflection.AssemblyName]::GetAssemblyName($Binary).Version.ToString(3) -ne $version) { throw 'Rebuild first' }
$null = New-Item -ItemType Directory -Force dist
& $Compiler /V2 "/DVERSION=$version" "/DBINARY=$Binary" tools\setup.nsi
if ($LASTEXITCODE) { throw 'NSIS failed' }
$stage = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid()))
Copy-Item $Binary -Destination "$stage\Tymra.exe"
Copy-Item LICENSE,docs\Lucide-LICENSE.txt,docs\Notices.md -Destination $stage
$null = New-Item -ItemType File -Path (Join-Path $stage 'portable.flag')
$zip = "dist\Tymra-Portable-$version-win-x64.zip"
Compress-Archive -Path "$stage\*" -DestinationPath $zip -Force
Get-FileHash $zip,"dist\Tymra-Setup-$version-win-x64.exe" | ForEach-Object {
    "$($_.Hash)  $([IO.Path]::GetFileName($_.Path))"
} | Set-Content dist\SHA256SUMS.txt -Encoding ASCII
if (Test-Path dist/SHA256SUMS.txt.sig) { Remove-Item -LiteralPath dist/SHA256SUMS.txt.sig }
if ($Sign) { & ./tools/Sign.ps1 }
