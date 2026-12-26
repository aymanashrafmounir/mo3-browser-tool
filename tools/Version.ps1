$source = Get-Content -Raw "$PSScriptRoot\..\src\Desktop\AssemblyInfo.cs"
if ($source -notmatch 'const string Number = "(\d+\.\d+\.\d+)";') { throw 'Missing version' }
$version = $Matches[1]
[xml]$manifest = Get-Content -Raw "$PSScriptRoot\..\src\Desktop\app.manifest"
if ($manifest.assembly.assemblyIdentity.version -ne "$version.0") { throw 'Application manifest version mismatch' }
$version
