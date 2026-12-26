param([Parameter(Mandatory)][ValidateSet('Export','Import')][string]$Mode)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or !$env:RUNNER_TEMP){throw 'Requires disposable hosted Windows runners'}
$work=Join-Path $env:RUNNER_TEMP ("TymraTransfer-"+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory "$work\Profiles"
$null=New-Item -ItemType File "$work\portable.flag"
Copy-Item -LiteralPath "$PSScriptRoot\..\..\src\bin\Tymra.exe" -Destination "$work\Tymra.exe"
$asm=[Reflection.Assembly]::LoadFrom("$work\Tymra.exe")
if([Switcher.Storage]::Home -ne $work){throw 'Not a disposable store'}
$static=[Reflection.BindingFlags]'NonPublic,Static'
$instance=[Reflection.BindingFlags]'NonPublic,Instance'
$out=[IO.Path]::GetFullPath("$PSScriptRoot\..\..\artifacts\qualification-transfer")
$archive="$out\sample.tymra"
$password='synthetic transfer fixture only'
$token=[Threading.CancellationToken]::None
$session=[Switcher.Sessions]::new()
try {
    if($Mode -eq 'Export'){
        $null=New-Item -ItemType Directory $out
        $p=[Switcher.Profile]::Create('Cross account sample')
        $session.Profiles.Add($p)
        $session.Data.For($p).Note='Synthetic metadata'
        $session.Save()
        $null=New-Item -ItemType Directory $p.Data
        [IO.File]::WriteAllText("$($p.Data)\marker.txt",'Synthetic content')
        $options=[Switcher.BackupOptions]::new()
        $options.Full=$true
        [Switcher.BackupArchive]::Save($archive,$password,[Switcher.Profile[]]@($p),$session,$options,$token,$null)
        $plan=[Switcher.BackupSchedule]::new()
        $plan.Destination=$out
        $plan.Days=1
        $plan.GetType().GetMethod('Configure',$instance).Invoke($plan,@($password))
        if($plan.GetType().GetMethod('Password',$instance).Invoke($plan,@()) -ne $password){throw 'Local DPAPI'}
        Copy-Item -LiteralPath "$work\Profiles\backup-schedule.json" -Destination "$out\sample.json"
        Write-Output 'Disposable archive and Windows-scoped schedule prepared.'
        return
    }
    Copy-Item -LiteralPath "$out\sample.json" -Destination "$work\Profiles\backup-schedule.json"
    $plan=[Switcher.BackupSchedule].GetMethod('Load',$static).Invoke($null,@())
    $refused=$false
    try {$null=$plan.GetType().GetMethod('Password',$instance).Invoke($plan,@())}
    catch { $refused=$_.Exception.GetBaseException().Message -like '*Windows account changed*' }
    if(!$refused){throw 'Unexpected schedule reuse across Windows workers'}
    $manifest=[Switcher.BackupArchive]::Inspect($archive,$password,$token)
    if($manifest.Items.Count -ne 1 -or $manifest.Items[0].Name -ne 'Cross account sample'){throw 'Wrong archive'}
    $names=[Collections.Generic.Dictionary[string,string]]::new()
    $names.Add($manifest.Items[0].Id,'Restored copy')
    $apply=$asm.GetType('Switcher.RestoreTransaction').GetMethod('Apply',$static)
    $apply.Invoke($null,@($session,$archive,$password,$manifest,$names,$false,$false,$token))
    $copy=[Switcher.Profile]::Load()[0]
    if($copy.Name -ne 'Restored copy' -or [Switcher.Organization]::Load().For($copy).Note -ne 'Synthetic metadata'){
        throw 'Restored metadata mismatch'
    }
    if([IO.File]::ReadAllText("$($copy.Data)\marker.txt") -ne 'Synthetic content'){throw 'Payload mismatch'}
    Write-Output 'Archive restored on a separate Windows runner. Scheduled credentials stayed bound to their creator.'
}finally{$session.Dispose()}
