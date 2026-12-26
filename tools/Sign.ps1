$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw "$PSScriptRoot\..\src\Desktop\Updates\UpdateTrust.cs"
if ($source -notmatch 'PublicKey = "(<RSAKeyValue>[^"]+)";') { throw 'Configure the public key before signing' }
$public = $Matches[1]
$rsa = [Security.Cryptography.RSA]::Create()
try {
    $rsa.FromXmlString($env:TYMRA_SIGNING_KEY)
    if ($rsa.KeySize -lt 3072 -or $rsa.ToXmlString($false) -cne $public) { throw 'Incorrect signing key' }
    $path = (Resolve-Path "$PSScriptRoot\..\dist\SHA256SUMS.txt").Path
    $version = & "$PSScriptRoot\Version.ps1"
    $lines = @(Get-Content $path)
    if ($lines.Count -ne 2) { throw "Unexpected assets" }
    foreach ($name in "Tymra-Setup-$version-win-x64.exe","Tymra-Portable-$version-win-x64.zip") {
        $digest = (Get-FileHash "$PSScriptRoot\..\dist\$name").Hash
        if ($lines -cnotcontains "$digest  $name") { throw "Digest mismatch" }
    }
    $bytes = [IO.File]::ReadAllBytes($path)
    $hash = [Security.Cryptography.HashAlgorithmName]::SHA256
    $padding = [Security.Cryptography.RSASignaturePadding]::Pkcs1
    $signature = $rsa.SignData($bytes,$hash,$padding)
    if (!$rsa.VerifyData($bytes,$signature,$hash,$padding)) { throw 'Invalid signature' }
    [IO.File]::WriteAllBytes("$path.sig",$signature)
} finally {
    $rsa.Dispose()
}
