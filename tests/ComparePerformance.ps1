param(
    [Parameter(Mandatory)][string]$Before,
    [Parameter(Mandatory)][string]$After,
    [int[]]$Sizes=@(10,100,500,1000,5000),
    [ValidateRange(1,5)][int]$Passes=3
)
$ErrorActionPreference='Stop'
$bins=@{Baseline=(Resolve-Path $Before).Path;Candidate=(Resolve-Path $After).Path}
$names='Profiles','Show','Search','MiB','Handles','Render','Warm','Filter','Sort'
$raw=foreach($i in 1..$Passes){
    foreach($size in $Sizes){
        if($size -lt 2 -or $size -gt 5000){throw 'Expected 2 to 5000 profiles'}
        $order=if($i%2){'Baseline','Candidate'}else{'Candidate','Baseline'}
        foreach($label in $order){
            $line=powershell -NoProfile -STA -File "$PSScriptRoot\Performance.ps1" $bins[$label] $size -Extended
            if($LASTEXITCODE -or $line -notmatch '^\d+( \d+){8}$'){throw "Unusable measurement $label $size $line"}
            $values=$line.Split(' ')
            if([int]$values[0] -ne $size){throw 'Unexpected fixture count'}
            Write-Host "$label $i $line"
            $record=[ordered]@{Build=$label;Run=$i}
            for($j=0;$j -lt $names.Count;$j++){$record[$names[$j]]=[int]$values[$j]}
            [pscustomobject]$record
        }
    }
}
$folder=Join-Path $PSScriptRoot '..\artifacts\performance'
$null=New-Item -ItemType Directory -Path $folder -Force
$raw | Export-Csv -LiteralPath "$folder\samples.csv" -NoTypeInformation -Encoding utf8
$summary=foreach($size in $Sizes){
    foreach($label in 'Baseline','Candidate'){
        $records=@($raw | Where-Object {$_.Build -eq $label -and $_.Profiles -eq $size})
        if($records.Count -ne $Passes){throw 'Missing performance samples'}
        $item=[ordered]@{Build=$label;Profiles=$size}
        foreach($metric in $names[1..8]){
            $list=@($records|ForEach-Object {$_.$metric}|Sort-Object)
            $item[$metric]=($list[[int][math]::Floor(($Passes-1)/2)]+$list[[int][math]::Floor($Passes/2)])/2
        }
        if($label -eq 'Candidate' -and $size -le 1000 -and
            ($item.Show -ge 3000 -or $item.Search -ge 150 -or $item.MiB -ge 350)){
            Write-Warning "Performance review required at $size profiles. See medians.csv."
        }
        [pscustomobject]$item
    }
}
$summary | Export-Csv -LiteralPath "$folder\medians.csv" -NoTypeInformation -Encoding utf8
$summary | Format-Table -AutoSize
