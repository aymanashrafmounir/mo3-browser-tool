param([Parameter(Mandatory)][string]$Browser,[string]$Binary)
if(!$Binary){$Binary="$PSScriptRoot\..\..\src\bin\Tymra.exe"}
$ErrorActionPreference='Stop'
$folder=Join-Path ([IO.Path]::GetTempPath()) ("Tymra Matrix "+[guid]::NewGuid())
$null=New-Item -ItemType Directory "$folder\Profiles"
$null=New-Item -ItemType File "$folder\portable.flag"
Copy-Item $Binary "$folder\Tymra.exe"
$assembly=[Reflection.Assembly]::LoadFrom("$folder\Tymra.exe")
$family=[Switcher.BrowserAdapter]::FromPath($Browser).Family
if($Browser -like '*\1782511\chrome.exe'){
    [Switcher.Chromium]::VerifyBinary($Browser)
    $family='Chromium'
} else {
    [Switcher.BrowserChoice]::Validate($Browser)
}
$token=[Threading.CancellationToken]::None
$profiles=[Switcher.Profile]::Load()
$probes=@()
$method=$assembly.GetType("Switcher.ResourceSampler").GetMethod("Sample",[Reflection.BindingFlags]'NonPublic,Static')
$prior=[Collections.Generic.Dictionary[Switcher.Profile,Switcher.Usage]]::new()
$timer=[diagnostics.stopwatch]::StartNew()
try {
    foreach($n in 1,2){
        $p=[Switcher.Profile]::Create("Sample $n")
        $profiles.Add($p)
        if($family -eq 'Firefox'){
            $null=New-Item -ItemType Directory $p.Data
            [IO.File]::WriteAllText("$($p.Data)\user.js",'user_pref("browser.shell.checkDefaultBrowser",false);user_pref("browser.aboutwelcome.enabled",false);user_pref("browser.tabs.warnOnClose",false);')
        }
        $settings=[Switcher.Settings]::new()
        $settings.Browser=$family
        $probe=[Switcher.Probe]::new('fixture')
        $probes+=$probe
        $p.Open($settings,$probe.Url,$Browser)
        if(!$probe.Result.Wait(40000) -or !$probe.Result.Result){throw 'Local check did not complete'}
        if(!(Get-ChildItem -LiteralPath $p.Data -File -Recurse -ErrorAction SilentlyContinue|Select-Object -First 1)){
            throw 'No browser data written to the test profile'
        }
    }
    Start-Sleep -Seconds 2
    [Switcher.Profile]::Refresh($profiles)
    if(!$profiles[0].Pid -or !$profiles[1].Pid -or $profiles[0].Pid -eq $profiles[1].Pid){throw 'Isolation failed'}
    $consumer=Get-Process -Id $PID
    $cpu=$consumer.TotalProcessorTime
    $times=@()
    foreach($i in 1..3){
        $timer.Restart()
        $prior=$method.Invoke($null,@($profiles.ToArray(),$prior))
        $times+=$timer.ElapsedMilliseconds
        if($prior.Count -ne 2){throw "Expected two attributed trees, got $($prior.Count)"}
        foreach($r in $prior.Values){
            if($r.Processes -lt 1 -or $r.RamMiB -le 0){throw 'Missing process or memory sample'}
            if($i -gt 1 -and $null -eq $r.CPU){throw 'Missing CPU sample'}
        }
        Start-Sleep -Seconds 2
    }
    $consumer.Refresh()
    $cpuTime=($consumer.TotalProcessorTime-$cpu).TotalMilliseconds
    $second=$profiles[1].Pid
    $deadline=(Get-Date).AddSeconds(38)
    do {
        if($profiles[0].Closing -and ([DateTime]::UtcNow-$profiles[0].Requested).TotalSeconds -gt 12){
            $profiles[0].Closing=$false
        }
        $profiles[0].Close()
        Start-Sleep -Milliseconds 300
        [Switcher.Profile]::Refresh($profiles)
        if($profiles[1].Pid -ne $second){throw 'Closing one profile affected the other'}
    } while($profiles[0].Pid -and (Get-Date) -lt $deadline)
    if($profiles[0].Pid){throw 'First fixture did not close'}
    Write-Output "$family process trees: $($prior.Values.Processes -join ','), elapsed ms: $times, sampler host CPU ms: $cpuTime"
} finally {
    foreach($probe in $probes){$probe.Dispose()}
    $limit=(Get-Date).AddSeconds(30)
    do {
        try {[Switcher.Profile]::Refresh($profiles)} catch {Start-Sleep -Milliseconds 300;continue}
        foreach($p in $profiles){
            if($p.Closing -and ([DateTime]::UtcNow-$p.Requested).TotalSeconds -gt 12){$p.Closing=$false}
            if($p.Pid){$p.Close()}
        }
        Start-Sleep -Milliseconds 300
    } while(($profiles|Where-Object Pid) -and (Get-Date) -lt $limit)
    if($profiles|Where-Object Pid){throw "Fixture browser did not shut down: $folder"}
}
Write-Output "$family isolated launch, verification, live metrics and graceful close passed."
