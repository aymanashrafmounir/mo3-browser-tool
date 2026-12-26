param([string]$Binary="$PSScriptRoot\..\..\src\bin\Tymra.exe",[int]$Count=10)
$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ("Tymra Storage "+[guid]::NewGuid())
$null=New-Item -ItemType Directory "$root\Profiles"
$null=New-Item -ItemType File "$root\portable.flag"
Copy-Item -LiteralPath $Binary -Destination "$root\Tymra.exe"
$asm=[Reflection.Assembly]::LoadFrom("$root\Tymra.exe")
if([Switcher.Storage]::Home -ne $root){throw 'Not a fixture'}
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$token=[Threading.CancellationToken]::None
$session=[Switcher.Sessions]::new()
$watch=[Diagnostics.Stopwatch]::new()
function Start-Stage([string]$name,[scriptblock]$body) {
    $watch.Restart()
    & $body
    Write-Output "$name $($watch.ElapsedMilliseconds) ms"
}
$bytes=New-Object byte[] 1048576
[Random]::new(614).NextBytes($bytes)
try {
    $vm=[Switcher.ProfileEditorViewModel]::new($session,$null)
    $vm.Name='Test-{number}'
    $settings=[Switcher.Templates]::Preset('Testing')
    $settings.Browser='Chrome'
    $settings.StartPage='http://localhost:9876/'
    Start-Stage 'Generate + commit' {
        $vm.Generate($settings,$Count,$false)
        $vm.Commit('Test','New','Fixture')
    }
    $profiles=$session.Profiles.ToArray()
    if($profiles.Length -ne $Count){throw 'Batch count'}
    foreach($p in $profiles){
        $null=New-Item -ItemType Directory "$($p.Data)\Default"
        $null=New-Item -ItemType Directory $p.Cache
        [IO.File]::WriteAllBytes("$($p.Data)\Default\History",$bytes)
        [IO.File]::WriteAllBytes("$($p.Cache)\buffer",$bytes)
    }
    $scans=[Collections.Generic.List[Switcher.StorageUsage]]::new()
    Start-Stage 'Read-only scan' {
        foreach($p in $profiles){
            $scans.Add([Switcher.ProfileStorage]::Scan($p,'Chrome',$token))
        }
    }
    $options=[Switcher.BackupOptions]::new()
    $options.Full=$true
    $pass='storage fixture pass'
    $path="$root\sample.tymra"
    Start-Stage 'Backup + readback' {
        [Switcher.BackupArchive]::Save($path,$pass,$profiles,$session,$options,$token,$null)
    }
    Start-Stage 'Inspect' {
        $script:manifest=[Switcher.BackupArchive]::Inspect($path,$pass,$token)
    }
    if($manifest.Size -ne $Count*1MB){throw 'Unexpected cache inclusion'}
    $names=[Collections.Generic.Dictionary[string,string]]::new()
    foreach($i in $manifest.Items){$names.Add($i.Id,$i.Name+' copy')}
    $tx=$asm.GetType('Switcher.RestoreTransaction')
    Start-Stage 'Restore as copies' {
        $tx.GetMethod('Apply',$flags).Invoke($null,@($session,$path,$pass,$manifest,$names,$false,$true,$token))
    }
    $restored=[Switcher.Profile]::Load()
    if($restored.Count -ne $Count*2){throw 'Restore count'}
    $original=(Get-FileHash "$($profiles[0].Data)\Default\History").Hash
    foreach($p in $restored){
        if((Get-FileHash "$($p.Data)\Default\History").Hash -ne $original){throw 'Payload mismatch'}
        if($p.Name.EndsWith(' copy') -and (Test-Path $p.Cache)){throw 'Cache recovered unexpectedly'}
    }
    Start-Stage 'Clean' {
        $clean=[Switcher.ProfileStorage].GetMethod('Clean',$flags)
        foreach($scan in $scans){
            $n=$clean.Invoke($null,@($scan,[string[]]@('Cache'),$token))
            if($n -ne 1MB){throw 'Wrong byte count'}
        }
    }
    Start-Stage 'Recycle' {
        $session.CleanOrDelete($profiles,$true)
    }
    $items=[Switcher.RecycleStore]::List()
    if($items.Count -ne $Count){throw 'Bin count'}
    Start-Stage 'Recover from bin' {
        foreach($row in $items){
            [Switcher.RecycleStore].GetMethod('Restore',$flags).Invoke($null,@($session.Data,$row,$row.Name))
        }
    }
    if([Switcher.Profile]::Load().Count -ne $Count*2){throw 'Recycle restore count'}
    Write-Output "$Count originals and $Count copies verified."
} finally {$session.Dispose()}
