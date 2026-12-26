param([string]$Binary = "$PSScriptRoot\..\src\bin\Tymra.exe")
$ErrorActionPreference = 'Stop'
$sample = Join-Path $env:TEMP ("Tymra UI " + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path "$sample\Profiles"
Copy-Item $Binary "$sample\Tymra.exe"
Add-Type -AssemblyName PresentationFramework
$null = [Reflection.Assembly]::LoadFrom("$sample\Tymra.exe")
$app = [Windows.Application]::new()
$app.Resources = [Windows.Application]::LoadComponent([uri]::new('/Tymra;component/Desktop/Themes/Controls.xaml',[UriKind]::Relative))
$session = [Switcher.Sessions]::new()
$window = [Switcher.MainWindow]::new($session)
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new())
$window.Show()
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
function Invoke-Handler($target,$method,[object[]]$parameters) {
    $null = $target.GetType().GetMethod($method,$flags).Invoke($target,$parameters)
}
function Render-View($id,$view=$window) {
    $view.UpdateLayout()
    $width = [math]::Ceiling($view.ActualWidth)
    $height = [math]::Ceiling($view.ActualHeight)
    if ($width -lt 5 -or $height -lt 5) { throw "Missing view $id" }
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($width,$height,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($view)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.File]::Create("$sample\$id.png")
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}
function Invoke-Click($button) {
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
}
function Wait-Render {
    $frame = [Windows.Threading.DispatcherFrame]::new()
    $null = $window.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{$frame.Continue=$false})
    [Windows.Threading.Dispatcher]::PushFrame($frame)
}
function Capture-Choice($owner,$name,$id) {
    $control = $owner.FindName($name)
    $control.BringIntoView()
    Wait-Render
    $control.IsDropDownOpen = $true
    Wait-Render
    $popup = $control.Template.FindName('PART_Popup',$control)
    Render-View $id $popup.Child
    $control.IsDropDownOpen = $false
}
function Find-ContextMenu($visual) {
    if ($visual -is [Windows.Controls.ContextMenu] -and $visual.IsOpen) { return $visual }
    for ($child=0;$child -lt [Windows.Media.VisualTreeHelper]::GetChildrenCount($visual);$child++) {
        $found=Find-ContextMenu ([Windows.Media.VisualTreeHelper]::GetChild($visual,$child))
        if ($found) { return $found }
    }
}
function Capture-Menu($id) {
    Wait-Render
    $menu = $null
    if ($menu -isnot [Windows.Controls.ContextMenu]) {
        foreach ($source in [Windows.PresentationSource]::CurrentSources) {
            if ($source.RootVisual -is [Windows.Window]) { continue }
            $menu = Find-ContextMenu $source.RootVisual
            if ($menu) { break }
        }
    }
    if ($menu -isnot [Windows.Controls.ContextMenu]) { throw "Missing popup $id" }
    Write-Output -InputObject "$id $($menu.Items[0].Header)" | Out-Host
    Render-View $id $menu
    if ($menu -is [Windows.Controls.ContextMenu]) { $menu.IsOpen = $false }
    Wait-Render
    return $menu
}
function Test-Modal($id,$invoke,$fill,$accept) {
    $script:problem = $null
    $null = $window.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{
        $dialog = $window.OwnedWindows[0]
        try {
            $inputControl = $dialog.Content.Child.Children[2].Content
            & $fill $inputControl
            Render-View $id $dialog
            $dialog.DialogResult = $accept
        } catch {
            $script:problem = $_
            $dialog.DialogResult = $false
        }
    })
    & $invoke
    if ($script:problem) { throw $script:problem }
}
function Choose-Item($item) {
    $item.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent))
}
Render-View '21'

$session.Data.Folders.Add('Research')
$session.Data.Templates.Add('Daily',[Switcher.Settings]::new())
Invoke-Handler $window 'Reload' @()
$views = $window.FindName('Views')
$views.SelectedIndex = 3
1..5 | ForEach-Object { Invoke-Click $window.FindName('QuickButton') }
if ($session.Profiles.Count -ne 5 -or $window.DataContext.Rows.Count -ne 5) { throw 'Quick folder inheritance' }
$p = $session.Profiles[0]
$session.Data.For($p).Tags.Add('Studio')
$session.Data.For($p).Favorite = $true
Invoke-Handler $window 'Reload' @()
Render-View '28'
$views.SelectedIndex = 2
if ($window.DataContext.Rows.Count -ne 1) { throw 'Favorites' }
Render-View '27'
$views.SelectedIndex = 0
Render-View '22'
Capture-Choice $window 'Theme' '23'
$theme = $window.FindName('Theme')
$theme.SelectedItem = 'Light'
Render-View '24'
$theme.SelectedItem = 'System'
Render-View '25'
$theme.SelectedItem = 'Dark'
Invoke-Click $window.FindName('SidebarToggle')
Render-View '26'
if (![Switcher.Organization]::Load().Collapsed) { throw 'Sidebar preference' }
Invoke-Click $window.FindName('SidebarToggle')
Capture-Choice $window 'TagFilter' '29'
$search = $window.FindName('Search')
$window.DataContext.Rows[0].Selected = $true
$search.Text = 'Profile 2'
if ($window.DataContext.Rows[0].Selected) { throw 'Selection leaked' }
Render-View '30'
$search.Text = 'not present'
Render-View '31'
Invoke-Click $window.FindName('ResetFilters')
if ($window.DataContext.Rows.Count -ne 5 -or $window.DataContext.Rows[0].Selected) { throw 'Clear restored hidden selection' }
$window.Width=700
$window.Height=500
Render-View '32'
if (!$window.FindName('Overflow').IsVisible -or $window.FindName('Sidebar').IsVisible) { throw 'Narrow overflow' }
$anchor = [Windows.Controls.Button]::new()
$anchor.DataContext = $window.DataContext.Rows[0]
Invoke-Handler $window 'Details' @($anchor,$null)
Render-View '34'
Invoke-Handler $window 'HidePane' @($null,$null)
$window.Width=1550
$window.Height=900
Render-View '33'
Invoke-Handler $window 'ShowMenu' @($window.FindName('QuickButton'),[Switcher.Profile[]]@($p),$true)
$rowMenu = Capture-Menu '35'
Test-Modal '04' { Choose-Item ($rowMenu.Items | Where-Object Header -eq 'Edit notes') } {param($field) $field.Text="Line one`nSecond line"} $true
if ($session.Data.For($p).Note -notlike '*Second*') { throw 'Note persistence' }
Invoke-Handler $window 'Columns' @($window.FindName('QuickButton'),$null)
$columns = Capture-Menu '36'
Choose-Item $columns.Items[0]
if (!$session.Data.Hidden.Contains(1)) { throw 'Hide favorite failed' }
Choose-Item $columns.Items[$columns.Items.Count-1]
if ($session.Data.Hidden.Count -ne 0) { throw 'Reset failed' }
$window.DataContext.Rows[0].Selected=$true
$window.DataContext.Rows[1].Selected=$true
Render-View '37'
Invoke-Handler $window 'BulkMenu' @($window.FindName('StartBatch'),$null)
$null = Capture-Menu '38'
Invoke-Handler $window 'Clear' @($null,$null)
$views.SelectedIndex = 3
Wait-Render
Invoke-Handler $window 'OpenFolderMenu' @($views.ItemContainerGenerator.ContainerFromIndex(3))
$folderMenu = Capture-Menu '39'
$session.Data.Folders.Add('Project')
$session.Data.Folders.Add('Other')
$session.Data.For($p).Folders.Add('Other')
$items = [Switcher.Profile[]]@($p)
Test-Modal '41' { Invoke-Handler $window 'Organize' @(,$items) } {
    param($panel)
    if ($panel.Children[2].IsEnabled) { throw 'Same folder move' }
    $panel.Children[1].SelectedIndex = 1
    $panel.Children[2].IsChecked = $true
} $true
if (($session.Data.For($p).Folders -join ',') -ne 'Other,Project') { throw 'Membership loss' }
$session.Data.Templates['Daily'].Folders.Add('Research')
Test-Modal '40' { Choose-Item $folderMenu.Items[2] } {} $true
if ($session.Data.Templates['Daily'].Folders.Count -or $session.Profiles.Count -ne 5) { throw 'Folder removal' }
Invoke-Click $window.FindName('CreateButton')
$editor=$window.FindName('EditorHost').Content
$editor.FindName('ProfileName').Text='Series'
Render-View '08'
Add-Type -AssemblyName System.Windows.Forms
foreach ($display in [Windows.Forms.Screen]::AllScreens) {
    $window.Left = $display.WorkingArea.Left + 8
    $window.Top = $display.WorkingArea.Top + 8
    $window.Width = [Math]::Min(1220,$display.WorkingArea.Width - 20)
    $window.Height = [Math]::Min(760,$display.WorkingArea.Height - 20)
    Wait-Render
    if ($editor.FindName('ProfileName').Text -ne 'Series') { throw 'Draft lost across displays' }
}
$window.Left=20
$window.Top=20
$window.Width=1100
$window.Height=690
foreach ($field in 'ProfileName','Notes','Tags','Quantity','IconChoice','Status','LanguageChoice','SizeChoice') {
    if (![Windows.Automation.AutomationProperties]::GetName($editor.FindName($field))) { throw "Missing label $field" }
}
foreach ($factor in 1,1.25,1.5,2) {
    $window.Content.LayoutTransform = [Windows.Media.ScaleTransform]::new($factor,$factor)
    $window.Width=700*$factor
    $window.Height=600*$factor
    Wait-Render
    if (!$editor.FindName('Commit').IsVisible -or $editor.FindName('ProfileName').Text -ne 'Series') {
        throw "Scale failure at $factor"
    }
    Render-View "scale-$factor"
}
$window.Content.LayoutTransform=[Windows.Media.Transform]::Identity
$window.Width=1100
$window.Height=690
Wait-Render
Test-Modal '10' { Invoke-Handler $editor 'SaveTemplate' @($null,$null) } {param($field) $field.Text='Test'} $true
if (![Switcher.Organization]::Load().Templates.ContainsKey('Test')) { throw 'Missing template' }
Test-Modal '15' { Invoke-Handler $editor 'Cancel' @($null,$null) } {} $false
if ($editor.FindName('ProfileName').Text -ne 'Series') { throw 'Lost draft' }
Capture-Choice $editor 'TemplateChoice' '09'
foreach ($pair in @('42 IconChoice','43 LanguageChoice','45 SizeChoice','46 Status')) {
    $id,$control = $pair.Split(' ')
    Capture-Choice $editor $control $id
}
foreach ($status in 'New','Ready','Working','Paused') {
    $editor.FindName('Status').SelectedItem = $status
    if ($session.State($p) -ne 'Closed') { throw 'Workflow launched' }
}
$editor.FindName('Quantity').Text='6'
$editor.FindName('LanguageChoice').SelectedItem='ar-EG'
$editor.FindName('Quantity').BringIntoView()
Wait-Render
Render-View '44'
Invoke-Click $editor.FindName('Randomize')
if (@($editor.DataContext.Drafts | Where-Object Language -ne 'ar-EG').Count) { throw 'Lock lost' }
Render-View '11'
$window.Width=700
$window.Height=600
Render-View '12'
Invoke-Click $editor.FindName('PreviewButton')
$editor.FindName('Preview').SelectedIndex=2
Render-View '13'
Invoke-Click $editor.FindName('CompareButton')
$editor.FindName('DraftSwitcher').SelectedIndex=4
Render-View '14'
Invoke-Click $editor.FindName('PreviewButton')
if ($editor.FindName('Preview').SelectedIndex -ne 4) { throw 'Wrong draft' }
Invoke-Click $editor.FindName('Commit')
. "$PSScriptRoot\support\WaitCommit.ps1"
if ($session.Profiles.Count -ne 11) { throw 'Batch failed' }
$window.Close()
if (!$env:CI) { Write-Output $sample }
Write-Output 'Dashboard, picker, hidden selection, workflow, folder, compare and six-profile checks passed.'
