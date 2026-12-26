param([string]$Binary = "$PSScriptRoot\..\src\bin\Tymra.exe")
$ErrorActionPreference = 'Stop'
$sample = Join-Path $env:TEMP ("Tymra recovery " + [guid]::NewGuid())
$root = "$sample\Profiles"
$null = New-Item -ItemType Directory $root
Copy-Item $Binary "$sample\Tymra.exe"
$null = [Reflection.Assembly]::LoadFrom("$sample\Tymra.exe")
$null = [Switcher.Profile]::Load()
$p = [Switcher.Profile]::Create('Test')
$data = [Switcher.Organization]::Load()
$data.For($p).Note = 'Safe'
$data.Save()
$backups = "$sample\Backups"
$first = [Switcher.LegacyBackup]::Prepare($root,$backups)
$again = [Switcher.LegacyBackup]::Prepare("$sample\.\Profiles",$backups)
if ($first -ne $again) { throw 'Backup not idempotent' }
$file = "$root\organization.json"
$old = (Get-FileHash $file).Hash
[IO.File]::WriteAllText($file,'{invalid')
$blocked = $false
try { [Switcher.LegacyBackup]::Prepare($root,$backups) } catch { $blocked = $true }
if (!$blocked -or [IO.File]::ReadAllText($file) -ne '{invalid') { throw 'Corrupt catalog changed' }
Copy-Item "$first\organization.json" $file
if ((Get-FileHash $file).Hash -ne $old -or [Switcher.Organization]::Load().For($p).Note -ne 'Safe') { throw 'Rollback failed' }
$browserRoot = "$sample\Browsers"
$null = New-Item -ItemType Directory -Path $browserRoot
$id = 'stage-' + [guid]::NewGuid().ToString('N')
$null = New-Item -ItemType Directory -Path "$browserRoot\$id\prior"
[IO.File]::WriteAllText("$browserRoot\staging.v1",$id)
[IO.File]::WriteAllText("$browserRoot\$id\.owner",$id)
Set-Content "$browserRoot\$id\prior\keep" 'retain'
$lease = [Switcher.StagingLease]::new($browserRoot)
try {
    if (!(Test-Path "$browserRoot\1782511\keep")) { throw 'Rollback failed' }
    $blocked = $false
    try { $other = [Switcher.StagingLease]::new($browserRoot) } catch { $blocked = $true }
    if (!$blocked) { throw 'Parallel installation accepted' }
} finally { $lease.Dispose() }
if ((Test-Path "$browserRoot\staging.v1") -or (Test-Path "$browserRoot\$id")) { throw 'Interrupted staging remains' }
[Switcher.SetupJournal]::Save('Canceled','test')
$step = [Switcher.SetupStep]::Discovery
if ([Switcher.SetupJournal]::Resume([ref]$step) -ne 'test' -or $step -ne 'Canceled') { throw 'Recovery choice missing' }
Write-Output 'Legacy rerun, corruption, rollback, interrupted staging, exclusion and canceled choice passed.'
