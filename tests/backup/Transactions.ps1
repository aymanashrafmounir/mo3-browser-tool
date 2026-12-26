param([string]$Binary="$PSScriptRoot\..\..\src\bin\Tymra.exe")
$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ("Tymra Transactions "+[guid]::NewGuid())
$store="$root\Profiles"
$null=New-Item -ItemType Directory $store
$null=New-Item -ItemType File "$root\portable.flag"
Copy-Item -LiteralPath $Binary -Destination "$root\Tymra.exe"
$asm=[Reflection.Assembly]::LoadFrom("$root\Tymra.exe")
if([Switcher.Profile]::Root -ne $store){throw 'Not a fixture'}
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$tx=$asm.GetType('Switcher.RestoreTransaction')
$write=$tx.GetMethod('Write',$flags)
$recover=$tx.GetMethod('Recover',$flags)
$p=[Switcher.Profile]::Create('Original')
$id=Split-Path -Leaf $p.Folder
$catalog=[Switcher.Organization]::new()
$catalog.For($p).Note='Original note'
$catalog.Save()
[IO.File]::WriteAllText("$($p.Folder)\retained",'original bytes')
foreach($cut in 'journal','old-moved','promoted','saved','complete'){
    $journal=[Activator]::CreateInstance($asm.GetType('Switcher.RestoreJournal'),$true)
    $record=[Activator]::CreateInstance($asm.GetType('Switcher.RestoreRecord'),$true)
    $record.Id=$id
    $record.Existed=$true
    $journal.Records.Add($record)
    $journal.Token=[guid]::NewGuid().ToString('N')
    $stage="$store\.restore-$($journal.Token)"
    $null=New-Item -ItemType Directory "$stage\$id"
    Copy-Item -LiteralPath "$store\organization.json" -Destination "$stage\previous.json"
    $sha=[Security.Cryptography.SHA256]::Create()
    try {$journal.Previous=$sha.ComputeHash([IO.File]::ReadAllBytes("$stage\previous.json"))} finally {$sha.Dispose()}
    [IO.File]::WriteAllText("$stage\$id\name.txt",'Replacement')
    $write.Invoke($null,@($journal))
    if($cut -ne 'journal'){[IO.Directory]::Move($p.Folder,"$stage\old-$id")}
    if($cut -in 'promoted','saved','complete'){[IO.Directory]::Move("$stage\$id",$p.Folder)}
    if($cut -in 'saved','complete'){
        $catalog.For($p).Note='Changed'
        $catalog.Save()
    }
    if($cut -eq 'complete'){
        $journal.Complete=$true
        $write.Invoke($null,@($journal))
    }
    $recover.Invoke($null,@())
    $recover.Invoke($null,@())
    $catalog=[Switcher.Organization]::Load()
    $live=[Switcher.Profile]::Load()
    if($live.Count -ne 1 -or $live[0].Folder -ne $p.Folder -or (Test-Path $stage)){throw "$cut recovery"}
    if($cut -eq 'complete'){
        if($live[0].Name -ne 'Replacement' -or $catalog.For($p).Note -ne 'Changed'){throw 'Commit lost'}
    } else {
        if($live[0].Name -ne 'Original' -or $catalog.For($p).Note -ne 'Original note'){throw "$cut metadata"}
        if([IO.File]::ReadAllText("$($p.Folder)\retained") -ne 'original bytes'){throw "$cut data"}
    }
    Write-Output "Recovered twice after $cut"
}
$bin=[Switcher.RecycleStore]
$token=[Threading.CancellationToken]::None
$p=$live[0]
$bin.GetMethod('Move',$flags).Invoke($null,@($p,$catalog.For($p),$token))
$startup=[Switcher.StartupCatalog]::new()
if($startup.Profiles.Count -ne 0 -or $startup.Data.Entries.ContainsKey($id)){throw 'Stale active ID'}
$item=$bin::List()[0]
$item.State='Restoring'
$bin.GetMethod('Write',$flags).Invoke($null,@($item))
[IO.Directory]::Move("$store\RecycleBin\$id",$p.Folder)
$startup=[Switcher.StartupCatalog]::new()
if($startup.Profiles.Count -ne 1 -or $startup.Data.For($p).Note -ne 'Changed' -or $bin::Reserved($id)){
    throw 'Interrupted bin restore'
}
$bin.GetMethod('Move',$flags).Invoke($null,@($p,$startup.Data.For($p),$token))
$startup=[Switcher.StartupCatalog]::new()
$item=$bin::List()[0]
$item.Metadata.Guard.Mode=1
$item.Metadata.Guard.PinHash=$asm.GetType('Switcher.Sodium').GetMethod('Hash',$flags).Invoke($null,@('123456'))
$item.Deleted=[DateTime]::UtcNow.AddHours(-169).Ticks
$item.Expires=$item.Deleted+[TimeSpan]::FromHours(168).Ticks
$bin.GetMethod('Write',$flags).Invoke($null,@($item))
$bin.GetMethod('Expire',$flags).Invoke($null,@())
if($bin::Reserved($id) -or (Test-Path $p.Folder)){throw 'Protected item did not expire'}
Write-Output 'Interrupted move and restore, protected expiry passed.'
