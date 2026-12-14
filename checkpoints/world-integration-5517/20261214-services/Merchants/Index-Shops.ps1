$ErrorActionPreference='Stop'
$w=$PSScriptRoot
$r=Split-Path $w
$shop='D:\CQ GPT\5517 client\ini\Shop.dat'
$paired="$r\Integrated5517-20261214\HostRuntime-Integrated5517\Albetros.Game\bin\Debug\Misc\Shop.dat"
if((Get-FileHash $shop).Hash -ne '017609BD19798938A8BCB0EEFE9FE0F043E843B398C92219CEDBC69E3F6C85BC' -or
    (Get-FileHash $paired).Hash -ne '753E69BCE4C883EC55693060D91DA531A250C935CD61771D040CB95E6944303B'){throw 'Shop source drift'}
function Read-Shops($path){
    $id=0
    foreach($line in Get-Content $path){
        if($line -match '^\['){$id=0}
        if($line -match '^ID=(423|10014)$'){$id=[int]$Matches[1];$type=$null; $count=0}
        if(!$id){continue}
        if($line -match '^MoneyType=(\d+)$'){$type=[int]$Matches[1]}
        if($line -match '^Item(\d+)=(\d+)$'){
            if($type -ne 0 -or $count -ne [int]$Matches[1]){throw 'Currency or row ordering mismatch'}
            "$id $($Matches[2])"
            $count++
        }
    }
}
$clientRows=@(Read-Shops $shop)
$gameRows=@(Read-Shops $paired)
if($gameRows.Count -ne 42 -or ($clientRows -join ',') -cne ($gameRows -join ',')){throw 'Retail inventory mismatch'}
$ids=@($clientRows|ForEach-Object {$_.Split(' ')[1]}|Sort-Object -Unique)
$prices=@{}
$sql='D:\CQ GPT\Albetros-Validation\Task02-DatabaseRecovery-20261129\RecoverySnapshot-20261203-160739.sql'
$pattern="\(("+($ids -join '|')+"),'[^']*',"+'(?:\d+,){10}(\d+),'
foreach($line in [IO.File]::ReadLines($sql)){
    if($line -notmatch '^INSERT INTO .?itemtype.?\s'){continue}
    foreach($m in [regex]::Matches($line,$pattern)){
        $type=$m.Groups[1].Value
        if($prices.ContainsKey($type)){throw "Ambiguous price: $type"}
        $prices[$type]=[uint32]$m.Groups[2].Value
    }
}
$result=foreach($row in $clientRows){
    $type=$row.Split(' ')[1]
    if(!$prices.ContainsKey($type)){throw "No verified server price for $type"}
    "$row $($prices[$type])"
}
$f="$w\LocalArt\Merchant5517.txt"
[IO.File]::WriteAllLines($f,[string[]]$result,[Text.UTF8Encoding]::new($false))
"MERCHANT_ROWS=$($result.Count) SHA256=$((Get-FileHash $f).Hash) ZERO=$(@($result|Where-Object {$_ -match ' 0$'}).Count)"
