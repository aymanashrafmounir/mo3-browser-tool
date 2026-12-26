param([string]$Binary = "$PSScriptRoot\..\src\bin\Tymra.exe")
$ErrorActionPreference = 'Stop'
$sample = Join-Path $env:TEMP ("Tymra dialogs " + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path "$sample\Profiles"
Copy-Item $Binary "$sample\Tymra.exe"
$null = [Reflection.Assembly]::LoadFrom("$sample\Tymra.exe")
Add-Type -AssemblyName PresentationFramework
$app = [Windows.Application]::new()
[Threading.SynchronizationContext]::SetSynchronizationContext(
    [Windows.Threading.DispatcherSynchronizationContext]::new($app.Dispatcher))
$app.Resources = [Windows.Application]::LoadComponent([uri]::new('/Tymra;component/Desktop/Themes/Controls.xaml',[UriKind]::Relative))
$session = [Switcher.Sessions]::new()
$p = [Switcher.Profile]::Create('Design 04')
$session.Profiles.Add($p)
$session.Data.Folders.Add("Work")
$session.Data.For($p).Tags.Add('Studio')
$session.Data.For($p).Note = 'Daily review'
$window = [Switcher.MainWindow]::new($session)
$window.Show()
$window.UpdateLayout()
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
function Capture-Window($view,$id) {
    $view.UpdateLayout()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new(
        [int]$view.ActualWidth,[int]$view.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($view)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.File]::Create("$sample\$id.png")
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}
function Test-Dialog($method,$argument,$id,$value,$accept) {
    $script:failure = $null
    $null = $window.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{
        $dialog = $window.OwnedWindows[0]
        try {
            $panel = $dialog.Content.Child
            $field = $panel.Children[2].Content
            $button = $panel.Children[1].Children[1]
            if ($id -eq 'remove') { $field.Children[3].SelectedIndex = 1 }
            if ($field -is [Windows.Controls.StackPanel]) {
                $field = $field.Children | Where-Object { $_ -is [Windows.Controls.TextBox] } | Select-Object -First 1
            }
            if ($null -ne $value) { $field.Text = $value }
            if ($id -eq '07' -and $button.IsEnabled) { throw 'Duplicate enabled' }
            if ($id -eq '03' -and $button.IsDefault) { throw 'Delete default' }
            if ($accept -and !$button.IsEnabled) { throw 'Valid input rejected' }
            Capture-Window $dialog $id
            $dialog.DialogResult = $accept
        } catch {
            $script:failure = $_
            $dialog.Close()
        }
    })
    $params = [object[]]::new(1)
    $params[0] = $argument
    $null = $window.GetType().GetMethod($method,$flags).Invoke($window,$params)
    if ($script:failure) { throw $script:failure }
}
$items = [Switcher.Profile[]]@($p)
Test-Dialog 'Tags' $items '01' 'A, a, B' $true
if ($session.Data.For($p).Tags.Count -ne 3) { throw 'Tag union' }
Test-Dialog 'Tags' $items 'remove' 'A' $true
if ($session.Data.For($p).Tags.Count -ne 2 -or !$session.Data.For($p).Tags.Contains('Studio')) { throw 'Tag removal' }
Test-Dialog 'Organize' $items '02' $null $true
Test-Dialog 'Organize' $items '02' $null $true
if ($session.Data.For($p).Folders.Count -ne 1) { throw 'Folder duplicated' }
Test-Dialog 'Delete' $items '03' $null $false
if (!(Test-Path $p.Folder)) { throw 'Cancel deleted profile' }
Test-Dialog 'ChangeFolder' $null '05' ' Personal ' $true
Test-Dialog 'ChangeFolder' 'Work' '06' 'Team' $true
Test-Dialog 'ChangeFolder' $null '07' 'TEAM' $false
if ([Switcher.Organization]::Load().For($p).Folders[0] -ne 'Team') { throw 'Rename lost' }
foreach ($id in '16','17') {
    $window.GetType().GetMethod('OpenEditor',$flags).Invoke($window,[object[]]@($p,($id -eq '17')))
    $editor = $window.FindName('EditorHost').Content
    Capture-Window $window $id
    $window.Back()
    if ($id -eq '17') {
        $editor.DataContext.Commit('','New','')
        if ($session.Profiles[1].Folder -eq $p.Folder -or (Test-Path $session.Profiles[1].Data)) { throw 'Copy isolation' }
    }
}
$window.Close()
if (!$env:CI) { Write-Output $sample }
Write-Output 'Tag union, additive folders, delete cancel, folder validation, rename and copy isolation passed.'
