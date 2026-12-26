param($Binary,$Browser,$Mode,$Origin,$First,$Second)
$ErrorActionPreference='Stop'
$null=[Reflection.Assembly]::LoadFrom($Binary)
if ([Switcher.Storage]::Home -ne (Split-Path $Binary)) {throw 'Fixture only'}
$profiles=[Switcher.Profile]::Load()
if ($Mode -eq 'initial') {
    if ($Browser -like '*1782511*') { [Switcher.Chromium]::VerifyBinary($Browser) }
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
        $p.Open($options,$null,$Browser)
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
    foreach($p in $profiles){ $p.Close() }
    foreach($p in $profiles){
        if (!$p.Pid) {continue}
        $proc=Get-Process -Id $p.Pid -ErrorAction SilentlyContinue
        if ($proc -and !$proc.WaitForExit(10000)) { throw 'Browser still running' }
    }
}
