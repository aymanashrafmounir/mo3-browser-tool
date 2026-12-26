$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$root = Join-Path $env:TEMP ("Tymra package " + [guid]::NewGuid())
$zip = "dist\Tymra-Portable-$(& ./tools/Version.ps1)-win-x64.zip"
Expand-Archive $zip $root
$expected = @('LICENSE','Lucide-LICENSE.txt','Notices.md','portable.flag','Tymra.exe')
if (Compare-Object $expected (Get-ChildItem -LiteralPath $root -Force).Name) { throw 'Unexpected archive contents' }
foreach ($line in (Get-Content dist/SHA256SUMS.txt)) {
    $digest,$file = $line -split '  '
    if ((Get-FileHash "dist\$file").Hash -ne $digest) { throw 'Hash mismatch' }
}
if ((Get-FileHash "$root\Tymra.exe").Hash -ne (Get-FileHash src/bin/Tymra.exe).Hash) { throw 'Portable mismatch' }
powershell -NoProfile -STA -File tests/Smoke.ps1 -Binary "$root\Tymra.exe"
if ($LASTEXITCODE) { throw 'Portable smoke failed' }
Write-Output 'Archive contents, SHA256 and portable smoke passed.'
