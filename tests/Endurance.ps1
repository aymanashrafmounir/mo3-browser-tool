param([string]$Binary="$PSScriptRoot\..\src\bin\Tymra.exe",[int]$Count=1000)
$ErrorActionPreference='Stop'
$sample=Join-Path $env:TEMP ("Tymra longevity " + [guid]::NewGuid())
$null=New-Item -ItemType Directory "$sample\Profiles"
Copy-Item -LiteralPath $Binary "$sample\Tymra.exe"
Add-Type -AssemblyName PresentationFramework
$null=[Reflection.Assembly]::LoadFrom("$sample\Tymra.exe")
$app=[Windows.Application]::new()
$app.Resources=[Windows.Application]::LoadComponent([uri]::new('/Tymra;component/Desktop/Themes/Controls.xaml',[UriKind]::Relative))
$app.ShutdownMode='OnExplicitShutdown'
function Wait-Frames([int]$ms) {
    $frame=[Windows.Threading.DispatcherFrame]::new()
    $timer=[Windows.Threading.DispatcherTimer]::new()
    $timer.Interval=[TimeSpan]::FromMilliseconds($ms)
    $timer.add_Tick({$frame.Continue=$false})
    $timer.Start()
    try { [Windows.Threading.Dispatcher]::PushFrame($frame) } finally { $timer.Stop() }
}
$session=[Switcher.Sessions]::new()
for ($i=0;$i -lt $Count;$i++) { $session.Profiles.Add([Switcher.Profile]::Create("Synthetic $i")) }
$window=[Switcher.MainWindow]::new($session)
$window.Show()
Wait-Frames 500
$process=Get-Process -Id $PID
$cpu=$process.TotalProcessorTime
$time=[Diagnostics.Stopwatch]::StartNew()
Wait-Frames 2500
$process.Refresh()
$percent=[Math]::Round(100*($process.TotalProcessorTime-$cpu).TotalMilliseconds/$time.ElapsedMilliseconds,2)
$table=$window.FindName('Table')
$scroll=foreach ($n in 1..20) {
    $time.Restart()
    $table.ScrollIntoView($table.Items[($n*47)%$Count])
    $table.UpdateLayout()
    $time.ElapsedMilliseconds
}
$oldHandles=$process.HandleCount
for ($i=0;$i -lt 20;$i++) {
    $window.FindName('CreateButton').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $window.UpdateLayout()
    $window.Back()
    $window.UpdateLayout()
    Wait-Frames 30
}
[GC]::Collect()
[GC]::WaitForPendingFinalizers()
Wait-Frames 100
$process.Refresh()
$handles=$process.HandleCount
if ($handles -gt $oldHandles+100) { throw "Handle growth $oldHandles to $handles" }
if ($window.DataContext.Rows.Count -ne $Count) { throw 'Records lost' }
Write-Output "Idle one-core percent $percent, scroll p95 $(($scroll | Sort-Object)[18]) ms, handles $oldHandles to $handles"
$window.Close()
