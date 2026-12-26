param([string]$Binary = 'src/bin/Tymra.exe')
$ErrorActionPreference = 'Stop'
$sample = New-Item -ItemType Directory "$env:TEMP\TymraScreen$([guid]::NewGuid())"
Copy-Item $Binary "$sample\Tymra.exe"
$null = New-Item -ItemType Directory "$sample\Profiles"
$null = New-Item -ItemType File "$sample\portable.flag"
$assembly = [Reflection.Assembly]::LoadFrom("$sample\Tymra.exe")
$app = [Switcher.App]::new()
$app.InitializeComponent()
$window = [Switcher.MainWindow]::new([Switcher.Sessions]::new())
$window.Show()
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
function Set-Field($name,$value) {
    $window.GetType().GetField($name,$flags).SetValue($window,$value)
}
$offer = [Switcher.UpdateRelease]::new()
$offer.Version = [version]'2.1.1'
$offer.Notes = 'Improved profile management and startup reliability.'
$offer.Size = 435200
Set-Field offer $offer
foreach ($name in 'available','ready') {
    $ready = $name -eq 'ready'
    Set-Field ready $ready
    Set-Field status "Update $name"
    if ($ready) { $window.FindName('Theme').SelectedItem = 'Light' }
    $window.FindName('UpdateButton').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $panel = $window.GetType().GetField('updatePanel',$flags).GetValue($window)
    $panel.UpdateLayout()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new(420,[int]$panel.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($panel)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.File]::Create("$pwd\docs\screens\update-$name.png")
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
    $panel.Close()
}
$window.Close()
