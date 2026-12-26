$source = Get-Content -Raw "$PSScriptRoot\..\src\Desktop\AssemblyInfo.cs"
if ($source -notmatch 'const string Number = "(\d+\.\d+\.\d+)";') { throw 'Missing version' }
$Matches[1]
