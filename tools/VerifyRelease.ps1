param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $Directory).Path
$version=& "$PSScriptRoot\Version.ps1"
$installer="Tymra-Setup-$version-win-x64.exe"
$portable="Tymra-Portable-$version-win-x64.zip"
$allowed=@($installer,$portable,'SHA256SUMS.txt','SHA256SUMS.txt.sig')
$items=Get-ChildItem -Force -LiteralPath $root
if($items.Count -ne 4 -or (Compare-Object $allowed $items.Name -CaseSensitive)){
    throw 'Expected exactly the four Tymra release files.'
}
foreach($item in $items){
    if($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){
        throw 'Expected regular files.'
    }
}
$source=Get-Content -Raw -LiteralPath "$PSScriptRoot\..\src\Desktop\Updates\UpdateTrust.cs"
if($source -notmatch 'PublicKey = "(<RSAKeyValue>[^"]+)";'){throw 'Missing public key'}
$key=$Matches[1]
$sumPath=Join-Path $root 'SHA256SUMS.txt'
$bytes=[IO.File]::ReadAllBytes($sumPath)
$sig=[IO.File]::ReadAllBytes("$sumPath.sig")
$rsa=[Security.Cryptography.RSA]::Create()
try {
    $rsa.FromXmlString($key)
    if($rsa.KeySize -lt 3072 -or $sig.Length*8 -ne $rsa.KeySize){throw 'Unexpected signature size'}
    $valid=$rsa.VerifyData($bytes,$sig,[Security.Cryptography.HashAlgorithmName]::SHA256,
        [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    if(!$valid){throw 'The detached signature does not match the trusted key.'}
    Write-Output "Verified the exact SHA256SUMS.txt bytes with the pinned RSA $($rsa.KeySize) public key."
} finally {$rsa.Dispose()}
$lines=[IO.File]::ReadAllLines($sumPath)
if($lines.Count -ne 2){throw 'Expected two checksums.'}
foreach($file in $installer,$portable){
    $digest=(Get-FileHash -LiteralPath (Join-Path $root $file) -Algorithm SHA256).Hash
    if($lines -cnotcontains "$digest  $file"){throw "Digest mismatch $file"}
    Write-Output "$digest  $file"
}
$setup=(Get-Item -LiteralPath (Join-Path $root $installer)).VersionInfo
if($setup.FileVersion -ne $version -or $setup.ProductName -ne 'Tymra'){throw 'Unexpected setup metadata'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead((Join-Path $root $portable))
try {
    $expected=@('LICENSE','Lucide-LICENSE.txt','Notices.md','portable.flag','Tymra.exe')
    if($zip.Entries.Count -ne 5 -or (Compare-Object $expected $zip.Entries.FullName -CaseSensitive)){
        throw 'Unexpected ZIP contents'
    }
    if($zip.GetEntry('portable.flag').Length -ne 0){throw 'Incorrect portable marker'}
    $work=Join-Path ([IO.Path]::GetTempPath()) ('TymraVerify-'+[guid]::NewGuid().ToString('N'))
    $null=New-Item -ItemType Directory -Path $work
    [IO.Compression.ZipFileExtensions]::ExtractToDirectory($zip,$work)
} finally {$zip.Dispose()}
if([Reflection.AssemblyName]::GetAssemblyName("$work\Tymra.exe").Version.ToString() -ne "$version.0"){
    throw 'Unexpected portable version'
}
foreach($file in 'LICENSE','Lucide-LICENSE.txt','Notices.md'){
    $reference=if($file -eq 'LICENSE'){"$PSScriptRoot\..\LICENSE"}else{"$PSScriptRoot\..\docs\$file"}
    $text=[IO.File]::ReadAllText($reference).Replace("`r",'')
    if([IO.File]::ReadAllText("$work\$file").Replace("`r",'') -cne $text){throw "Unexpected notice $file"}
}
Write-Output "Verified $version installer version, portable assembly, file allowlist and notices."
