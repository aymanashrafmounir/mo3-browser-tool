param([Parameter(Mandatory)][string]$Compiler)
$ErrorActionPreference = 'Stop'
$id = 'TymraQA' + [guid]::NewGuid().ToString('N')
$work = (New-Item -ItemType Directory "$env:TEMP\$id").FullName
Write-Host $work
$root = "$work\Custom test Ω"
$reg = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$id"
$link = [Environment]::GetFolderPath('Programs') + "\$id.lnk"
if ((Test-Path $reg) -or (Test-Path $link)) { throw 'Test identity collision' }
Set-Location "$PSScriptRoot\..\.."
Copy-Item src,assets,tools,Build.ps1,Package.ps1,LICENSE -Destination $work -Recurse
New-Item -ItemType Directory "$work\docs" | Out-Null
Copy-Item docs\Lucide-LICENSE.txt,docs\Notices.md "$work\docs"
Set-Location $work
function Edit-Source($path,$find,$replacement) {
    $text = Get-Content -Raw -LiteralPath $path -Encoding UTF8
    if (!$text.Contains($find)) { throw "Test patch missing in $path" }
    Set-Content -LiteralPath $path -Value $text.Replace($find,$replacement) -Encoding UTF8
}
foreach ($path in 'tools/setup.nsi','src/Desktop/Updates/Installation.cs') {
    Edit-Source $path 'Uninstall\Tymra' "Uninstall\$id"
    Edit-Source $path 'Tymra.lnk' "$id.lnk"
}
Edit-Source src/Desktop/Updates/Installation.cs '"Programs", "Tymra"' ('"Programs", "'+$id+'"')
Edit-Source src/Desktop/Services/Profiles/Storage.cs 'LocalApplicationData),"Tymra"' ('LocalApplicationData),"'+$id+'"')
Edit-Source src/Desktop/Updates/UpdateFeed.cs '"TymraUpdates"' ('"'+$id+'Updates"')
Copy-Item "$PSScriptRoot\UpdateTransport.cs" src/Desktop/Updates
Edit-Source src/Desktop/Updates/Replacement.cs 'foreach (var name in files) Put(Path.Combine(stage,name), Path.Combine(root,name));' '
                            foreach (var name in files)
                            {
                                Put(Path.Combine(stage,name), Path.Combine(root,name));
                                if (name == "Notices.md" && File.Exists(Path.Combine(root,"interrupt.test")))
                                    Environment.Exit(17);
                            }'
Edit-Source src/Desktop/Updates/UpdateFeed.cs "new HttpClientHandler { AllowAutoRedirect = false }" "new UpdateTransport()"
$rsa = [Security.Cryptography.RSA]::Create()
try {
    $rsa.KeySize = 3072
    $pin = [regex]::Match((Get-Content src/Desktop/Updates/UpdateTrust.cs -Raw),'PublicKey = "[^"]*"').Value
    Edit-Source src/Desktop/Updates/UpdateTrust.cs $pin ('PublicKey = "'+$rsa.ToXmlString($false)+'"')
    $initial = & ./tools/Version.ps1
    $next = ([Version]$initial).Major.ToString()+'.'+([Version]$initial).Minor+'.'+(([Version]$initial).Build+1)
    foreach ($version in $initial,$next) {
        if ($version -eq $next) {
            Edit-Source src/Desktop/AssemblyInfo.cs $initial $next
            Edit-Source src/Desktop/app.manifest "$initial.0" "$next.0"
        }
        ./Build.ps1
        $env:TYMRA_SIGNING_KEY = $rsa.ToXmlString($true)
        try { ./Package.ps1 $Compiler -Sign } finally { $env:TYMRA_SIGNING_KEY = $null }
        if($version -eq $initial){ ./tools/VerifyRelease.ps1 -Directory dist }
    }
} finally { $rsa.Dispose() }
function Invoke-Setup($version,[bool]$fail=$false) {
    $setup = "$work\dist\Tymra-Setup-$version-win-x64.exe"
    $process = Start-Process $setup -ArgumentList "/S /D=$root" -WindowStyle Hidden -PassThru
    if (!$process.WaitForExit(30000)) { throw "Timeout $version" }
    if (($process.ExitCode -ne 0) -ne $fail) { throw "Setup $version returned $($process.ExitCode)" }
}
function Assert-Installed($version) {
    $key = Get-ItemProperty $reg
    if ($key.DisplayVersion -ne $version -or $key.InstallLocation -ne $root) { throw 'Registration failed' }
    if ((New-Object -ComObject Shell.Application).NameSpace([Environment]::GetFolderPath("Programs")).ParseName("$id.lnk").GetLink.Path -ne "$root\Tymra.exe") { throw 'Shortcut' }
    if ([Reflection.AssemblyName]::GetAssemblyName("$root\Tymra.exe").Version.ToString(3) -ne $version) { throw 'Version' }
}
Invoke-Setup $initial
Assert-Installed $initial
Write-Host 'Fresh install OK'
$null = New-Item -ItemType Directory "$root\Profiles"
Set-Content "$root\Profiles\browser.txt" ''
Set-Content "$root\Profiles\sentinel" 'keep'
$lock = [IO.File]::OpenRead("$root\Tymra.exe")
try { Invoke-Setup $next $true } finally { $lock.Dispose() }
Invoke-Setup $initial
Assert-Installed $initial
$previous = $root
$root = "$work\Moved Ω"
Move-Item -LiteralPath $previous -Destination $root
$app = Start-Process "$root\Tymra.exe" -WindowStyle Normal -PassThru
Start-Sleep -Seconds 4
Assert-Installed $initial
if (!$app.CloseMainWindow() -or !$app.WaitForExit(15000)) { throw 'Close moved app' }
Write-Host 'Busy guard, repair and moved install OK'
Set-Content "$root\interrupt.test" 'fixture'
Set-Content "$root\Notices.md" 'prior fixture'
Invoke-Setup $next $true
if (!(Test-Path "$root\.tymra-rollback\pending") -or
    (Get-Content "$root\Notices.md" -First 1) -eq 'prior fixture') { throw 'No interruption' }
Remove-Item -LiteralPath "$root\interrupt.test"
Invoke-Setup $initial
Assert-Installed $initial
if (Test-Path "$root\.tymra-rollback") { throw 'Recovery incomplete' }
Write-Host 'Interrupted installation recovered'
$portable = "$work\Portable Ω"
Expand-Archive "dist\Tymra-Portable-$initial-win-x64.zip" $portable
$null = New-Item -ItemType Directory "$portable\Profiles"
Set-Content "$portable\Profiles\browser.txt" ''
Set-Content "$portable\Profiles\sentinel" 'keep'
powershell -NoProfile -STA -File "$PSScriptRoot\UpdateCases.ps1" $work $root $portable $next
if ($LASTEXITCODE) { throw 'Update cases failed' }
Assert-Installed $next
Invoke-Setup $initial $true
Invoke-Setup $next
Assert-Installed $next
Start-Process "$root\Uninstall.exe" -ArgumentList '/S' -WindowStyle Hidden -Wait
if ((Test-Path $reg) -or (Test-Path $link) -or (Test-Path "$root\Tymra.exe")) { throw 'Uninstall' }
foreach ($folder in $root,$portable) {
    if ((Get-Content "$folder\Profiles\sentinel") -ne 'keep') { throw 'Data loss' }
}
Write-Host 'Downgrade blocked, repair, uninstall and preservation OK'
