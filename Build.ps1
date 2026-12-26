param([string]$OutputPath)
$ErrorActionPreference = 'Stop'
$build = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe"
& $build "$PSScriptRoot\src\Tymra.Desktop.csproj" /nologo /verbosity:minimal /target:Rebuild
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
if (!$OutputPath) { return }
Copy-Item -LiteralPath "$PSScriptRoot\src\bin\Tymra.exe" -Destination $OutputPath -Force