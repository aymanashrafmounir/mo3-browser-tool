param([string]$Binary = "$PSScriptRoot\..\Tymra.exe")
$ErrorActionPreference = 'Stop'
$sample = Join-Path ([IO.Path]::GetTempPath()) ("Tymra Chrome " + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path $sample
$exe = Join-Path $sample 'Tymra.exe'
Copy-Item -LiteralPath $Binary -Destination $exe
$null = [Reflection.Assembly]::LoadFrom($exe)
$null = New-Item -ItemType Directory -Path (Join-Path $sample 'Profiles')
$session = [Switcher.Sessions]::new()
[Switcher.BrowserChoice]::Set(([Switcher.BrowserChoice]::Discover() | Select-Object -First 1),$true)
$first = [Switcher.Profile]::Create('Chrome test')
$second = [Switcher.Profile]::Create('Cancel test')
$session.Profiles.Add($first)
$session.Profiles.Add($second)
$session.Data.For($first).Options.Language = 'en-US'
$session.Save()
function Wait-Tymra([scriptblock]$condition) {
    $limit = [DateTime]::UtcNow.AddSeconds(15)
    while (!( & $condition )) {
        if ([DateTime]::UtcNow -gt $limit) { throw "Timed out. $($session.Feedback)" }
        $frame = [Windows.Threading.DispatcherFrame]::new()
        $timer = [Windows.Threading.DispatcherTimer]::new()
        $timer.Interval = [TimeSpan]::FromMilliseconds(100)
        $timer.add_Tick({$frame.Continue = $false})
        $timer.Start()
        [Windows.Threading.Dispatcher]::PushFrame($frame)
        $timer.Stop()
    }
}
try {
    $session.Start($session.Profiles)
    if ($first.Pid -eq 0) { throw "Launch failed. $($session.Feedback)" }
    if ($session.State($second) -ne 'Queued') { throw 'Queue failed' }
    $session.Stop([Switcher.Profile[]]@($second))
    if ($session.State($second) -ne 'Closed') { throw 'Cancellation failed' }
    Wait-Tymra { $null -ne $session.Data.For($first).Last }
    Write-Output 'Chrome launched, queued launch cancelled, local check received.'
    $session.CleanOrDelete([Switcher.Profile[]]@($first),$true)
    if (!$session.Profiles.Contains($first)) { throw 'Running profile removed' }
    $session.Start([Switcher.Profile[]]@($second))
    Wait-Tymra { $null -ne $session.Data.For($second).Last }
    if ($first.Pid -eq $second.Pid -or $first.Data -eq $second.Data) { throw 'Isolation failed' }
    $session.Stop([Switcher.Profile[]]@($second))
    Wait-Tymra { $second.Pid -eq 0 }
    if (!$first.Pid) { throw 'Unexpected shutdown' }
    Write-Output 'Two independent browser processes verified.'
    $session.Stop([Switcher.Profile[]]@($first))
    Wait-Tymra { $first.Pid -eq 0 }
    if (Test-Path -LiteralPath $first.Cache) { throw 'Cache remains' }
    Write-Output 'Running profile protected, Chrome closed, cache cleared.'
} finally {
    $session.Stop($session.Profiles)
    $session.Dispose()
}