param([Parameter(Mandatory)][string]$Work,[Parameter(Mandatory)][string]$Archive)
$ErrorActionPreference = 'Stop'
$id = Split-Path $Work -Leaf
if ($id -notmatch '^TymraQA[a-f0-9]{32}$') { throw 'Use an isolated upgrade harness output' }
if ((Get-FileHash $Archive).Hash -ne 'AD0827E17EEB55254E9F940247A8289AF505DC46CA21A5E5364255413F546EF1') {
    throw 'Expected the official 2.0.0 archive'
}
$reg = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$id"
if (Test-Path $reg) { throw 'Fixture already installed' }
$target = "$Work\Legacy"
$setup = (Get-ChildItem "$Work\dist\Tymra-Setup-*.exe" | Sort-Object Name | Select-Object -First 1).FullName
function Invoke-Candidate($path,$expected) {
    $proc = Start-Process $setup -WindowStyle Hidden -ArgumentList "/S /D=$path" -Wait -PassThru
    if (($proc.ExitCode -eq 0) -ne $expected) { throw "Unexpected installer result $($proc.ExitCode)" }
}
Invoke-Candidate $target $true
if ((Get-ItemProperty $reg).InstallLocation -ne $target) { throw 'Wrong fixture' }
Expand-Archive $Archive "$Work\Previous"
Copy-Item "$Work\Previous\Tymra.exe" $target -Force
Remove-Item -LiteralPath "$target\Tymra.install"
Remove-ItemProperty $reg -Name InstallLocation,Identity
Set-ItemProperty $reg -Name DisplayVersion -Value '2.0.0'
$null = New-Item -ItemType Directory "$target\Profiles\sample\UserData" -Force
$files = 'Profiles\sample\UserData\Cookies','Profiles\sample\proxy.dat','Profiles\organization.json','profiles.location'
foreach ($name in $files) { Set-Content "$target\$name" 'synthetic' }
$before = foreach ($name in $files) { (Get-FileHash "$target\$name").Hash }
Invoke-Candidate "$Work\Duplicate" $true
if ((Test-Path "$Work\Duplicate") -or (Get-ItemProperty $reg).DisplayVersion -eq '2.0.0') { throw 'Discovery' }
Copy-Item $target "$Work\Ambiguous" -Recurse
Invoke-Candidate "$Work\Ambiguous" $false
$after = foreach ($name in $files) { (Get-FileHash "$target\$name").Hash }
if (Compare-Object $before $after) { throw 'Data loss' }
Start-Process "$target\Uninstall.exe" -ArgumentList '/S' -WindowStyle Hidden -Wait
if (Test-Path $reg) { throw 'Uninstall' }
Write-Host 'Published binary, legacy metadata, duplicate prevention, ambiguity, preservation and uninstall OK'
