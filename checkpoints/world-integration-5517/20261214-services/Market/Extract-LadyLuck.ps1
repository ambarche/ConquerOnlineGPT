$ErrorActionPreference='Stop'
# Extract only the existing welcome, rules, and exit options. No billing or reward actions.
$sql='D:\CQ GPT\OpenConquerEmulator5517-Evaluation\zfserver v2.5517 DB\zf.sql'
if((Get-FileHash $sql).Hash -ne '02387CE6332897EB5D7EC200AA71FD90586F4F1A031DB9013E5C3B6B2484505D'){throw 'Unqualified cq_action source'}
$ids=5050020,5050021,5050022,5050023,5050025,5050027,5050070,5050071,5050072,5050073
$rows=@{}
foreach($l in [IO.File]::ReadLines($sql)){
    if($l -notmatch "^INSERT INTO .?cq_action.?\s+VALUES\s*\((50500[27][0-9]), \d+, 0000, (010[12]), 0, '(.*)'\);$"){continue}
    $k=[int]$Matches[1]
    if($k -notin $ids){continue}
    if($rows.ContainsKey($k)){throw "Duplicate action $k"}
    $s=$Matches[3].Replace('~',' ').Trim()
    if($k -in 5050025,5050027,5050073){
        $dst=if($k -eq 5050025){5050070}else{0}
        if($Matches[2] -ne '0102' -or !$s.EndsWith(" $dst")){throw "Unexpected dialogue edge $k"}
        $s=$s.Substring(0,$s.LastIndexOf(' '))
    }elseif($Matches[2] -ne '0101'){throw "Unexpected dialogue action $k"}
    if(!$s -or $s.Length -ge 255){throw "Invalid line $k"}
    $rows.Add($k,$s)
}
$file="$PSScriptRoot\LocalArt\LadyLuck5517.txt"
if($rows.Count -ne $ids.Count){throw "LadyLuck rows: $($rows.Count)"}
[IO.File]::WriteAllLines($file,[string[]]($ids|ForEach-Object{$rows[$_]}),[Text.UTF8Encoding]::new($false))
"LADYLUCK_ROWS=$($rows.Count) SHA256=$((Get-FileHash $file).Hash)"
