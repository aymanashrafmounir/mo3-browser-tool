param($Work,$Root,$Portable,$Version)
$ErrorActionPreference = 'Stop'
Set-Location $Work
Copy-Item "$Portable\Tymra.exe" "$Work\Fixture.exe"
$assembly = [Reflection.Assembly]::LoadFrom("$Work\Fixture.exe")
function Assert-Rejected([scriptblock]$Action) {
    try { & $Action } catch { return }
    throw 'Unexpected acceptance'
}
$base = 'https://github.com/aymanashrafmounir/tymra/releases'
$assets = Get-ChildItem dist -File | Where-Object { $_.Name -like "*$Version*" -or $_.Name -like 'SHA*' }
$json = @{
    tag_name="v$Version"; draft=$false; prerelease=$false; html_url="$base/tag/v$Version"; body='Improved profile management.'
    assets=@($assets | ForEach-Object {
        @{name=$_.Name;size=$_.Length;state='uploaded';browser_download_url="$base/download/v$Version/$($_.Name)"}
    })
} | ConvertTo-Json -Depth 4
if ([Switcher.UpdateRelease]::Parse($json.Replace($Version,[Switcher.UpdateRelease]::Current.ToString()),$true)) { throw 'Same version' }
if ([Switcher.UpdateRelease]::Parse($json.Replace($Version,'1.99.99'),$false)) { throw 'Downgrade' }
Assert-Rejected { [Switcher.UpdateRelease]::Parse($json.Replace('github.com','invalid.example'),$false) }
Assert-Rejected { [Switcher.UpdateRelease]::Parse($json.Replace('false','true'),$true) }
Assert-Rejected { [Switcher.UpdateRelease]::Parse($json.Replace($Version,'3.0.0-alpha'),$true) }
Assert-Rejected { [Switcher.UpdateFeed]::Space($Work,[long]::MaxValue) }
$apply = $assembly.GetType('Switcher.Replacement').GetMethod('Apply',[Reflection.BindingFlags]'NonPublic,Static')
$prior = (Get-FileHash "$Portable\Tymra.exe").Hash
$stage = "$Work\Rollback"
Expand-Archive "dist\Tymra-Portable-$Version-win-x64.zip" $stage
Set-Content "$stage\Notices.md" 'should roll back'
Assert-Rejected { $apply.Invoke($null,@($Portable,$stage,[version]'8.8.8',$true)) }
if ((Get-FileHash "$Portable\Tymra.exe").Hash -ne $prior -or
    (Get-Content "$Portable\Notices.md" -First 1) -eq 'should roll back') { throw 'Rollback failed' }
Write-Host 'Version, metadata, disk space and rollback OK'
[UpdateTransport]::Json = $json
[UpdateTransport]::Folder = "$Work\dist"
$network = [Switcher.UpdateFeed]::new($Portable)
$none = [Threading.CancellationToken]::None
foreach ($mode in 'offline','server','rate') {
    [UpdateTransport]::Mode = $mode
    Assert-Rejected { $network.Check($true,$none).GetAwaiter().GetResult() }
}
[UpdateTransport]::Mode = 'slow'
$cts = [Threading.CancellationTokenSource]::new()
$task = $network.Download($json,$null,$cts.Token)
Assert-Rejected { $network.Download($json,$null,$none).GetAwaiter().GetResult() }
$cts.Cancel()
Assert-Rejected { $task.GetAwaiter().GetResult() }
[UpdateTransport]::Mode = 'cut'
Assert-Rejected { $network.Download($json,$null,$none).GetAwaiter().GetResult() }
[UpdateTransport]::Mode = 'ok'
$null = $network.Check($true,$none).GetAwaiter().GetResult()
$count = [UpdateTransport]::Calls
$null = $network.Check($false,$none).GetAwaiter().GetResult()
if ($count -ne [UpdateTransport]::Calls) { throw 'Cache miss' }
$network.Download($json,$null,$none).GetAwaiter().GetResult()
if (!$network.Pending()) { throw 'Retry failed' }
Write-Host 'Offline, server, rate, cancellation, lock, truncation, cache and retry OK'
foreach ($dir in $Portable,$Root) {
    $feed = [Switcher.UpdateFeed]::new($dir)
    $cache = $feed.Folder
    $null = New-Item -ItemType Directory -Force $cache
    $offer = [Switcher.UpdateRelease]::Parse($json,$feed.Portable)
    Copy-Item dist\SHA* $cache
    $package = Join-Path $cache $offer.Name
    Copy-Item ("dist\"+$offer.Name) $cache
    Set-Content "$cache\pending.json" $json -Encoding UTF8
    [IO.File]::WriteAllBytes("$cache\SHA256SUMS.txt.sig",[byte[]](1,2))
    Assert-Rejected { $feed.Pending() }
    Copy-Item dist\SHA* $cache -Force
    Add-Content $package 'corrupt'
    Assert-Rejected { $feed.Pending() }
    Copy-Item ("dist\"+$offer.Name) $cache -Force
    if (!$feed.Pending()) { throw 'Pending update missing' }
    $parent = Start-Process "$dir\Tymra.exe" -WindowStyle Normal -PassThru
    Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
    $byId = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty,$parent.Id)
    foreach ($label in 'Update ready','Restart & Update') {
        $byName = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$label)
        $button = $null
        $deadline = [datetime]::UtcNow.AddSeconds(45)
        do {
            Start-Sleep -Milliseconds 300
            $windows = [Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children,$byId)
            foreach ($window in $windows) {
                $matchesByName = $window.FindAll([Windows.Automation.TreeScope]::Descendants,$byName)
                foreach ($item in $matchesByName) {
                    if ($item.Current.ControlType -eq [Windows.Automation.ControlType]::Button) { $button = $item }
                }
            }
            if ([datetime]::UtcNow -gt $deadline) { throw "Missing $label" }
        } until ($button)
        $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    }
    if (!$parent.WaitForExit(15000)) { throw 'Exit handoff' }
    $deadline = [datetime]::UtcNow.AddSeconds(45)
    while (Test-Path "$cache\pending.json") {
        if ([datetime]::UtcNow -gt $deadline) { throw "Worker failed $dir" }
        Start-Sleep -Milliseconds 300
    }
    Start-Sleep -Seconds 5
    $running = @(Get-Process -Name Tymra | Where-Object { $_.Path -eq "$dir\Tymra.exe" })
    if ($running.Count -ne 1 -or !$running[0].CloseMainWindow() -or !$running[0].WaitForExit(10000)) { throw 'Restart count' }
    if ((Get-FileHash "$dir\Tymra.exe").Hash -ne (Get-FileHash "$Work\src\bin\Tymra.exe").Hash) { throw 'Installed bytes' }
    Write-Host "Verified restart $dir $Version"
}
