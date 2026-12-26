param([string]$Binary, [int]$Count)
$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:TEMP ("Tymra perf " + [guid]::NewGuid())
$root = New-Item -ItemType Directory -Path "$dir\Profiles"
$exe = Join-Path $dir ([IO.Path]::GetFileName($Binary))
Copy-Item -LiteralPath $Binary -Destination $exe
for ($i=0; $i -lt $Count; $i++) {
    $folder = [IO.Directory]::CreateDirectory((Join-Path $root.FullName ([guid]::NewGuid().ToString('N'))))
    [IO.File]::WriteAllText("$($folder.FullName)\name.txt","Sample $i")
}
$watch = [Diagnostics.Stopwatch]::StartNew()
$null = [Reflection.Assembly]::LoadFrom($exe)
$app = [Switcher.App]::new()
$app.InitializeComponent()
$session = [Switcher.Sessions]::new()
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
Write-Output "$Count $startup $p95 $memory $($process.HandleCount)"
$window.Close()
