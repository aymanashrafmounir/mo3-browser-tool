param([switch]$Repair,[string]$Location)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or !$env:RUNNER_TEMP){throw 'Disposable hosted Windows runner required'}
$base=Join-Path $env:RUNNER_TEMP 'TymraLink-'
if(!$Repair){
    $root=$base+[guid]::NewGuid().ToString('N')
    $null=New-Item -ItemType Directory "$root\Profiles"
    $null=New-Item -ItemType File "$root\portable.flag"
    Copy-Item -LiteralPath "$PSScriptRoot\..\..\src\bin\Tymra.exe" -Destination "$root\Tymra.exe"
} else {
    $root=[IO.Path]::GetFullPath($Location)
    if(!$root.StartsWith($base) -or ($root.Substring($base.Length) -notmatch '^[a-f0-9]{32}-copy$')){
        throw 'Unknown test directory'
    }
}
$asm=[Reflection.Assembly]::LoadFrom("$root\Tymra.exe")
if([Switcher.Storage]::Home -ne $root){throw 'Expected temporary portable fixture'}
$book=[Switcher.Organization]::Load()
$desktop=[Environment]::GetFolderPath('DesktopDirectory')
if(!$Repair){
    $p=[Switcher.Profile]::Create('Original')
    $d=$book.For($p)
    $name='Tymra QA '+[guid]::NewGuid().ToString('N')
    if(Test-Path -LiteralPath "$desktop\$name.lnk"){throw 'Name collision'}
    [Switcher.ProfileShortcut]::Change($p,$d,$name,$null,$false)
    $p.Rename('Renamed')
    $book.Save()
    Copy-Item -LiteralPath $root -Destination "$root-copy" -Recurse
    powershell -NoProfile -STA -File $PSCommandPath -Repair -Location "$root-copy"
    if($LASTEXITCODE){throw 'Moved portable repair failed'}
    return
}
$p=[Switcher.Profile]::Load()[0]
$d=$book.For($p)
$name=$d.LinkName
if($name -notmatch '^Tymra QA [a-f0-9]{32}$' -or $p.Name -ne 'Renamed'){throw 'Fixture mismatch'}
$path="$desktop\$name.lnk"
$link=$asm.GetType('Switcher.AppShortcut')
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$read=$link.GetMethod('Read',$flags)
if($read.Invoke($null,@($path)) -eq "$root\Tymra.exe"){throw 'Test did not relocate'}
[Switcher.ProfileShortcut]::Change($p,$d,$name,$null,$false)
if($read.Invoke($null,@($path)) -ne "$root\Tymra.exe"){throw 'Repair did not update path'}
[Switcher.ProfileShortcut]::Change($p,$d,$name,$null,$true)
if(Test-Path -LiteralPath $path){throw 'Tracked link not removed'}
[Switcher.ProfileShortcut]::Change($p,$d,$name,$null,$false)
$owned=[IO.File]::ReadAllBytes($path)
[IO.File]::AppendAllText($path,'changed')
$modified=(Get-FileHash -LiteralPath $path).Hash
foreach($remove in $false,$true){
    $blocked=$false
    try {[Switcher.ProfileShortcut]::Change($p,$d,$name,$null,$remove)}
    catch {$blocked=$_.Exception.GetBaseException().Message -like '*modified shortcut*'}
    if(!$blocked -or (Get-FileHash -LiteralPath $path).Hash -ne $modified){throw 'Modified shortcut affected'}
}
[IO.File]::WriteAllBytes($path,$owned)
[Switcher.ProfileShortcut]::Change($p,$d,$name,$null,$true)
Write-Output 'Relocation, renamed profile, tracked removal, recreation and modified-link protection passed.'
