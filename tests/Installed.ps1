param([switch]$Chrome,[switch]$Chromium,[string]$Setup = "$PSScriptRoot\..\dist\Tymra-Setup-$(& "$PSScriptRoot\..\tools\Version.ps1")-win-x64.exe")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$install = "$env:LOCALAPPDATA\Programs\Tymra"
$data = "$env:LOCALAPPDATA\Tymra"
$shortcut = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Tymra.lnk"
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Tymra'
foreach ($path in @($install,$data,$shortcut,$key)) {
    if (Test-Path -LiteralPath $path) { throw 'Use a clean test account' }
}
function Install-Tymra {
    $result = Start-Process -FilePath $Setup -ArgumentList '/S' -Wait -PassThru -WindowStyle Hidden
    if ($result.ExitCode -ne 0 -or !(Test-Path $shortcut)) { throw 'Install failed' }
    if ((Get-FileHash "$install\Tymra.exe").Hash -ne (Get-FileHash "$PSScriptRoot\..\src\bin\Tymra.exe").Hash) {
        throw 'Installed bytes differ'
    }
}
$script:attempts = 120
function Invoke-Button([string]$name) {
    $byName = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name)
    $byId = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty,$app.Id)
    for ($i=0; $i -lt $script:attempts; $i++) {
        Start-Sleep -Milliseconds 250
        $windows = [Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children,$byId)
        foreach ($window in $windows) {
            $element = $window.FindFirst([Windows.Automation.TreeScope]::Descendants,$byName)
            if ($element -and $element.Current.IsEnabled -and $element.Current.ControlType -eq [Windows.Automation.ControlType]::Button) {
                $element.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
                return
            }
        }
    }
    throw "Missing control $name"
}
function Remove-Tymra {
    Start-Process -FilePath "$install\Uninstall.exe" -ArgumentList '/S' -WindowStyle Hidden -Wait
    if ((Test-Path "$install\Tymra.exe") -or (Test-Path $key)) { throw 'Uninstall failed' }
    if (!(Test-Path $nameFile)) { throw 'Profile lost' }
}
Install-Tymra
$app = Start-Process -FilePath "$install\Tymra.exe" -PassThru -WindowStyle Normal
if ($Chrome -or $Chromium) {
    if ($Chrome) { Invoke-Button 'Use and test selected browser' }
    else { Invoke-Button 'Install / repair Chromium 162.0.8241.0 · x64 · 503 MB' }
    $script:attempts = 4800
    Invoke-Button 'Open profiles'
    $script:attempts = 200
} else { Invoke-Button 'Set up later' }
Invoke-Button 'Quick Profile'
Start-Sleep -Seconds 1
if ($Chrome -or $Chromium) {
    $choice = [IO.File]::ReadAllText("$data\Profiles\browser.txt")
    if (!(Test-Path $choice)) { throw 'Browser path not saved' }
    Invoke-Button '▷  Start'
    $limit = [DateTime]::UtcNow.AddMinutes(2)
    $reading = @()
    while (!$reading.Count) {
        if ([DateTime]::UtcNow -gt $limit) { throw 'No installed verification response' }
        Start-Sleep -Milliseconds 500
        try {
            $json = [IO.File]::ReadAllText("$data\Profiles\organization.json")
        } catch [IO.IOException] {
            # An atomic catalog commit may briefly hold an exclusive handle.
            if (($_.Exception.HResult -band 0xffff) -ne 32) { throw }
            continue
        }
        $catalog = $json | ConvertFrom-Json
        $reading = @($catalog.Entries.PSObject.Properties | Where-Object { $_.Value.Last.Values.Count -eq 7 })
    }
    Invoke-Button 'Stop'
    Start-Sleep -Seconds 3
    Write-Output "Installed browser lifecycle and local check passed."
}
$nameFile = (Get-ChildItem "$data\Profiles\*\name.txt" | Select-Object -First 1).FullName
if (!$nameFile) { throw 'Quick creation failed' }
$locked = Start-Process -FilePath $Setup -ArgumentList '/S' -WindowStyle Hidden -PassThru -Wait
if (!$locked.ExitCode) { throw 'Upgrade ran with open executable' }
$duplicate = Start-Process -FilePath "$install\Tymra.exe" -WindowStyle Hidden -PassThru
if (!$duplicate.WaitForExit(15000)) { throw 'Second manager accepted' }
if (!$app.CloseMainWindow() -or !$app.WaitForExit(10000)) { throw 'Close failed' }
Install-Tymra
Remove-Tymra
Install-Tymra
$app = Start-Process -FilePath "$install\Tymra.exe" -PassThru -WindowStyle Normal
Invoke-Button 'Quick Profile'
Start-Sleep -Seconds 1
if (!$app.CloseMainWindow() -or !$app.WaitForExit(10000)) { throw 'Reopen failed' }
if (@(Get-ChildItem "$data\Profiles\*\name.txt").Count -ne 2) { throw 'Unexpected profile count' }
Remove-Tymra
Write-Output 'Install, defer, Quick Profile, repair, uninstall, reinstall and persistence passed.'
if (@(Get-ChildItem "$data\Profiles\*\name.txt").Count -eq 2 -and (Test-Path -LiteralPath $nameFile)) {
    $destination = Join-Path $env:TEMP ("Tymra installed fixture " + [guid]::NewGuid())
    Move-Item -LiteralPath $data -Destination $destination
}
