param([string]$Binary="$PSScriptRoot\..\..\src\bin\Tymra.exe")
$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ("Tymra Dialogs "+[guid]::NewGuid())
$null=New-Item -ItemType Directory "$root\Profiles"
$null=New-Item -ItemType File "$root\portable.flag"
Copy-Item -LiteralPath $Binary -Destination "$root\Tymra.exe"
Add-Type -AssemblyName PresentationFramework
$asm=[Reflection.Assembly]::LoadFrom("$root\Tymra.exe")
if([Switcher.Storage]::Home -ne $root){throw 'Not a fixture'}
$app=[Windows.Application]::new()
$app.Resources=[Windows.Application]::LoadComponent([uri]::new('/Tymra;component/Desktop/Themes/Controls.xaml',[UriKind]::Relative))
$app.ShutdownMode='OnExplicitShutdown'
$session=[Switcher.Sessions]::new()
$window=[Switcher.MainWindow]::new($session)
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new())
$window.Show()
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
function Invoke-Control($button) {
    if(!$button -or !$button.IsEnabled){throw 'Expected enabled button'}
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
}
function Invoke-ToolButton([string]$label) {
    $hostPanel=$dialog.GetType().GetField('Commands',$flags).GetValue($dialog)
    $btn=$hostPanel.Children|Where-Object Content -like $label|Select-Object -First 1
    if(!$btn){throw "Missing $label"}
    Invoke-Control $btn
}
function Find-Field([string]$label){
    $hostPanel=$dialog.GetType().GetField('Body',$flags).GetValue($dialog)
    $nodes=@($hostPanel.Children)
    foreach($nested in $hostPanel.Children){if($nested -is [Windows.Controls.Panel]){$nodes+=@($nested.Children)}}
    $field=$nodes|Where-Object {[Windows.Automation.AutomationProperties]::GetName($_) -like $label}|Select-Object -First 1
    if(!$field){throw "Missing field $label"}
    return $field
}
function Invoke-DialogTest($owner,$method,[object[]]$argList,[scriptblock]$action) {
    $script:failure=$null
    $script:ran=$false
    $null=$window.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{
        $dialog=$window.OwnedWindows[0]
        try{
            if(!$dialog -or !$dialog.IsVisible){throw "No dialog for $method"}
            & $action
            $script:ran=$true
        } catch {$script:failure=$_}
        finally {if($dialog -and $dialog.IsVisible){$dialog.Close()}}
    })
    $null=$owner.GetType().GetMethod($method,$flags).Invoke($owner,$argList)
    if($script:failure){throw $script:failure}
    if(!$script:ran){throw "No interaction for $method"}
    Write-Output "$method interaction passed"
}
try {
    Invoke-Control $window.FindName('CreateButton')
    $editor=$window.FindName('EditorHost').Content
    $editor.FindName('ProfileName').Text='Studio'
    $editor.FindName('FamilyChoice').SelectedItem='Firefox'
    if($editor.FindName('LanguageChoice').IsEnabled -or $editor.FindName('SizeChoice').IsEnabled){throw 'Firefox options'}
    Invoke-DialogTest $editor 'PagesClick' @($null,$null) {
        $box=Find-Field 'Address or list*'
        $box.Text='file:///C:/'
        Invoke-ToolButton 'Add'
        if((Find-Field 'Pages *').Items.Count){throw 'Invalid startup scheme accepted'}
        $box.Text="https://example.test/a"+[Environment]::NewLine+'http://localhost:8123/b'
        Invoke-ToolButton 'Add'
        Invoke-ToolButton '* Up'
        Invoke-ToolButton 'Apply'
    }
    Invoke-Control $editor.FindName('Commit')
    . "$PSScriptRoot\..\support\WaitCommit.ps1"
    $p=$session.Profiles[0]
    $saved=[Switcher.Organization]::Load().For($p)
    if($saved.Options.Browser -ne 'Firefox' -or $saved.Options.Pages[0].Address -notlike '*localhost*'){throw 'Startup reorder'}
    $null=New-Item -ItemType Directory $p.Cache
    [IO.File]::WriteAllBytes("$($p.Cache)\fixture",[byte[]]::new(200000))
    Invoke-DialogTest $window 'MonitorClick' @($null,$null) {
        (Find-Field 'Refresh interval*').SelectedItem=0
        Invoke-ToolButton 'Scan storage'
        . "$PSScriptRoot\..\support\WaitCommit.ps1"
        $row=(Find-Field 'Profiles *').Items[0]
        if(!$row.Scanned -or $row.CacheMiB -lt 0.1){throw 'Missing measured disk usage'}
        (Find-Field 'Filter profiles').Text='not present'
        if((Find-Field 'Profiles *').Items.Count){throw 'Monitor filter'}
    }
    Invoke-DialogTest $window 'CleanupClick' @($null,$null) {
        if((Find-Field 'Automatic cleanup').SelectedIndex -ne 0){throw 'Unexpected maintenance'}
        Invoke-ToolButton 'Scan'
        . "$PSScriptRoot\..\support\WaitCommit.ps1"
        if((Find-Field 'Storage in MiB*').Items[0].ReclaimMiB -lt 0.1){throw 'Cleanup estimate'}
        if(!(Test-Path "$($p.Cache)\fixture")){throw 'Preview mutated cache'}
    }
    Invoke-DialogTest $window 'Protect' @($p) {
        (Find-Field 'Unlock with').SelectedIndex=1
        (Find-Field 'New PIN*').Password='12'
        (Find-Field 'Confirm new PIN').Password='12'
        Invoke-ToolButton 'Save'
        $message=$dialog.GetType().GetField('Status',$flags).GetValue($dialog).Text
        if($message -notlike '*matching PINs*' -or $saved.Guard.Mode){throw 'Short PIN accepted'}
    }
    $session.CleanOrDelete([Switcher.Profile[]]@($p),$true)
    Invoke-DialogTest $window 'OpenBin' @($null,$null) {
        (Find-Field 'Search profiles*').Text='Studio'
        $grid=Find-Field 'Deleted profiles*'
        if($grid.Items.Count -ne 1){throw 'Bin rows'}
        $grid.SelectAll()
        Invoke-ToolButton 'Restore selected'
        . "$PSScriptRoot\..\support\WaitCommit.ps1"
    }
    if($session.Profiles.Count -ne 1 -or $session.Profiles[0].Folder -ne $p.Folder){throw 'Restore ID changed'}
    if(!(Test-Path "$($p.Cache)\fixture")){throw 'Lost cache while restoring'}
    Write-Output 'Editor, storage preview, lock validation and bin restore verified.'
} finally {$window.Close();$app.Shutdown()}
