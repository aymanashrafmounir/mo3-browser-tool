param([string]$Binary="$PSScriptRoot\..\..\src\bin\Tymra.exe")
$ErrorActionPreference='Stop'
$root=Join-Path $env:TEMP ("Tymra sizes "+[guid]::NewGuid())
$null=New-Item -ItemType Directory "$root\Profiles"
[IO.File]::WriteAllText("$root\portable.flag",'')
Copy-Item $Binary "$root\Tymra.exe"
Add-Type -AssemblyName PresentationFramework
$null=[Reflection.Assembly]::LoadFrom("$root\Tymra.exe")
$app=[Windows.Application]::new()
$app.Resources=[Windows.Application]::LoadComponent([uri]::new('/Tymra;component/Desktop/Themes/Controls.xaml',[UriKind]::Relative))
$session=[Switcher.Sessions]::new()
$window=[Switcher.MainWindow]::new($session)
$content=$window.Content
$window.Content=$null
$window.FindName('CreateButton').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
$editor=$window.FindName('EditorHost').Content
$editor.FindName('ProfileName').Text='Sample'
$button=$editor.FindName('Commit')
$count=0
foreach($scale in 1,1.25,1.5,1.75,2,2.5,3){
    [Windows.Media.VisualTreeHelper]::SetRootDpi($content,[Windows.DpiScale]::new($scale,$scale))
    foreach($resolution in '680x528','800x600','1024x768','1152x864','1280x720','1280x800','1280x1024',
        '1360x768','1366x768','1440x900','1536x864','1600x900','1680x1050','1920x1080','1920x1200',
        '2048x1152','2256x1504','2560x1440','2560x1600','2880x1800','3200x1800','3440x1440','3840x2160',
        '5120x1440','5120x2880','7680x4320','1080x1920','1440x2560'){
        $pixels=$resolution.Split('x')
        foreach($inset in @(@(0,48),@(0,72),@(64,0),@(0,0))){
            $width=[math]::Floor([int]$pixels[0]/$scale)-$inset[0]
            $height=[math]::Floor([int]$pixels[1]/$scale)-$inset[1]
            if ($width -lt $window.MinWidth -or $height -lt $window.MinHeight){continue}
            $content.Measure([Windows.Size]::new($width,$height))
            $content.Arrange([Windows.Rect]::new(0,0,$width,$height))
            $content.UpdateLayout()
            $point=$button.TranslatePoint([Windows.Point]::new(0,0),$content)
            if (!$button.IsEnabled -or $button.ActualWidth -lt 40 -or $button.ActualHeight -lt 20 -or
                $point.X -lt 0 -or $point.Y -lt 0 -or $point.X+$button.ActualWidth -gt $width -or
                $point.Y+$button.ActualHeight -gt $height){throw "Create clipped at $resolution scale $scale area $width x $height"}
            $count++
        }
    }
}
if($count -lt 400){throw 'Insufficient layout coverage'}
Write-Output "Create in bounds for $count supported work areas"
$session.Dispose()
