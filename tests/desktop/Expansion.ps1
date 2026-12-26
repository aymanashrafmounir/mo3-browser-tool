param([string]$Binary="$PSScriptRoot\..\..\src\bin\Tymra.exe")
$ErrorActionPreference="Stop"
$sandbox=if($env:RUNNER_TEMP){$env:RUNNER_TEMP}else{[IO.Path]::GetTempPath()}
$root=Join-Path $sandbox ("Tymra coverage "+[guid]::NewGuid())
$null=New-Item -ItemType Directory "$root\Profiles"
$null=New-Item -ItemType File "$root\portable.flag"
Copy-Item -LiteralPath $Binary "$root\Tymra.exe"
$assembly=[Reflection.Assembly]::LoadFrom("$root\Tymra.exe")
if([Switcher.Storage]::Home -ne $root){throw 'Not a fixture'}
$script:Checks=0
function Assert-Tymra($condition,[string]$message) {
    if(!$condition){throw $message}
    $script:Checks++
}
function Reject-Tymra([scriptblock]$call) {
    try { & $call } catch { $script:Checks++;return }
    throw "Expected rejection $call"
}
$auth=[Switcher.Protection]::new()
foreach($mode in 0..4) {
    $auth.Mode=$mode
    foreach($pin in $true,$false) {
        foreach($key in $true,$false) {
            $expected=@($true,$pin,$key,($pin -or $key),($pin -and $key))[$mode]
            Assert-Tymra ($auth.Accepts($pin,$key) -eq $expected) "Protection $mode"
        }
    }
}
$gate=[Switcher.AccessGate]::new()
Assert-Tymra (!$gate.Granted($auth)) "No default access"
$hashing=$assembly.GetType('Switcher.Sodium')
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$hash=$hashing.GetMethod('Hash',$flags)
$verify=$hashing.GetMethod('Verify',$flags)
$one=$hash.Invoke($null,@('123456'))
Assert-Tymra ($one -ne $hash.Invoke($null,@('123456'))) 'Salt reuse'
Assert-Tymra ($verify.Invoke($null,@($one,'123456'))) 'Good PIN rejected'
Assert-Tymra (!$verify.Invoke($null,@($one,'654321'))) 'Bad PIN accepted'
$auth.Failure()
$retry=$auth.Retry
$auth.Failure()
Assert-Tymra ($auth.Retry -gt $retry) 'Backoff'
$s=[Switcher.Settings]::new()
$s.StartPage='https://example.test/index?q=1#two'
Assert-Tymra ($s.Page() -like '*q=1#two*') 'Legacy URL'
foreach($url in 'javascript:confirm(1)','https://a.test/" --flag','file:///C:','http://a:b@example.test'){
    Reject-Tymra {[Switcher.StartupPage]::Normalize($url)}
}
$s.StartPage='http://localhost:8080/'
$s.DefaultNote='private-marker'
$s.ProxyReference='http://127.0.0.1:3128'
$file="$root\template.json"
[Switcher.Templates]::Export($file,'Team',$s)
Assert-Tymra ((Get-Content $file -Raw) -notmatch 'private-marker|3128') 'Template privacy'
$copy=[Switcher.Templates]::Import($file)
Assert-Tymra ($copy.Options.StartPage -eq $s.StartPage) 'Template import'
Assert-Tymra ('Work-03' -eq [Switcher.Templates]::Number('Work-{number}',[string[]]@('work-01','Work-02'),0)) 'Number collision'
$profile=[Switcher.Profile]::Create('Test')
$org=[Switcher.Organization]::new()
$org.For($profile).Options=$s
$org.Save()
Assert-Tymra ([Switcher.Organization]::Load().Schema -eq 2) 'Schema'
$session=[Switcher.Sessions]::new()
try {
    $item=$session.Profiles[0]
    $session.Data.For($item).Note='restorable'
    $session.Save()
    $session.CleanOrDelete([Switcher.Profile[]]@($item),$true)
    $deleted=[Switcher.RecycleStore]::List()[0]
    Assert-Tymra (!$deleted.Due([datetime]::new($deleted.Expires-1))) 'Early expiration'
    Assert-Tymra ($deleted.Due([datetime]::new($deleted.Expires))) 'At expiration'
    Assert-Tymra (($deleted.Expires-$deleted.Deleted) -eq [timespan]::FromHours(168).Ticks) 'Retention'
    Assert-Tymra ([Switcher.Profile]::Load().Count -eq 0) 'Recycled entry still active'
    $store=[Switcher.RecycleStore]
    $purge=$store.GetMethod('Purge',$flags)
    Reject-Tymra { $purge.Invoke($null,@($deleted,$true)) }
    $store.GetMethod('Restore',$flags).Invoke($null,@($session.Data,$deleted,'Restored'))
    $item=[Switcher.Profile]::Load()[0]
    Assert-Tymra ($item.Folder -eq $profile.Folder) 'Identity changed'
    Assert-Tymra ($session.Data.For($item).Note -eq 'restorable') 'Note was lost'
    Assert-Tymra ([Switcher.RecycleStore]::List().Length -eq 0) 'Stale entry'
} finally { $session.Dispose() }
$null=New-Item -ItemType Directory "$($item.Data)\Default\Cache" -Force
Set-Content "$($item.Data)\Default\Cache\entry" 'temporary'
Set-Content "$($item.Data)\Default\Cookies" 'keep-me'
$token=[Threading.CancellationToken]::None
$scan=[Switcher.ProfileStorage]::Scan($item,'Chrome',$token)
$clean=[Switcher.ProfileStorage].GetMethod('Clean',$flags)
$freed=$clean.Invoke($null,@($scan,[string[]]@('Cache'),$token))
Assert-Tymra ($freed -gt 0) 'No cache reclaimed'
Assert-Tymra ((Get-Content "$($item.Data)\Default\Cookies") -eq 'keep-me') 'Login marker lost'
Assert-Tymra (!(Test-Path "$($item.Data)\Default\Cache\entry")) 'Cache not removed'
$keep=@('Login Data','Bookmarks','History','Preferences','Local Storage','Web Data','Extensions','Service Worker','Downloads')
foreach($name in $keep){
    $null=New-Item -ItemType Directory "$($item.Data)\Default\$name"
    Set-Content "$($item.Data)\Default\$name\marker" 'retain'
}
$scan=[Switcher.ProfileStorage]::Scan($item,'Chrome',$token)
$null=$clean.Invoke($null,@($scan,[Switcher.ProfileStorage]::Categories,$token))
foreach($name in $keep){
    Assert-Tymra ((Get-Content "$($item.Data)\Default\$name\marker") -eq 'retain') "Unexpected deletion $name"
}
$catalog="$root\Profiles\organization.json"
$legacy=Get-Content $catalog -Raw|ConvertFrom-Json
$legacy.Schema=0
$legacy|ConvertTo-Json -Depth 20|Set-Content $catalog -Encoding UTF8
$original=(Get-FileHash $catalog).Hash
$converted=[Switcher.Organization]::Load()
$converted.Save()
$converted.Save()
Assert-Tymra ((Get-FileHash "$catalog.before-v2").Hash -eq $original) 'Lost original metadata'
Assert-Tymra ([Switcher.Organization]::Load().For($item).Note -eq 'restorable') 'Upgrade lost notes'
$converted.Schema=99
$legacy.Schema=99
$legacy|ConvertTo-Json -Depth 20|Set-Content $catalog -Encoding UTF8
Reject-Tymra {[Switcher.Organization]::Load()}
$opt=[Switcher.Settings]::new()
$opt.Browser='Firefox'
$opt.Locks=[bool[]]@($false,$false,$false,$false,$false)
$changed=[Switcher.DraftService]::new($org).Generate($opt,1,$null)
Assert-Tymra ($changed.Language -eq 'System' -and $changed.Size -eq 'Default') 'Unsupported Firefox generation'
$opt.Mode=3
Reject-Tymra {$opt.Page()}
$opt.Mode=2
$opt.Pages=[Collections.Generic.List[Switcher.StartupPage]]::new()
foreach($address in 'https://example.test/a#b','http://localhost:8080/test?q=2'){
    $page=[Switcher.StartupPage]::new()
    $page.Address=$address
    $opt.Pages.Add($page)
}
Assert-Tymra ($opt.Page().IndexOf('a#b') -lt $opt.Page().IndexOf('q=2')) 'Startup order'
$opt.Pages[0].Enabled=$false
Assert-Tymra (!$opt.Page().Contains('a#b')) 'Disabled startup URL'
$opt.Pages.Add($opt.Pages[1].Copy())
Reject-Tymra {$opt.Page()}
Write-Output "$script:Checks checks passed"
