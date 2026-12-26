param([string]$Binary = "$PSScriptRoot\..\..\src\bin\Tymra.exe")
$ErrorActionPreference = 'Stop'
$sample = New-Item -ItemType Directory "$env:TEMP\TymraGuard$([guid]::NewGuid())"
Copy-Item $Binary "$sample\Tymra.exe"
$null = New-Item -ItemType Directory "$sample\Profiles"
$null = New-Item -ItemType File "$sample\portable.flag"
$null = [Reflection.Assembly]::LoadFrom("$sample\Tymra.exe")
$app = [Switcher.App]::new()
$app.InitializeComponent()
$sessions = [Switcher.Sessions]::new()
$window = [Switcher.MainWindow]::new($sessions)
$window.Show()
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
function Get-InternalField($name) {
    $window.GetType().GetField($name,$flags).GetValue($window)
}
function Invoke-Control($button) {
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
}
$window.GetType().GetField('ready',$flags).SetValue($window,$true)
$offer = [Switcher.UpdateRelease]::new()
$offer.Version = [version]"3.0.0"
$offer.Notes = "Test"
$window.GetType().GetField("offer",$flags).SetValue($window,$offer)
function Assert-Postponed {
    Invoke-Control $window.FindName('UpdateButton')
    Invoke-Control (Get-InternalField action)
    if (!$window.IsVisible -or !(Get-InternalField ready) -or (Get-InternalField restart) -or
        (Get-InternalField status) -notlike 'Save and close*') { throw 'Unexpected restart' }
    (Get-InternalField updatePanel).Close()
    $window.GetType().GetField('status',$flags).SetValue($window,'Update ready')
}
$sessions.Pause()
Assert-Postponed
$sessions.Resume()
$profile = [Switcher.Profile]::Create('Guard')
$sessions.Profiles.Add($profile)
$profile.Pid = 123456
Assert-Postponed
$profile.Pid = 0
Invoke-Control $window.FindName('CreateButton')
$field = $window.FindName('EditorHost').Content.FindName('ProfileName')
$field.Text = 'Uncommitted'
Assert-Postponed
if ($field.Text -ne 'Uncommitted') { throw 'Draft lost' }
$window.Back()
$cancel = [ComponentModel.CancelEventHandler]{ param($sender,$eventArgs) $eventArgs.Cancel=$true }
$window.add_Closing($cancel)
Invoke-Control $window.FindName('UpdateButton')
Invoke-Control (Get-InternalField action)
if (!$window.IsVisible -or (Get-InternalField restart) -or !(Get-InternalField ready)) { throw 'Cancellation' }
$window.remove_Closing($cancel)
$window.Close()
Write-Host 'Busy, active PID, draft and cancelled shutdown guards passed'
