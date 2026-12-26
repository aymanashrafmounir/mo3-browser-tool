param([string]$Binary="$PSScriptRoot\..\..\src\bin\Tymra.exe")
$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ("Tymra Access "+[guid]::NewGuid())
$null=New-Item -ItemType Directory "$root\Profiles"
$null=New-Item -ItemType File "$root\portable.flag"
$exe="$root\Tymra.exe"
Copy-Item -LiteralPath $Binary -Destination $exe
$asm=[Reflection.Assembly]::LoadFrom($exe)
if([Switcher.Storage]::Home -ne $root){throw 'Not a fixture'}
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$hash=$asm.GetType('Switcher.Sodium').GetMethod('Hash',$flags)
$link=$asm.GetType('Switcher.AppShortcut')
$shortcut="$root\QA.lnk"
$platform=$asm.GetType('Switcher.WindowsPasskey').GetMethod('HasPlatformKey',$flags)
Write-Output "Platform authenticator detected: $($platform.Invoke($null,@()))"
$browser=[Switcher.BrowserChoice]::Discover()|Where-Object {$_ -like '*\Google\Chrome\Application\chrome.exe'}|Select-Object -First 1
if(!$browser){throw 'Requires installed Chrome'}
[Switcher.BrowserChoice]::Set($browser,$true)
$p=[Switcher.Profile]::Create('Sample')
$id=Split-Path $p.Folder -Leaf
$cmd='--profile-id "'+$id+'"'
$link.GetMethod('SaveProfile',$flags).Invoke($null,@($shortcut,$exe,$cmd,$exe))
if(!$link.GetMethod('Matches',$flags).Invoke($null,@($shortcut,$cmd))){throw 'Shell arguments changed'}
if($link.GetMethod('Read',$flags).Invoke($null,@($shortcut)) -ne $exe){throw 'Shell target changed'}
$p.Rename('Renamed')
$org=[Switcher.Organization]::new()
$details=$org.For($p)
$details.Guard.Mode=1
$details.Guard.PinHash=$hash.Invoke($null,@('875204'))
$details.Options.Mode=1
$org.Save()
$ae=[Windows.Automation.AutomationElement]
$tree=[Windows.Automation.TreeScope]
$condition=[Windows.Automation.Condition]::TrueCondition
function Wait-ForElement([scriptblock]$find,[string]$failure) {
    $timeout=[diagnostics.stopwatch]::StartNew()
    do {
        $result=& $find
        if($result){return $result}
        Start-Sleep -Milliseconds 200
    } while($timeout.Elapsed.TotalSeconds -lt 40)
    throw $failure
}
function Test-PersistedFailures([int]$Expected) {
    # Observe committed metadata without preventing the app's atomic replacement.
    $share=[IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete
    try {
        $stream=[IO.File]::Open("$root\Profiles\organization.json",[IO.FileMode]::Open,[IO.FileAccess]::Read,$share)
        try {
            $reader=[IO.StreamReader]::new($stream)
            try {$catalog=$reader.ReadToEnd()|ConvertFrom-Json} finally {$reader.Dispose()}
        } finally {$stream.Dispose()}
        $guard=$catalog.Entries.$id.Guard
        return $null -ne $guard -and $guard.Mode -eq 1 -and $guard.Failures -eq $Expected
    } catch [IO.IOException] {
        if(($_.Exception.GetBaseException().HResult -band 0xffff) -notin 32,33){throw}
        return $false
    }
}
function Find-Unlock {
    foreach($window in $ae::RootElement.FindAll($tree::Children,$owner)){
        if($window.Current.Name -like 'Unlock *Renamed'){return $window}
        $filter=[Windows.Automation.PropertyCondition]::new($ae::ControlTypeProperty,[Windows.Automation.ControlType]::Window)
        foreach($modal in $window.FindAll($tree::Descendants,$filter)){
            if($modal.Current.Name -like 'Unlock *Renamed'){return $modal}
        }
    }
}
function Enter-TestPin([string]$value) {
    $dialog=Find-Unlock
    if(!$dialog){throw 'Expected unlock dialog'}
    $entry=$dialog.FindFirst($tree::Descendants,[Windows.Automation.PropertyCondition]::new($ae::IsPasswordProperty,$true))
    $button=$dialog.FindFirst($tree::Descendants,[Windows.Automation.PropertyCondition]::new($ae::NameProperty,'Unlock with PIN'))
    if(!$entry -or !$button){throw 'Missing accessible PIN controls'}
    $entry.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($value)
    $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
$main=Start-Process -FilePath $exe -ArgumentList $cmd -PassThru
$owner=[Windows.Automation.PropertyCondition]::new($ae::ProcessIdProperty,[int]$main.Id)
try {
    $dialog=Wait-ForElement {Find-Unlock} 'No initial PIN challenge'
    if(Test-Path $p.Data){throw 'Browser opened before verification'}
    $dialog.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close()
    $null=Wait-ForElement {!(Find-Unlock)} 'Cannot cancel challenge'
    if(Test-Path $p.Data){throw 'Cancel opened browser'}
    Start-Process -FilePath $shortcut
    $null=Wait-ForElement {Find-Unlock} 'Shortcut did not reach running instance'
    Enter-TestPin '987654'
    $null=Wait-ForElement {Test-PersistedFailures 1} 'Failure count not saved'
    if(Test-Path $p.Data){throw 'Incorrect PIN granted access'}
    Start-Sleep -Seconds 2
    Enter-TestPin '875204'
    $owned=Wait-ForElement {[Switcher.ProcessScan]::Scan()[$p.Data]} 'Browser did not start'
    $null=Wait-ForElement {
        $running=Get-Process -Id $owned -ErrorAction Ignore
        $running -and $running.MainWindowHandle -ne [IntPtr]::Zero
    } 'Started process has no window'
    $null=Wait-ForElement {Test-PersistedFailures 0} 'Failure count not reset'
    Start-Process -FilePath $shortcut
    $feedback=[Windows.Automation.PropertyCondition]::new($ae::AutomationIdProperty,'Feedback')
    $null=Wait-ForElement {
        $main.Refresh()
        if(!$main.MainWindowHandle){return $false}
        $rootWindow=$ae::FromHandle($main.MainWindowHandle)
        $status=$rootWindow.FindFirst($tree::Descendants,$feedback)
        $status -and $status.Current.Name -like 'Browser already open*Renamed'
    } 'Instance did not acknowledge duplicate request'
    if((Find-Unlock) -or [Switcher.ProcessScan]::Scan()[$p.Data] -ne $owned){throw 'Duplicate session'}
    Write-Output 'Shortcut target and arguments, rename, cancel, handoff, PIN failure and success, one browser session passed.'
} finally {
    $until=(Get-Date).AddSeconds(30)
    do {
        $dialog=Find-Unlock
        if($dialog){$dialog.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close()}
        $owned=[Switcher.ProcessScan]::Scan()[$p.Data]
        if($owned){
            $browserProcess=Get-Process -Id $owned -ErrorAction Ignore
            if($browserProcess){$null=$browserProcess.CloseMainWindow()}
        }
        Start-Sleep -Milliseconds 400
    } while($owned -and (Get-Date) -lt $until)
    if([Switcher.ProcessScan]::Scan()[$p.Data]){throw 'Fixture browser still running'}
    $main.Refresh()
    if(!$main.HasExited){
        $null=$main.CloseMainWindow()
        if(!$main.WaitForExit(12000)){throw "Fixture still running: $root"}
    }
}
