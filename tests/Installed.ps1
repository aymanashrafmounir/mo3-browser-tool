param([string]$Setup = "$PSScriptRoot\..\dist\Tymra-Setup-2.0.0-win-x64.exe")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$install = "$env:LOCALAPPDATA\Programs\Tymra"
$data = "$env:LOCALAPPDATA\Tymra"
$shortcut = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Tymra.lnk"
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Tymra'
foreach ($path in @($install,$data,$shortcut,$key)) {
    if (Test-Path -LiteralPath $path) { throw 'Use a clean test account' }
}
function Install-Preview {
    $result = Start-Process -FilePath $Setup -ArgumentList '/S' -Wait -PassThru -WindowStyle Hidden
    if ($result.ExitCode -ne 0 -or !(Test-Path $shortcut)) { throw 'Install failed' }
    if ((Get-FileHash "$install\Tymra.exe").Hash -ne (Get-FileHash "$PSScriptRoot\..\Tymra.exe").Hash) {
        throw 'Installed bytes differ'
    }
}
function Invoke-Button([string]$name) {
    $byName = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name)
    $byId = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty,$app.Id)
    for ($i=0; $i -lt 40; $i++) {
        Start-Sleep -Milliseconds 250
        $windows = [Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children,$byId)
        foreach ($window in $windows) {
            $element = $window.FindFirst([Windows.Automation.TreeScope]::Descendants,$byName)
            if ($element) {
                $element.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
                return
            }
        }
    }
    throw "Missing control $name"
}
function Remove-Preview {
    Start-Process -FilePath "$install\Uninstall.exe" -ArgumentList '/S' -WindowStyle Hidden -Wait
    if ((Test-Path "$install\Tymra.exe") -or (Test-Path $key)) { throw 'Uninstall failed' }
    if (!(Test-Path $nameFile)) { throw 'Profile lost' }
}
Install-Preview
$app = Start-Process -FilePath "$install\Tymra.exe" -PassThru -WindowStyle Normal
Invoke-Button 'Set up later'
Invoke-Button 'Quick Profile'
Start-Sleep -Seconds 1
$nameFile = (Get-ChildItem "$data\Profiles\*\name.txt" | Select-Object -First 1).FullName
if (!$nameFile) { throw 'Quick creation failed' }
if (!$app.CloseMainWindow() -or !$app.WaitForExit(10000)) { throw 'Close failed' }
Install-Preview
Remove-Preview
Install-Preview
$app = Start-Process -FilePath "$install\Tymra.exe" -PassThru -WindowStyle Normal
Invoke-Button 'Quick Profile'
Start-Sleep -Seconds 1
if (!$app.CloseMainWindow() -or !$app.WaitForExit(10000)) { throw 'Reopen failed' }
if (@(Get-ChildItem "$data\Profiles\*\name.txt").Count -ne 2) { throw 'Unexpected profile count' }
Remove-Preview
Write-Output 'Install, defer, Quick Profile, repair, uninstall, reinstall and persistence passed.'
if (@(Get-ChildItem "$data\Profiles\*\name.txt").Count -eq 2 -and (Test-Path -LiteralPath $nameFile)) {
    $destination = Join-Path $env:TEMP ("Tymra installed fixture " + [guid]::NewGuid())
    Move-Item -LiteralPath $data -Destination $destination
}
