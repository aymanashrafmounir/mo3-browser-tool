param([string]$Binary="$PSScriptRoot\..\src\bin\Tymra.exe")
$ErrorActionPreference='Stop'
$sample=Join-Path $env:TEMP ("Tymra dpi " + [guid]::NewGuid())
$null=New-Item -ItemType Directory "$sample\Profiles"
Copy-Item -LiteralPath $Binary "$sample\Tymra.exe"
Add-Type -AssemblyName PresentationFramework
$null=[Reflection.Assembly]::LoadFrom("$sample\Tymra.exe")
$app=[Windows.Application]::new()
$app.Resources=[Windows.Application]::LoadComponent([uri]::new('/Tymra;component/Desktop/Themes/Controls.xaml',[UriKind]::Relative))
$session=[Switcher.Sessions]::new()
$session.Profiles.Add([Switcher.Profile]::Create('Research'))
$window=[Switcher.MainWindow]::new($session)
$root=$window.Content
$window.Content=$null
foreach ($scale in 1,1.25,1.5,2) {
    [Windows.Media.VisualTreeHelper]::SetRootDpi($root,[Windows.DpiScale]::new($scale,$scale))
    $size=[Windows.Size]::new(700,600)
    foreach ($mode in 'Dashboard','Editor') {
        if ($mode -eq 'Editor') {
            $window.FindName('CreateButton').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
            $editor=$window.FindName('EditorHost').Content
            $editor.FindName('ProfileName').Text='Review'
            $control=$editor.FindName('Commit')
        } else { $control=$window.FindName('CreateButton') }
        $root.Measure($size)
        $root.Arrange([Windows.Rect]::new(0,0,700,600))
        $root.UpdateLayout()
        [Windows.Media.VisualTreeHelper]::SetRootDpi($root,[Windows.DpiScale]::new(1.01,1.01))
        [Windows.Media.VisualTreeHelper]::SetRootDpi($root,[Windows.DpiScale]::new($scale,$scale))
        $root.UpdateLayout()
        $actual=[Windows.Media.VisualTreeHelper]::GetDpi($control)
        if ($actual.DpiScaleX -ne $scale -or $control.ActualWidth -le 10) { throw "DPI mismatch $mode $scale" }
        $point=$control.TranslatePoint([Windows.Point]::new(0,0),$root)
        if ($point.X -lt 0 -or $point.Y -lt 0 -or $point.X+$control.ActualWidth -gt 700 -or
            $point.Y+$control.ActualHeight -gt 600) { throw "Offscreen $mode $scale" }
        $image=[Windows.Media.Imaging.RenderTargetBitmap]::new(700*$scale,600*$scale,96*$scale,96*$scale,[Windows.Media.PixelFormats]::Pbgra32)
        $image.Render($root)
        if ($mode -eq 'Editor') { $window.Back() }
        Write-Output "$mode $($actual.PixelsPerInchX) DPI, primary command in bounds"
    }
}
$session.Dispose()
