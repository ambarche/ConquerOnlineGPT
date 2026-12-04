$ErrorActionPreference='Stop'
# Classify only table definitions, not player/account row contents.
function Get-ClaimMarkerShape([string]$path) {
    $counts=@{accounts=0;characters=0}
    $markers=@{accounts=0;characters=0}
    $table=$null
    foreach($line in [IO.File]::ReadLines($path)) {
        if($line -match '(?i)^CREATE TABLE\s+\x60?(accounts|characters)\x60?\s*\(') {
            $table=$Matches[1].ToLowerInvariant()
            $counts[$table]++
        } elseif($table) {
            if($line -match '(?i)^\s*\x60?NovicePackClaimed\x60?\s+') { $markers[$table]++ }
            if($line -match '^\)\s*(ENGINE=|;)') { $table=$null }
        }
    }
    if($table -or $counts.accounts -ne 1 -or $counts.characters -ne 1 -or $markers.accounts -gt 1 -or $markers.characters -gt 1) {return 'UNKNOWN'}
    if($markers.accounts -eq 1 -and $markers.characters -eq 1) {return 'DUAL_MARKER'}
    if($markers.accounts -eq 0 -and $markers.characters -eq 0) {return 'PRE_MARKER'}
    return 'PARTIAL_MARKER'
}
$n=0
function Check($label,$expected,$text) {
    $p=[IO.Path]::GetTempFileName()
    try {
        [IO.File]::WriteAllText($p,$text)
        $actual=Get-ClaimMarkerShape $p
        if($actual -cne $expected){throw "$label expected $expected actual $actual"}
        $script:n++
        "PASS $label"
    }finally{Remove-Item -LiteralPath $p -Force}
}
$a="CREATE TABLE accounts ("+[char]10+" UID int,"+[char]10
$c="CREATE TABLE characters ("+[char]10+" UID int,"+[char]10
$m=" NovicePackClaimed tinyint DEFAULT NULL,"+[char]10
$end=" PRIMARY KEY (UID)"+[char]10+") ENGINE=InnoDB;"+[char]10
Check 'old dump cannot attest claim history' 'PRE_MARKER' ($a+$end+$c+$end)
Check 'dual marker definitions classified' 'DUAL_MARKER' ($a+$m+$end+$c+$m+$end)
Check 'only accounts marker' 'PARTIAL_MARKER' ($a+$m+$end+$c+$end)
Check 'only characters marker' 'PARTIAL_MARKER' ($a+$end+$c+$m+$end)
Check 'missing characters definition' 'UNKNOWN' ($a+$end)
Check 'duplicate account definition' 'UNKNOWN' ($a+$end+$a+$end+$c+$end)
Check 'duplicate marker column' 'UNKNOWN' ($a+$m+$m+$end+$c+$m+$end)
Check 'row text cannot qualify old dump' 'PRE_MARKER' ($a+$end+$c+$end+"INSERT INTO accounts VALUES ('NovicePackClaimed');")
Check 'unfinished definition' 'UNKNOWN' ($a+$end+$c+$m)
"TOTAL=$n"