param([string]$Binary = "$PSScriptRoot\..\..\src\bin\Tymra.exe")
$ErrorActionPreference = 'Stop'
$sample = Join-Path $env:TEMP ("Tymra UI " + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path "$sample\Profiles"
$null=New-Item -ItemType File "$sample\portable.flag"
Copy-Item $Binary "$sample\Tymra.exe"
Add-Type -AssemblyName PresentationFramework
$null = [Reflection.Assembly]::LoadFrom("$sample\Tymra.exe")
$app = [Windows.Application]::new()
$app.Resources = [Windows.Application]::LoadComponent([uri]::new('/Tymra;component/Desktop/Themes/Controls.xaml',[UriKind]::Relative))
$session = [Switcher.Sessions]::new()
$window = [Switcher.MainWindow]::new($session)
$window.Show()
$bar = $window.FindName('Sidebar')
function Wait-Layout([int]$ms) {
    $timer = [Windows.Threading.DispatcherTimer]::new()
    $frame = [Windows.Threading.DispatcherFrame]::new()
    $timer.Interval = [TimeSpan]::FromMilliseconds($ms)
    $timer.add_Tick({$frame.Continue=$false})
    $timer.Start()
    [Windows.Threading.Dispatcher]::PushFrame($frame)
    $timer.Stop()
}
function Switch-Sidebar {
    $window.FindName('SidebarToggle').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
}
Wait-Layout 300
Switch-Sidebar
Wait-Layout 65
Write-Output "Closing width $($bar.Width), animation preference $([Windows.SystemParameters]::ClientAreaAnimation)"
Wait-Layout 260
if ($bar.Width -ne 0 -or $bar.IsVisible) {throw 'Did not close'}
Switch-Sidebar
Wait-Layout 60
Write-Output "Opening width $($bar.Width)"
Switch-Sidebar
Switch-Sidebar
Wait-Layout 350
if ($bar.Width -ne 200 -or !$bar.IsVisible) {throw 'Rapid reversal failed'}
$window.Width=700
Wait-Layout 200
if ($bar.IsVisible) {throw 'Auto collapse failed'}
$window.Width=1100
Wait-Layout 250
if (!$bar.IsVisible) {throw 'Restore failed'}
$window.Close()
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
[IO.File]::WriteAllText("$sample\Profiles\browser.txt",'')
$process = Start-Process "$sample\Tymra.exe" -PassThru -WindowStyle Normal
try {
    for ($i=0; $i -lt 60 -and !$process.MainWindowHandle.ToInt64(); $i++) {
        Start-Sleep -Milliseconds 200
        $process.Refresh()
    }
    $element = [Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
    $state = $element.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Current.WindowVisualState
    Write-Output "Startup $state"
    if ($state -ne 'Maximized') { throw 'Expected maximized window' }
} finally { if (!$process.HasExited) { $null=$process.CloseMainWindow(); $null=$process.WaitForExit(5000) } }
