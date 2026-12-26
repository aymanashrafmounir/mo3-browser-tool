param([string]$Binary="$PSScriptRoot\..\src\bin\Tymra.exe")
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
Write-Output "$script:Checks checks passed"
