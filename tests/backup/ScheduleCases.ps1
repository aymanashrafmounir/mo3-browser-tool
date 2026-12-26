param([string]$Binary="$PSScriptRoot\..\..\src\bin\Tymra.exe")
$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ('TymraSchedule-'+[guid]::NewGuid())
$null=New-Item -ItemType Directory "$root\Profiles","$root\archives"
$null=New-Item -ItemType File "$root\portable.flag"
Copy-Item -LiteralPath $Binary -Destination "$root\Tymra.exe"
Add-Type -AssemblyName PresentationFramework
$asm=[Reflection.Assembly]::LoadFrom("$root\Tymra.exe")
if([Switcher.Storage]::Home -ne $root){throw 'Expected an isolated store'}
$app=[Windows.Application]::new()
$app.Resources=[Windows.Application]::LoadComponent([uri]::new('/Tymra;component/Desktop/Themes/Controls.xaml',[UriKind]::Relative))
$app.ShutdownMode='OnExplicitShutdown'
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new())
$session=[Switcher.Sessions]::new()
$static=[Reflection.BindingFlags]'NonPublic,Static'
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$kind=[Switcher.BackupSchedule]
$token=[Threading.CancellationToken]::None
$pass='synthetic-schedule-password'
$script:count=0
function Assert-Scheduled([bool]$ok,[string]$name){
    if(!$ok){throw "Failed $name. $($session.Feedback)"}
    $script:count++
}
function Read-Schedule {return $kind.GetMethod('Load',$static).Invoke($null,@())}
function Save-Schedule($plan){$kind.GetMethod('Save',$flags).Invoke($plan,@())}
function Invoke-Scheduled([bool]$complete){
    $task=$window.GetType().GetMethod('ScheduledBackup',$flags).Invoke($window,@($complete))
    . "$PSScriptRoot\..\support\WaitCommit.ps1"
    if(!$task.IsCompleted){throw 'Scheduler did not return'}
    $null=$task.GetAwaiter().GetResult()
}
function Confirm-Settings($plan) {
    $script:uiIssue=$null
    $null=$window.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{
        $dialog=$window.OwnedWindows[0]
        try {
            $body=$dialog.GetType().GetField('Body',$flags).GetValue($dialog)
            $toggles=@($body.Children|Where-Object {$_ -is [Windows.Controls.CheckBox]})
            $list=$body.Children|Where-Object {$_ -is [Windows.Controls.ListBox]}|Select-Object -First 1
            Assert-Scheduled ($list.SelectedItems.Count -eq 2 -and $list.IsEnabled) 'remembered profile selection'
            Assert-Scheduled (!$toggles[0].IsChecked -and $toggles[1].IsChecked -and $toggles[2].IsChecked) 'scope and cache'
            Assert-Scheduled (!$toggles[3].IsChecked -and !$toggles[4].IsChecked) 'excluded categories'
            Assert-Scheduled (!$toggles[6].IsChecked) 'credential opt-in off on reopen'
            $toggles[0].IsChecked=$true
            Assert-Scheduled ($list.IsEnabled -and $list.SelectedItems.Count -eq 0) 'all clears old selection and keeps list readable'
            $list.SelectedIndex=1
            Assert-Scheduled (!$toggles[0].IsChecked -and $list.SelectedItems.Count -eq 1) 'specific choice overrides all'
        }catch{$script:uiIssue=$_}finally{if($dialog){$dialog.Close()}}
    })
    $window.GetType().GetMethod('ShowBackups',$flags).Invoke($window,@())
    if($script:uiIssue){throw $script:uiIssue}
}
$one=[Switcher.Profile]::Create('Public sample')
$two=[Switcher.Profile]::Create('Protected sample')
$other=[Switcher.Profile]::Create('Excluded')
$session.Profiles.AddRange([Switcher.Profile[]]@($one,$two,$other))
$guard=$session.Data.For($two).Guard
$guard.Mode=1
$guard.PinHash=$asm.GetType('Switcher.Sodium').GetMethod('Hash',$static).Invoke($null,@('966585'))
$session.Save()
$window=[Switcher.MainWindow]::new($session)
$window.Show()
$gate=$session.Access
$field=$gate.GetType().GetField('Challenge',$flags)
$allow=[Func[Switcher.Protection,string,bool]]{param($policy,$label) return $policy -eq $guard}
$field.SetValue($gate,$allow)
try {
    $plan=Read-Schedule
    Assert-Scheduled ($plan.Days -eq 0 -and !$plan.Secret) 'opt-in disabled'
    $plan.Destination="$root\archives"
    $plan.Selection=[string[]]@((Split-Path $one.Folder -Leaf),(Split-Path $two.Folder -Leaf))
    $plan.Retain=1
    $plan.Options.Full=$true
    $plan.Options.IncludeCache=$true
    $plan.Options.Templates=$false
    $plan.Options.Preferences=$false
    foreach($days in 1,7){
        $plan.Days=$days
        $kind.GetMethod('Configure',$flags).Invoke($plan,@($pass))
        $next=[datetime]::new($plan.Last,[DateTimeKind]::Utc).AddDays($days)
        $due=$kind.GetMethod('Due',$flags)
        Assert-Scheduled (!$due.Invoke($plan,@($next.AddTicks(-1)))) "early $days"
        Assert-Scheduled ($due.Invoke($plan,@($next))) "due $days"
    }
    Confirm-Settings $plan
    $plan.Last=[datetime]::UtcNow.AddDays(-8).Ticks
    Save-Schedule $plan
    Invoke-Scheduled $false
    $plan=Read-Schedule
    $partial=@(Get-ChildItem -LiteralPath $plan.Destination -Filter '*.tymra')
    Assert-Scheduled ($plan.Missing -eq 1 -and $partial.Count -eq 1) 'partial run'
    $archive=[Switcher.BackupArchive]::Inspect($partial[0].FullName,$pass,$token)
    Assert-Scheduled ($archive.Items.Count -eq 1 -and $archive.Items[0].Name -eq $one.Name) 'locked and excluded skipped'
    Assert-Scheduled ($archive.Missing -eq 1 -and $plan.Complete.Count -eq 0) 'partial archive metadata'
    Invoke-Scheduled $false
    Assert-Scheduled ((Read-Schedule).History.Count -eq 1) 'no repeat before next interval'
    Invoke-Scheduled $true
    $plan=Read-Schedule
    Assert-Scheduled ($plan.Missing -eq 0 -and $plan.Complete.Count -eq 1) 'complete pending'
    $last=Join-Path $plan.Destination $plan.Complete[0].Split('|')[0]
    $archive=[Switcher.BackupArchive]::Inspect($last,$pass,$token)
    Assert-Scheduled ($archive.Items.Count -eq 2 -and $archive.Missing -eq 0) 'fresh complete snapshot'
    Assert-Scheduled ($gate.Granted($guard)) 'grant after completion'
    $switch=[Microsoft.Win32.SessionSwitchEventArgs]::new([Microsoft.Win32.SessionSwitchReason]::SessionLock)
    $window.GetType().GetMethod('SessionChanged',$flags).Invoke($window,@($null,$switch))
    Assert-Scheduled (!$gate.Granted($guard)) 'session event invalidates grant'
    $revoke=[Func[Switcher.Protection,string,bool]]{param($rule,$purpose) $gate.LockAll();return $true}
    $field.SetValue($gate,$revoke)
    Assert-Scheduled (!$gate.Allow($guard,'expired',$true)) 'in-flight revocation'
    $plan.Last=$plan.Attempt=0
    $plan.Options.Credentials=$true
    Save-Schedule $plan
    Invoke-Scheduled $false
    Assert-Scheduled ($session.Feedback -like '*Review and save*' -and (Read-Schedule).History.Count -eq 2) 'scope changed without consent'
    $plan.Options.Credentials=$false
    $plan.Selection=$null
    Save-Schedule $plan
    Invoke-Scheduled $false
    Assert-Scheduled ($session.Feedback -like '*Review and save*') 'selection change refused'
    $plan.Days=0
    $kind.GetMethod('Configure',$flags).Invoke($plan,@(''))
    Assert-Scheduled (!(Read-Schedule).Secret -and (Test-Path $last)) 'disable retained completed backup'
    Write-Output "$script:count schedule, authorization and WPF checks passed"
}finally{$window.Close();$app.Shutdown()}
