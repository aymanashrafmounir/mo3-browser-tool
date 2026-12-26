param([string]$Binary = "$PSScriptRoot\..\src\bin\Tymra.exe")
$ErrorActionPreference = 'Stop'
$sample = Join-Path $env:TEMP ("Tymra Chrome " + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path "$sample\Profiles"
Copy-Item -LiteralPath $Binary -Destination "$sample\Tymra.exe"
$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$references = @('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object {
    "/r:$framework\WPF\$_.dll"
}
& "$framework\csc.exe" /nologo /platform:x64 @references /r:System.Xaml.dll "/r:$sample\Tymra.exe" "/out:$sample\Lifecycle.exe" "$PSScriptRoot\support\BrowserLifecycle.cs"
if ($LASTEXITCODE) { throw 'Could not compile browser test' }
Write-Output $sample
& "$sample\Lifecycle.exe"
if ($LASTEXITCODE) { throw "Lifecycle test failed with code $LASTEXITCODE" }
