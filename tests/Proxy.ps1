param([string]$Binary='src/bin/Tymra.exe')
$ErrorActionPreference='Stop'
$base = if ($env:RUNNER_TEMP) { $env:RUNNER_TEMP } else { $env:TEMP }
$sample=Join-Path $base ('TymraProxy-'+[guid]::NewGuid())
$null=New-Item -ItemType Directory -Path "$sample/Profiles"
Copy-Item $Binary "$sample/Tymra.exe"
New-Item -ItemType File -Path "$sample/portable.flag" | Out-Null
Add-Type -AssemblyName PresentationFramework
$null=[Reflection.Assembly]::LoadFrom("$sample/Tymra.exe")
if ([Switcher.Storage]::Home -ne $sample) {throw 'Unexpected home'}
$lines="proxy.example:8080`r`n`r`nhttps://demo:fake%40pass@[::1]:65535`nsocks5://127.0.0.1:1"
[IO.File]::WriteAllText("$sample/fixture.txt",$lines)
$list=[Switcher.ProxyRoute]::FromFile("$sample/fixture.txt")
if ($list.Count -ne 3 -or $list[0].Protocol -ne 'http' -or $list[2].Authenticated) {throw 'Parse'}
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$basic=$list[1].GetType().GetProperty('Basic',$flags).GetValue($list[1])
if ([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($basic)) -cne 'demo:fake@pass') {throw 'Encoding'}
foreach($bad in 'host:0','host:65536','--flag:80','host:1/path','host:1 --flag','http://a:%0D@host:5','http://a:%ff@host:5','socks5://demo:fake@host:1'){
    $caught=$false
    try { [Switcher.ProxyRoute]::Import("host:1`n$bad") | Out-Null }
    catch { $caught=$_.Exception.Message.Contains('Line 2:') -and !$_.Exception.Message.Contains($bad) }
    if (!$caught) {throw 'Missing redacted line diagnostic'}
}
$app=[Windows.Application]::new()
$app.Resources=[Windows.Application]::LoadComponent([uri]::new('/Tymra;component/Desktop/Themes/Controls.xaml',[UriKind]::Relative))
$s=[Switcher.Sessions]::new()
$w=[Switcher.MainWindow]::new($s)
$w.Show()
[Threading.SynchronizationContext]::SetSynchronizationContext(
    [Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
function Wait-ProxyRender {
    $frame=[Windows.Threading.DispatcherFrame]::new()
    $null=$w.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{$frame.Continue=$false})
    [Windows.Threading.Dispatcher]::PushFrame($frame)
}
function Test-ProxyModal($method,$profile,$accept) {
    $script:problem=$null
    $null=$w.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{
        $dialog=$w.OwnedWindows[0]
        try {
            $picker=$dialog.Content.Child.Children[2].Content
            $paste=$picker.GetType().GetField('paste',$flags).GetValue($picker)
            $data=[Windows.DataObject]::new([Windows.DataFormats]::UnicodeText,'proxy.example:8080:demo:fake-pass')
            $paste.RaiseEvent([Windows.DataObjectPastingEventArgs]::new($data,$false,[Windows.DataFormats]::UnicodeText))
            if ($paste.Password.Length) {throw 'Raw paste retained'}
            $footer=$dialog.Content.Child.Children[1]
            $ok=$footer.Children[1]
            if (!$ok.IsEnabled -or !$ok.IsDefault -or !$footer.Children[0].IsCancel) {throw 'Keyboard actions'}
            if ($picker.Selection()[0].ToString() -match 'fake|demo') {throw 'Redaction'}
            $dialog.DialogResult=$accept
        } catch { $script:problem=$_; $dialog.DialogResult=$false }
    })
    $params=[object[]]::new(1)
    $params[0]=$profile
    $w.GetType().GetMethod($method,$flags).Invoke($w,$params)
    if ($script:problem) {throw $script:problem}
    $end=(Get-Date).AddSeconds(8)
    while ($s.Busy -and (Get-Date) -lt $end) {Wait-ProxyRender}
    if ($s.Busy) {throw 'Save timeout'}
}
try {
    Wait-ProxyRender
    Test-ProxyModal ShowProxy $null $true
    $manualPicker=[Switcher.ProxyPicker]::new()
    $manual=$manualPicker.Children | Where-Object {$_ -is [Windows.Controls.Expander]}
    if (!$manual -or $manual.IsExpanded) {throw 'Manual fields should start collapsed'}
    $manual.IsExpanded=$true
    $fields=$manual.Content.Children
    $fields[1].SelectedItem='HTTPS'
    $fields[3].Text='proxy.example:443'
    $fields[5].Password='demo'
    $fields[7].Password='fake@pass'
    $fields[8].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    if (!$manualPicker.Selection()[0].Authenticated -or $manualPicker.Selection()[0].Protocol -ne 'https') {throw 'Manual'}
    $p=$s.Profiles[0]
    if ($p.Name -ne 'Profile 1' -or ![Switcher.ProxyRoute]::Load($p.Folder).Authenticated) {throw 'Quick'}
    $p.SetProxy($list[1])
    $w.FindName('Theme').SelectedItem='Light'
    Test-ProxyModal ShowProxy $p $false
    if ([Switcher.ProxyRoute]::Load($p.Folder).Protocol -ne 'https') {throw 'Cancel'}
    Test-ProxyModal ShowProxy $p $true
    if ([Switcher.ProxyRoute]::Load($p.Folder).Protocol -ne 'http') {throw 'Apply'}
    $w.Width=700
    Wait-ProxyRender
    if (!$w.FindName('Overflow').IsVisible) {throw 'Compact layout'}
    $draft=[Switcher.ProfileEditorViewModel]::new($s,$null)
    $draft.Name='Profile 1'
    $draft.Drafts.Add([Switcher.Settings]::new())
    foreach ($routes in @(@($list[0],$list[1]),@($list[0]))) {
        $draft.Routes=$routes
        $blocked=$false
        try {$draft.Commit('','New','')} catch {$blocked=$true}
        if (!$blocked -or $s.Profiles.Count -ne 1) {throw 'Duplicate or mismatched batch'}
    }
    $draft.Name='Ordered'
    $draft.Drafts.Add([Switcher.Settings]::new())
    $draft.Routes=@($list[0],$list[1])
    $draft.Commit('','New','')
    if ([Switcher.ProxyRoute]::Load($s.Profiles[1].Folder).Port -ne 8080 -or
        [Switcher.ProxyRoute]::Load($s.Profiles[2].Folder).Port -ne 65535) {throw 'Input order'}
    $listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
    $listener.Start()
    try {
        $r=[Switcher.ProxyRoute]::Parse("https://demo:fake-pass@127.0.0.1:$($listener.LocalEndpoint.Port)")
        $operation=[Switcher.ProxyCheck]::Run($r,[Threading.CancellationToken]::None)
        $peer=$listener.AcceptTcpClient()
        $peer.ReceiveTimeout=5000
        $bytes=New-Object byte[] 4096
        $got=$peer.GetStream().Read($bytes,0,$bytes.Length)
        if ($got -lt 1 -or $bytes[0] -ne 22) {throw 'Expected TLS ClientHello'}
        $peer.Close()
        $until=(Get-Date).AddSeconds(15)
        while (!$operation.IsCompleted -and (Get-Date) -lt $until) {Wait-ProxyRender}
        if (!$operation.IsCompleted -or $operation.Result -like 'Connected*' -or $listener.Pending()) {throw 'TLS fallback'}
    } finally { $listener.Stop() }
    $s.Save()
    foreach($file in Get-ChildItem "$sample/Profiles/organization*" ){
        if ([IO.File]::ReadAllText($file.FullName) -match 'fake-pass|proxy.example|demo:') {throw 'Metadata leak'}
    }
    [IO.File]::WriteAllText("$($p.Folder)/proxy.dat",'invalid')
    $blocked=$false
    try {[Switcher.ProxyRoute]::Load($p.Folder)} catch {$blocked=$true}
    if (!$blocked) {throw 'Unreadable proxy must block launch'}
    $p.SetProxy($null)
    if ([Switcher.ProxyRoute]::Load($p.Folder)) {throw 'Removal'}
    'PASS parse, masking, quick, cancel, apply, light, compact, duplicate, mismatch and DPAPI'
} finally { $w.Close() }
Write-Output "Fixture closed"
