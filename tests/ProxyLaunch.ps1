param($Binary,$Browser,$Mode,$Origin,$First,$Second)
$ErrorActionPreference='Stop'
$null=[Reflection.Assembly]::LoadFrom($Binary)
if ([Switcher.Storage]::Home -ne (Split-Path $Binary)) {throw 'Fixture only'}
$profiles=[Switcher.Profile]::Load()
function Confirm-FixtureClose([int]$ProcessId,[string]$DataPath) {
    $root=Get-CimInstance Win32_Process -Filter "ProcessId=$ProcessId"
    if(!$root -or !$root.CommandLine -or $root.Name -ne 'brave.exe' -or !$root.CommandLine.Contains('--user-data-dir="'+$DataPath+'"')){return}
    $sandbox=if($env:RUNNER_TEMP){$env:RUNNER_TEMP}else{[IO.Path]::GetTempPath()}
    $base=[IO.Path]::GetFullPath($sandbox).TrimEnd('\')+'\TymraRoute-'
    if(!$DataPath.StartsWith($base,[StringComparison]::OrdinalIgnoreCase)){throw 'Unknown fixture owner'}
    Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
    $ae=[Windows.Automation.AutomationElement]
    $tree=[Windows.Automation.TreeScope]
    $owner=[Windows.Automation.PropertyCondition]::new($ae::ProcessIdProperty,$ProcessId)
    foreach($win in $ae::RootElement.FindAll($tree::Children,$owner)){
        $prompt=[Windows.Automation.PropertyCondition]::new($ae::NameProperty,'Close all tabs?')
        if(!$win.FindFirst($tree::Descendants,$prompt)){continue}
        $find=[Windows.Automation.PropertyCondition]::new($ae::NameProperty,'Close all')
        foreach($button in $win.FindAll($tree::Descendants,$find)){
            if($button.Current.ControlType -ne [Windows.Automation.ControlType]::Button -or $button.Current.ProcessId -ne $ProcessId){continue}
            $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
            return
        }
    }
}
if ($Mode -eq 'initial') {
    if ($Browser -like '*1782511*') { [Switcher.Chromium]::VerifyBinary($Browser) }
    else {
        [Switcher.BrowserChoice]::Validate($Browser)
        if([Switcher.BrowserAdapter]::FromPath($Browser).Family -eq 'Firefox'){throw 'Proxy unavailable on Firefox'}
    }
    foreach($n in 1,2) {
        $port=@($First,$Second)[$n-1]
        $route=[Switcher.ProxyRoute]::Parse("127.0.0.1:$($port):demo:fake$n")
        $null=[Switcher.Profile]::Create("Test$n",$route)
    }
    $profiles=[Switcher.Profile]::Load()
}
try {
    foreach($p in $profiles) {
        $port=@($First,$Second)[[int]$p.Name.Substring(4)-1]
        if ($Mode -eq 'check') {
            $r=[Switcher.ProxyRoute]::Load($p.Folder)
            $message=[Switcher.ProxyCheck]::Run($r,[Threading.CancellationToken]::None).GetAwaiter().GetResult()
            if ($message -notlike 'Connected*') {throw $message}
            continue
        }
        if ($Mode -eq 'anonymous') { $p.SetProxy([Switcher.ProxyRoute]::Parse("127.0.0.1:$port")) }
        if ($Mode -eq 'socks') { $p.SetProxy([Switcher.ProxyRoute]::Parse("socks5://127.0.0.1:$port")) }
        if ($Mode -eq 'direct') { $p.SetProxy($null) }
        $options=[Switcher.Settings]::new()
        $options.StartPage="$Origin/$Mode/$($p.Name)"
        if ($Mode -eq 'tls') { $options.StartPage='https://tymra.aymanashraf.me/' }
        # Keep extension onboarding from replacing the test tab in a disposable store.
        $probe=if($Browser -match '(msedge|brave)\.exe$'){'--disable-extensions --disable-background-networking'}else{$null}
        $p.Open($options,$probe,$Browser)
        if ($Mode -eq 'initial') {
            $relay=$p.GetType().GetField('Relay',[Reflection.BindingFlags]'NonPublic,Instance').GetValue($p)
            $endpoint=[uri]$relay.Endpoint
            $foreign=[Net.Sockets.TcpClient]::new()
            try {
                $foreign.Connect($endpoint.Host,$endpoint.Port)
                $stream=$foreign.GetStream()
                $stream.ReadTimeout=4000
                $request=[Text.Encoding]::ASCII.GetBytes("GET $Origin/initial/Test1 HTTP/1.1`r`nHost: fixture`r`n`r`n")
                $answer=-1
                try {
                    $stream.Write($request,0,$request.Length)
                    $answer=$stream.ReadByte()
                } catch [IO.IOException] {
                    if ($_.Exception.InnerException.SocketErrorCode -eq 'TimedOut') {throw}
                }
                if ($answer -ne -1) {throw 'Unrelated process could use the adapter'}
            } finally { $foreign.Dispose() }
        }
    }
    if ($Mode -eq 'check') {return}
    $until=(Get-Date).AddSeconds(22)
    do {
        Start-Sleep -Milliseconds 300
        $ready=0
        foreach($p in $profiles) {
            $title=(Get-Process -Id $p.Pid).MainWindowTitle
            if ($Mode -eq 'reject') {
                if ($p.ProxyError -like '*rejected*') { $ready++ }
            } elseif ($Mode -eq 'tls') {
                if ($title -like 'Tymra*') { $ready++ }
            } elseif ($title -like "$($p.Name)*") { $ready++ }
        }
    } until ($ready -eq 2 -or (Get-Date) -gt $until)
    if ($ready -ne 2) {throw "Unexpected browser result for $Mode $($profiles.ProxyError)"}
} finally {
    $until=(Get-Date).AddSeconds(45)
    do {
        [Switcher.Profile]::Refresh($profiles)
        foreach($p in $profiles){
            if(!$p.Pid){continue}
            if($p.Closing -and ([DateTime]::UtcNow-$p.Requested).TotalSeconds -ge 12){$p.Closing=$false}
            if(!$p.Closing){$p.Close()}
            elseif($Browser -like '*brave.exe'){
                try {Confirm-FixtureClose $p.Pid $p.Data}
                catch [System.Windows.Automation.ElementNotAvailableException] {}
            }
        }
        if($profiles|Where-Object Pid){Start-Sleep -Milliseconds 450}
    } while(($profiles|Where-Object Pid) -and (Get-Date) -lt $until)
    if($profiles|Where-Object Pid){throw 'Browser still running'}
}
