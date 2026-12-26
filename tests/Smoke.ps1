param([string]$Binary = "$PSScriptRoot\..\src\bin\Tymra.exe")
$ErrorActionPreference = 'Stop'
$sample = Join-Path ([IO.Path]::GetTempPath()) ("Tymra test " + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path $sample
$exe = Join-Path $sample 'Tymra.exe'
Copy-Item -LiteralPath $Binary -Destination $exe
$assembly = [Reflection.Assembly]::LoadFrom($exe)
Add-Type -AssemblyName PresentationFramework
$null = New-Item -ItemType File "$sample\portable.flag"
$app = [Windows.Application]::new()
$app.Resources=[Windows.Application]::LoadComponent([uri]::new('/Tymra;component/Desktop/Themes/Controls.xaml',[UriKind]::Relative))
$null = New-Item -ItemType Directory -Path (Join-Path $sample 'Profiles')
$session = [Switcher.Sessions]::new()
$session.Data.Folders.Add('Work')
$session.Data.Order.AddRange([int[]]@(0,1,2,6,8,7,4,3,5))
$session.Data.Hidden.Add(3)
foreach ($profileName in @('Research 01','Research 02','ملاحظات','Design 04','Design 05')) {
    $profile = [Switcher.Profile]::Create($profileName)
    $session.Profiles.Add($profile)
    $details = $session.Data.For($profile)
    $details.Folders.Add('Work')
    $details.Tags.Add('Studio')
    $details.Note = 'Daily review'
    $details.Status = 'Ready'
}
$session.Save()
if ([Switcher.Profile]::Load().Count -ne 5 -or [Switcher.Organization]::Load().Hidden[0] -ne 3) { throw 'Storage failed' }
$window = [Switcher.MainWindow]::new($session)
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new())
function Capture-Tymra([string]$name,[int]$width,[int]$height) {
    $window.Width = $width
    $window.Height = $height
    $window.Show()
    $window.Measure([Windows.Size]::new($width,$height))
    $window.Arrange([Windows.Rect]::new(0,0,$width,$height))
    $window.UpdateLayout()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($width,$height,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($window)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.File]::Create((Join-Path $sample "$name.png"))
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}
Capture-Tymra 'dashboard' 1440 900
$window.FindName('Search').Text = 'ملاحظات'
if ($window.DataContext.Rows.Count -ne 1) { throw 'Arabic search failed' }
$window.FindName('Search').Clear()
if ($session.CanStart($session.Profiles[0]) -or !$session.CanClean($session.Profiles[0])) { throw 'Deferred eligibility failed' }
$window.FindName('Theme').SelectedItem = 'System'
Capture-Tymra 'system' 1366 768
$window.FindName('Theme').SelectedItem = 'Dark'
Capture-Tymra 'wide' 1550 900
$window.FindName('TagFilter').SelectedItem = 'Studio'
if ($window.DataContext.Rows.Count -ne 5) { throw 'Tag filter failed' }
$window.FindName('TagFilter').SelectedIndex = 0
$window.FindName('Search').Text = 'missing'
if ($window.FindName('Empty').Visibility -ne 'Visible') { throw 'Empty state failed' }
$window.FindName('Search').Text = 'review'
if ($window.DataContext.Rows.Count -ne 5) { throw 'Note search failed' }
$window.FindName('Search').Text = 'Design'
if ($window.DataContext.Rows.Count -ne 2) { throw 'Name search failed' }
$window.DataContext.Rows[0].Selected = $true
Capture-Tymra 'narrow' 700 500
if (!$window.DataContext.Rows[0].Selected) { throw 'Selection lost' }
$window.DataContext.Rows[0].Selected = $false
$window.FindName('Theme').SelectedItem = 'Light'
Capture-Tymra 'light' 1100 690
$window.FindName('Theme').SelectedItem = 'Dark'
$window.FindName('Views').SelectedItem = 'Work'
$window.FindName('CreateButton').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
$editor = $window.FindName('EditorHost').Content
$editor.FindName('ProfileName').Text = 'Batch'
Capture-Tymra 'single' 1366 768
foreach ($invalid in @('','0','101','99999999999999','xyz')) {
    $editor.FindName('Quantity').Text = $invalid
    if ($editor.FindName('Commit').IsEnabled) { throw 'Invalid quantity accepted' }
}
$editor.FindName('Quantity').Text = '100'
if ($editor.DataContext.Drafts.Count -ne 100) { throw 'Upper bound failed' }
$editor.FindName('Quantity').Text = '3'
$editor.FindName('LanguageChoice').SelectedItem = 'ar-EG'
Capture-Tymra 'editor' 1100 690
Capture-Tymra 'small-editor' 700 600
$editor.FindName('PreviewButton').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
$editor.FindName('Preview').SelectedIndex = 1
Capture-Tymra 'preview' 700 600
$editor.FindName('CompareButton').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
Capture-Tymra 'compare' 700 500
if ($editor.FindName('Preview').Items.Count -ne 8) { throw 'Comparison failed' }
if ($editor.DataContext.Drafts.Count -ne 3 -or $editor.DataContext.Drafts[2].Language -ne 'ar-EG') { throw 'Batch lock failed' }
$editor.FindName('Commit').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
. "$PSScriptRoot\support\WaitCommit.ps1"
if ($window.FindName('Views').SelectedItem -ne 'Work' -or $window.FindName('Search').Text -ne 'Design') { throw 'Navigation lost' }
if ([Switcher.Profile]::Load().Count -ne 8) { throw 'Batch save failed' }
$batch = [Switcher.ProfileEditorViewModel]::new($session,$null)
$batch.Name = 'Retry'
$batch.Generate([Switcher.Settings]::new(),100,$false)
if ($batch.Drafts.Count -ne 100) { throw 'Batch limit failed' }
$batch.Generate([Switcher.Settings]::new(),3,$false)
$storage = Join-Path $sample 'Profiles\organization.json'
$stream = [IO.File]::Open($storage,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::None)
try {
    try { $batch.Commit('Test','New','Lab') } catch { if ($batch.Completed -ne 1) { throw } }
} finally { $stream.Dispose() }
if ($batch.Completed -ne 1) { throw 'Expected interrupted batch' }
$batch.Commit('Test','New','Lab')
if ([Switcher.Profile]::Load().Count -ne 11) { throw 'Retry duplicated profiles' }
if ($window.FindName('Table').Columns[3].Visibility -ne 'Collapsed') { throw 'Hidden preference lost' }
$window.Close()
[IO.File]::WriteAllText($storage,'{invalid')
try { $null = [Switcher.Organization]::Load(); throw 'Invalid file accepted' } catch {
    if ($_.Exception.Message -eq 'Invalid file accepted') { throw }
}
if ([IO.File]::ReadAllText($storage) -ne '{invalid') { throw 'Invalid file overwritten' }
$session.Dispose()
if (!$env:CI) { Write-Output $sample }
Write-Output 'Storage, search, selection, theme, layout, batch generation and save passed.'