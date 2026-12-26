param([string]$Binary="$PSScriptRoot\..\..\src\bin\Tymra.exe",[string]$Output)
$ErrorActionPreference='Stop'
$sample=Join-Path $env:TEMP ("TymraViews"+[guid]::NewGuid())
$null=New-Item -ItemType Directory "$sample\Profiles"
$null=New-Item -ItemType File "$sample\portable.flag"
if(!$Output){$Output=$sample}
$null=New-Item -ItemType Directory -Force -Path $Output
Copy-Item $Binary "$sample\Tymra.exe"
Add-Type -AssemblyName PresentationFramework
$null=[Reflection.Assembly]::LoadFrom("$sample\Tymra.exe")
$app=[Windows.Application]::new()
$app.ShutdownMode='OnExplicitShutdown'
$app.Resources=[Windows.Application]::LoadComponent([uri]::new('/Tymra;component/Desktop/Themes/Controls.xaml',[UriKind]::Relative))
$session=[Switcher.Sessions]::new()
foreach($name in 'Studio','Operations','Research','Design') {
    $profile=[Switcher.Profile]::Create($name)
    $session.Profiles.Add($profile)
    $entry=$session.Data.For($profile)
    $entry.Options.Browser='Chrome'
    $entry.Note='Synthetic preview'
    $entry.Tags.Add("Work")
}
$session.Data.Templates.Add('Work',[Switcher.Templates]::Preset('Work'))
$session.Save()
$session.CleanOrDelete([Switcher.Profile[]]@($profile),$true)
$window=[Switcher.MainWindow]::new($session)
$window.Show()
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
function Save-TymraView($id,$view) {
    $view.UpdateLayout()
    $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$view.ActualWidth,[int]$view.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($view)
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream=[IO.File]::Create("$Output\$id.png")
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}
function Open-TymraDialog($object,$method,[object[]]$parameters) {
    $script:problem=$null
    $script:captured=$false
    $script:viewid="$theme-$method"
    $null=$window.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{
        $dialog=$window.OwnedWindows[0]
        try {
            if(!$dialog.IsVisible -or $dialog.Title -eq 'Tymra'){throw "Missing $method"}
            Save-TymraView $script:viewid $dialog
            $script:captured=$true
        } catch {$script:problem=$_} finally {if($dialog){$dialog.Close()}}
    })
    $null=$object.GetType().GetMethod($method,$flags).Invoke($object,$parameters)
    if($script:problem){throw $script:problem}
    if(!$script:captured -or !(Test-Path "$Output\$theme-$method.png")){throw "Capture missed $method"}
    Write-Output "$theme $method OK"
}
foreach($theme in 'Dark','Light'){
    $window.FindName('Theme').SelectedItem=$theme
    $window.UpdateLayout()
    Save-TymraView "$theme-dashboard" $window
    foreach($method in 'ManageTemplates','MonitorClick','CleanupClick','Backups','OpenBin') {
        Open-TymraDialog $window $method @($null,$null)
    }
    Open-TymraDialog $window 'Protect' @(($session.Profiles[0]))
    Open-TymraDialog $window 'Shortcuts' @(,[Switcher.Profile[]]@($session.Profiles[0]))
    $window.FindName('CreateButton').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Save-TymraView "$theme-editor" $window
    Open-TymraDialog $window.FindName('EditorHost').Content 'PagesClick' @($null,$null)
    $window.Back()
}
$window.Close()
Write-Output $Output
