param([string]$Binary, [int]$Count,[switch]$Extended)
$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:TEMP ("Tymra perf " + [guid]::NewGuid())
$root = New-Item -ItemType Directory -Path "$dir\Profiles"
$exe = Join-Path $dir ([IO.Path]::GetFileName($Binary))
Copy-Item -LiteralPath $Binary -Destination $exe
$null=New-Item -ItemType File "$dir\portable.flag"
for ($i=0; $i -lt $Count; $i++) {
    $folder = [IO.Directory]::CreateDirectory((Join-Path $root.FullName ([guid]::NewGuid().ToString('N'))))
    [IO.File]::WriteAllText("$($folder.FullName)\name.txt","Sample $i")
}
$watch = [Diagnostics.Stopwatch]::StartNew()
$null = [Reflection.Assembly]::LoadFrom($exe)
$app = [Switcher.App]::new()
$app.InitializeComponent()
$app.ShutdownMode="OnExplicitShutdown"
$session = [Switcher.Sessions]::new()
$renderStart=$watch.ElapsedMilliseconds
$window = [Switcher.MainWindow]::new($session)
$window.Show()
$window.UpdateLayout()
$startup = $watch.ElapsedMilliseconds
$search = $window.FindName('Search')
$samples = foreach ($i in 1..20) {
    $watch.Restart()
    $search.Text = if ($i % 2) { 'Sample 1' } else { '' }
    $window.UpdateLayout()
    $watch.ElapsedMilliseconds
}
if ($window.DataContext.Rows.Count -ne $Count) { throw 'Missing records' }
$process = Get-Process -Id $PID
$p95 = ($samples | Sort-Object)[18]
$memory = [int]($process.WorkingSet64 / 1MB)
$row="$Count $startup $p95 $memory $($process.HandleCount)"
$window.Close()
if($Extended){
    $watch.Restart()
    $session=[Switcher.Sessions]::new()
    $window=[Switcher.MainWindow]::new($session)
    $window.Show()
    $window.UpdateLayout()
    $warm=$watch.ElapsedMilliseconds
    $views=$window.FindName('Views')
    for($i=0;$i -lt $Count;$i+=2){$session.Data.For($session.Profiles[$i]).Favorite=$true}
    $filters=foreach($i in 1..7){
        $watch.Restart()
        $views.SelectedIndex=if($i%2){2}else{0}
        $window.UpdateLayout()
        $watch.ElapsedMilliseconds
        $expected=if($i%2){[math]::Ceiling($Count/2)}else{$Count}
        if($window.DataContext.Rows.Count -ne $expected){throw 'Filter count changed'}
    }
    $views.SelectedIndex=0
    $window.UpdateLayout()
    $table=$window.FindName('Table')
    $sorts=foreach($i in 1..7){
        $direction=if($i%2){'Descending'}else{'Ascending'}
        $order=[ComponentModel.SortDescription]::new('Name',$direction)
        $watch.Restart()
        $defer=$table.Items.DeferRefresh()
        try{
            $table.Items.SortDescriptions.Clear()
            $table.Items.SortDescriptions.Add($order)
        }finally{$defer.Dispose()}
        $window.UpdateLayout()
        $watch.ElapsedMilliseconds
        if($table.Items.Count -ne $Count){throw 'Sort lost data'}
        if(($table.Items[0].Name -eq 'Sample 0') -ne ($direction -eq 'Ascending')){throw 'Sort order'}
    }
    $row+=" $($startup-$renderStart) $warm $(($filters|Sort-Object)[3]) $(($sorts|Sort-Object)[3])"
    $window.Close()
}
$app.Shutdown()
Write-Output $row
