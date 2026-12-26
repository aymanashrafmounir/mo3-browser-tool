param([string]$Binary="$PSScriptRoot\..\..\src\bin\Tymra.exe")
$ErrorActionPreference="Stop"
$sandbox=if($env:RUNNER_TEMP){$env:RUNNER_TEMP}else{[IO.Path]::GetTempPath()}
$root=Join-Path $sandbox ("Tymra archive "+[guid]::NewGuid())
$null=New-Item -ItemType Directory "$root\Profiles"
$null=New-Item -ItemType File "$root\portable.flag"
Copy-Item -LiteralPath $Binary "$root\Tymra.exe"
$assembly=[Reflection.Assembly]::LoadFrom("$root\Tymra.exe")
if([Switcher.Storage]::Home -ne $root){throw 'Not a fixture'}
$script:Checks=0
function Assert-Archive($condition,[string]$message) {
    if(!$condition){throw $message}
    $script:Checks++
}
function Reject-Archive([scriptblock]$call) {
    try { & $call } catch { $script:Checks++;return }
    throw "Expected failure"
}
$token=[Threading.CancellationToken]::None
$session=[Switcher.Sessions]::new()
try {
    $p=[Switcher.Profile]::Create('Sample',[Switcher.ProxyRoute]::Parse('http://test:dummy@127.0.0.1:8080'))
    $session.Profiles.Add($p)
    $session.Data.For($p).Note='private synthetic marker'
    $session.Save()
    $null=New-Item -ItemType Directory "$($p.Data)\Default"
    $path="$($p.Data)\Default\Cookies"
    $data=New-Object byte[] 900000
    [Random]::new(555).NextBytes($data)
    [IO.File]::WriteAllBytes($path,$data)
    $file="$root\archive.tymra"
    $config=[Switcher.BackupOptions]::new()
    $config.Full=$true
    $pass='fixture passphrase only'
    [Switcher.BackupArchive]::Save($file,$pass,[Switcher.Profile[]]@($p),$session,$config,$token,$null)
    $payload=[IO.File]::ReadAllBytes($file)
    Assert-Archive ([Text.Encoding]::ASCII.GetString($payload) -notmatch 'private synthetic marker') 'Metadata leaked'
    $manifest=[Switcher.BackupArchive]::Inspect($file,$pass,$token)
    Assert-Archive ($manifest.Items[0].RequiresLogin -and !$manifest.Items[0].Auth) 'Proxy leaked'
    Assert-Archive ($manifest.Size -eq 900000) 'Unexpected backup size'
    Reject-Archive {[Switcher.BackupArchive]::Inspect($file,'wrong',$token)}
    $payload[256]=$payload[256] -bxor 1
    [IO.File]::WriteAllBytes("$file.bad",$payload)
    Reject-Archive {[Switcher.BackupArchive]::Inspect("$file.bad",$pass,$token)}
    $payload[256]=$payload[256] -bxor 1
    [Array]::Resize([ref]$payload,($payload.Length-1))
    [IO.File]::WriteAllBytes("$file.short",$payload)
    Reject-Archive {[Switcher.BackupArchive]::Inspect("$file.short",$pass,$token)}
    $names=[Collections.Generic.Dictionary[string,string]]::new()
    $names.Add($manifest.Items[0].Id,'Copy')
    $restore=$assembly.GetType("Switcher.RestoreTransaction").GetMethod('Apply',[Reflection.BindingFlags]'NonPublic,Static')
    $null=$restore.Invoke($null,@($session,$file,$pass,$manifest,$names,$false,$true,$token))
    $copy=[Switcher.Profile]::Load()|Where-Object Name -eq Copy
    Assert-Archive ($copy.Folder -ne $p.Folder) 'Identity reused'
    Assert-Archive ((Get-FileHash "$($copy.Data)\Default\Cookies").Hash -eq (Get-FileHash $path).Hash) 'Corrupted payload'
    Reject-Archive {[Switcher.ProxyRoute]::Load($copy.Folder)}
    $config.Credentials=$true
    $config.Full=$false
    [Switcher.BackupArchive]::Save("$file.settings",$pass,[Switcher.Profile[]]@($p),$session,$config,$token,$null)
    $m=[Switcher.BackupArchive]::Inspect("$file.settings",$pass,$token)
    Assert-Archive ($m.Size -eq 0 -and $m.Items[0].Auth) 'Explicit encrypted proxy selection'
    Reject-Archive {$restore.Invoke($null,@($session,"$file.settings",$pass,$m,$names,$true,$true,$token))}
    Assert-Archive (Test-Path $path) 'Failed replacement affected original'
    $cancel=[Threading.CancellationToken]::new($true)
    Reject-Archive {$restore.Invoke($null,@($session,$file,$pass,$manifest,$names,$true,$false,$cancel))}
    Assert-Archive (Test-Path $path) 'Cancellation damaged original'
    Reject-Archive {[Switcher.BackupArchive]::Save("$($p.Folder)\invalid.tymra",$pass,[Switcher.Profile[]]@($p),$session,$config,$token,$null)}
    $names[$manifest.Items[0].Id]='Sample'
    $null=$restore.Invoke($null,@($session,$file,$pass,$manifest,$names,$true,$false,$token))
    Assert-Archive ((Get-FileHash $path).Hash -eq (Get-FileHash "$($copy.Data)\Default\Cookies").Hash) 'Replacement did not verify'
    $journal="$root\Profiles\restore-journal.json"
    $stage=[guid]::NewGuid().ToString('N')
    $null=New-Item -ItemType Directory "$root\Profiles\.restore-$stage"
    $fake=@{Token=$stage;Records=@(@{Id=$manifest.Items[0].Id;Existed=$false})}
    $fake|ConvertTo-Json -Depth 4|Set-Content -LiteralPath $journal
    Reject-Archive {[Switcher.StartupCatalog]::new()}
    Assert-Archive (Test-Path $path) 'Untrusted journal modified profile'
    Remove-Item -LiteralPath $journal
    $plan=[Switcher.BackupSchedule]::new()
    $plan.Destination=$root
    $plan.Days=1
    $plan.Retain=1
    $methods=[Reflection.BindingFlags]'NonPublic,Instance'
    $plan.GetType().GetMethod('Configure',$methods).Invoke($plan,@($pass))
    Assert-Archive ($plan.GetType().GetMethod('Password',$methods).Invoke($plan,@()) -eq $pass) 'DPAPI round trip'
    Assert-Archive (!(Get-Content "$root\Profiles\backup-schedule.json" -Raw).Contains($pass)) 'Schedule leaked password'
    $remember=$plan.GetType().GetMethod('Remember',$methods)
    $last="$root\Tymra-older.tymra"
    Copy-Item $file $last
    $remember.Invoke($plan,@($last,1,0,$true))
    $remember.Invoke($plan,@("$file.settings",1,1,$true))
    Assert-Archive ((Test-Path $last) -and $plan.Missing -eq 1) 'Partial schedule dropped complete snapshot'
    $remember.Invoke($plan,@($file,1,0,$true))
    Assert-Archive (!(Test-Path $last) -and (Test-Path $file) -and !$plan.Missing) 'Retention did not rotate'

} finally {$session.Dispose()}
Write-Output "$script:Checks backup checks passed"
