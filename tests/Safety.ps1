param([string]$Binary = "$PSScriptRoot\..\src\bin\Tymra.exe")
$ErrorActionPreference = 'Stop'
$sample = Join-Path $env:TEMP ("Tymra safety " + [guid]::NewGuid())
$null = New-Item -ItemType Directory -Path "$sample\Profiles"
Copy-Item -LiteralPath $Binary -Destination "$sample\Tymra.exe"
$null = [Reflection.Assembly]::LoadFrom("$sample\Tymra.exe")
$null = [Switcher.Profile]::Load()
$session = [Switcher.Sessions]::new()
function Assert-Rejected([scriptblock]$operation) {
    try { & $operation } catch { return }
    throw 'Unsafe input accepted'
}
try {
    $profile = [Switcher.Profile]::Create('Test')
    $session.Profiles.Add($profile)
    $details = $session.Data.For($profile)
    $details.Status = 'Paused'
    if ($session.State($profile) -ne 'Closed') { throw 'Workflow controls browser state' }
    $session.Save()
    $session.Save()
    if ([Switcher.Compatibility]::Allows('Chrome',100,'Chromium',160)) { throw 'Unsafe cross-product' }
    if ([Switcher.Compatibility]::Allows('Chrome',160,'Chrome',159)) { throw 'Downgrade' }
    if (![Switcher.Compatibility]::Allows('Chrome',159,'Chrome',160)) { throw 'Upgrade blocked' }
    $paths = [string[]]@("$sample\Tymra.exe","$sample\.\Tymra.exe","$sample\missing.exe")
    if (@([Switcher.BrowserChoice]::Unique($paths)).Count -ne 1) { throw 'Duplicate discovery' }
    [IO.File]::WriteAllText("$sample\Profiles\browser.txt","$sample\missing.exe")
    Assert-Rejected { [Switcher.BrowserChoice]::Restore() }
    if ([Switcher.BrowserChoice]::Ready) { throw 'Missing browser became ready' }
    [Switcher.BrowserChoice]::Set($null,$true)
    if (!(Test-Path "$sample\Profiles\organization.json.bak")) { throw 'Missing backup' }
    $settings = [Switcher.Settings]::new()
    foreach ($url in @('file:///C:/','https://test:secret@example.invalid','javascript:void(0)')) {
        $settings.StartPage = $url
        Assert-Rejected { $settings.Page() }
    }
    if (([Switcher.MainWindow]::ParseTags(' a, A, b, ,')).Length -ne 2) { throw 'Tag normalization' }
    Copy-Item "$sample\Tymra.exe" "$sample\chrome.exe"
    Assert-Rejected { [Switcher.BrowserChoice]::Validate("$sample\chrome.exe") }
    $outside = New-Item -ItemType Directory -Path "$sample\outside"
    $sentinel = Join-Path $outside.FullName 'sentinel.txt'
    Set-Content -LiteralPath $sentinel -Value 'safe'
    $null = New-Item -ItemType Directory -Path $profile.Cache
    $link = Join-Path $profile.Cache 'link'
    $null = New-Item -ItemType Junction -Path $link -Target $outside.FullName
    Assert-Rejected { $profile.Clean() }
    Assert-Rejected { $profile.Delete() }
    if ((Get-Content $sentinel) -ne 'safe') { throw 'Sentinel changed' }
    [IO.Directory]::Delete($link)
    $session.CleanOrDelete([Switcher.Profile[]]@($profile),$true)
    if ((Test-Path $profile.Folder) -or !(Test-Path $sentinel)) { throw 'Delete error' }
    Write-Output 'Workflow, backup, URLs, tags, fake Chrome, junction and deletion checks passed.'
} finally { $session.Dispose() }
