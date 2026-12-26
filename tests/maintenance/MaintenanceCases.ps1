param([string]$Binary="$PSScriptRoot\..\..\src\bin\Tymra.exe")
$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ('TymraMaintenance-'+[guid]::NewGuid())
$null=New-Item -ItemType Directory "$root\Profiles"
$null=New-Item -ItemType File "$root\portable.flag"
Copy-Item -LiteralPath $Binary -Destination "$root\Tymra.exe"
Add-Type -AssemblyName PresentationFramework
$asm=[Reflection.Assembly]::LoadFrom("$root\Tymra.exe")
if([Switcher.Storage]::Home -ne $root){throw 'Expected disposable fixture'}
$app=[Windows.Application]::new()
$app.Resources=[Windows.Application]::LoadComponent([uri]::new('/Tymra;component/Desktop/Themes/Controls.xaml',[UriKind]::Relative))
$app.ShutdownMode='OnExplicitShutdown'
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new())
$session=[Switcher.Sessions]::new()
$known=[Switcher.Profile]::Create('Eligible')
$locked=[Switcher.Profile]::Create('Protected')
$session.Profiles.AddRange([Switcher.Profile[]]@($known,$locked))
$policy=$session.Data.For($locked).Guard
$policy.Mode=1
$hash=$asm.GetType('Switcher.Sodium').GetMethod('Hash',[Reflection.BindingFlags]'NonPublic,Static')
$policy.PinHash=$hash.Invoke($null,@('519268'))
$session.Save()
$window=[Switcher.MainWindow]::new($session)
$window.Show()
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$busy=$window.GetType().GetField('maintenance',$flags)
$run=$window.GetType().GetMethod('Maintenance',$flags)
$script:count=0
function Invoke-Maintenance([bool]$periodic) {
    $run.Invoke($window,@($periodic))
    $deadline=[datetime]::UtcNow.AddSeconds(45)
    while($busy.GetValue($window)){
        $frame=[Windows.Threading.DispatcherFrame]::new()
        $null=$window.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,
            [Action]{$frame.Continue=$false})
        [Windows.Threading.Dispatcher]::PushFrame($frame)
        if([datetime]::UtcNow -gt $deadline){throw 'Maintenance never returned'}
        Start-Sleep -Milliseconds 20
    }
}
function Assert-Cache([bool]$retained,[string]$name) {
    if((Test-Path -LiteralPath "$($known.Cache)\buffer") -ne $retained){throw "$name $($session.Feedback)"}
    if(!(Test-Path -LiteralPath "$($locked.Cache)\buffer")){throw "$name locked cache removed"}
    foreach($profile in $known,$locked){
        if([IO.File]::ReadAllText("$($profile.Data)\Cookies") -ne 'synthetic'){throw "$name identity changed"}
    }
    $script:count++
}
try {
    foreach($profile in $known,$locked){
        $null=New-Item -ItemType Directory $profile.Data,$profile.Cache
        [IO.File]::WriteAllText("$($profile.Data)\Cookies",'synthetic')
        [IO.File]::WriteAllBytes("$($profile.Cache)\buffer",[byte[]]::new(1MB))
    }
    Invoke-Maintenance $true
    Assert-Cache $true 'disabled by default'
    $session.Data.CleanupMode=3
    $session.Data.ThresholdMB=1
    Invoke-Maintenance $true
    Assert-Cache $true 'at the limit'
    [IO.File]::WriteAllBytes("$($known.Cache)\buffer",[byte[]]::new(2MB))
    Invoke-Maintenance $true
    Assert-Cache $false 'over the limit'
    [IO.File]::WriteAllText("$($known.Cache)\buffer",'cache')
    $session.Data.CleanupMode=2
    $session.Data.LastCleanup=[datetime]::UtcNow.AddDays(-6).Ticks
    Invoke-Maintenance $true
    Assert-Cache $true 'before the weekly deadline'
    $session.Data.LastCleanup=[datetime]::UtcNow.AddDays(-8).Ticks
    Invoke-Maintenance $true
    Assert-Cache $false 'after the weekly deadline'
    [IO.File]::WriteAllText("$($known.Cache)\buffer",'cache')
    $session.Data.CleanupMode=1
    Invoke-Maintenance $false
    Assert-Cache $true 'before close'
    $closed=$window.GetType().GetField('closedForCleanup',$flags).GetValue($window)
    $null=$closed.Add($known)
    Invoke-Maintenance $false
    Assert-Cache $false 'closed profile'
    Write-Output "$script:count maintenance cases verified with protected profile and login markers."
} finally {$window.Close();$app.Shutdown()}
