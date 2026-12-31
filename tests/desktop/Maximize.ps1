param([string]$Binary="$PSScriptRoot\..\..\src\bin\Tymra.exe")
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Windows.Forms
$root=Join-Path $env:TEMP ("Tymra bounds "+[guid]::NewGuid())
$null=New-Item -ItemType Directory "$root\Profiles"
[IO.File]::WriteAllText("$root\portable.flag",'')
[IO.File]::WriteAllText("$root\Profiles\browser.txt",'')
Copy-Item -LiteralPath $Binary -Destination "$root\Tymra.exe"

function Find-TymraControl($id) {
    $filter=[Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::AutomationIdProperty,$id)
    $window.FindFirst([Windows.Automation.TreeScope]::Descendants,$filter)
}
function Test-TymraBounds($label) {
    $end=[datetime]::UtcNow.AddSeconds(8)
    do {
        Start-Sleep -Milliseconds 150
        $area=[Windows.Forms.Screen]::FromHandle($process.MainWindowHandle).WorkingArea
        $bounds=$window.Current.BoundingRectangle
        $button=Find-TymraControl 'Commit'
        if (!$button) {continue}
        $rect=$button.Current.BoundingRectangle
        $fits=$bounds.X -eq $area.X -and $bounds.Y -eq $area.Y -and
            $bounds.Width -eq $area.Width -and $bounds.Height -eq $area.Height -and
            $rect.Top -ge $area.Top -and $rect.Left -ge $area.Left -and
            $rect.Bottom -le $area.Bottom -and $rect.Right -le $area.Right -and
            $rect.Width -gt 0 -and !$button.Current.IsOffscreen
        if ($fits -and $pattern.Current.WindowVisualState -eq 'Maximized') {
            Write-Output "$label work area $area, window $bounds, Create $rect"
            return
        }
    } while ([datetime]::UtcNow -lt $end)
    throw "$label work area $area, window $bounds, Create $rect"
}
$process=Start-Process "$root\Tymra.exe" -WindowStyle Normal -PassThru
try {
    for ($i=0; $i -lt 100; $i++) {
        Start-Sleep -Milliseconds 200
        $process.Refresh()
        if ($process.HasExited) {throw 'Startup failed'}
        if (!$process.MainWindowHandle.ToInt64()) {continue}
        $window=[Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
        $create=Find-TymraControl 'CreateButton'
        if ($create) {break}
    }
    if (!$create) {throw 'Dashboard unavailable'}
    $pattern=$window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern)
    $create.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Test-TymraBounds 'Startup'
    $pattern.SetWindowVisualState([Windows.Automation.WindowVisualState]::Normal)
    Start-Sleep -Milliseconds 400
    if ($pattern.Current.WindowVisualState -ne 'Normal') {throw 'Restore failed'}
    $pattern.SetWindowVisualState([Windows.Automation.WindowVisualState]::Maximized)
    Test-TymraBounds 'Maximize again'
} finally {
    if (!$process.HasExited) {
        $null=$process.CloseMainWindow()
        if (!$process.WaitForExit(5000)) {throw 'Fixture failed to exit'}
    }
}
