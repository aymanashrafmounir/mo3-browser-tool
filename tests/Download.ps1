$ErrorActionPreference = 'Stop'
$folder = Join-Path $env:TEMP ("Tymra download " + [guid]::NewGuid())
$null = New-Item -ItemType Directory $folder
Copy-Item "$PSScriptRoot\..\src\bin\Tymra.exe" $folder
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /r:System.Net.Http.dll "/r:$folder\Tymra.exe" "/out:$folder\Download.exe" "$PSScriptRoot\support\Download.cs"
if ($LASTEXITCODE) { throw 'Fixture compilation failed' }
& "$folder\Download.exe"
if ($LASTEXITCODE) { throw 'Download fixtures failed' }
