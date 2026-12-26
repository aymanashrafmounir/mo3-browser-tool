param([string]$Binary = "$PSScriptRoot\..\src\bin\Tymra.exe")
$ErrorActionPreference = 'Stop'
$sample = Join-Path $env:TEMP ("Tymra-managed-" + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path $sample
$exe = Join-Path $sample 'Tymra.exe'
Copy-Item -LiteralPath $Binary -Destination $exe
$null = New-Item -ItemType File -Path (Join-Path $sample 'portable.flag')
$null = [Reflection.Assembly]::LoadFrom($exe)
if ([Switcher.Storage]::Home -ne $sample) { throw 'Unexpected test directory' }
Write-Output $sample
$null = [Switcher.Profile]::Load()
$progress = [Progress[string]]::new()
$token = [Threading.CancellationToken]::None
$installation = [Switcher.Chromium]::Install($progress,$token)
while (!$installation.IsCompleted) { Start-Sleep -Milliseconds 500 }
$installation.GetAwaiter().GetResult()
$null = [Switcher.Profile]::Load()
[Switcher.BrowserChoice]::Set([Switcher.Chromium]::Executable,$true)
[Switcher.BrowserChoice]::Restore()
if ([Switcher.BrowserChoice]::Family -ne 'Chromium') { throw 'Wrong family' }
Write-Output 'Chromium downloaded, verified, launched, closed and restored.'

$sentinel = Join-Path $sample 'Profiles\keep.txt'
Set-Content -LiteralPath $sentinel 'retain'
$extra = Join-Path (Split-Path ([Switcher.Chromium]::Executable)) 'unexpected.txt'
Set-Content -LiteralPath $extra 'tampered'
$blocked = $false
try { [Switcher.BrowserChoice]::Require() } catch { $blocked = $true }
if (!$blocked) { throw 'Modified directory accepted' }
Remove-Item -LiteralPath $extra
[Switcher.Chromium]::Uninstall()
if ((Test-Path ([Switcher.Chromium]::Executable)) -or !(Test-Path $sentinel)) { throw 'Unsafe removal' }
Write-Output 'Untrusted addition blocked and managed removal preserved sentinel.'
