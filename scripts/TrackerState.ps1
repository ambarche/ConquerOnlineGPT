# A unit may change only the state of an existing item. Daily rewrites stay independent.
param([string]$Repo)
$delta = @(& git.exe -C $Repo -c core.safecrlf=false diff --no-ext-diff --no-color --unified=0 HEAD -- TRACKER.md)
if ($LASTEXITCODE) { throw 'Cannot check tracker changes.' }
$state = '(?<=[ \t])(?:PLANNED|IN WORK|FIXED-UNTESTED|TESTED OK)(?=[ \t]*$)'
$inHunk = $false
$before = [Collections.Generic.List[string]]::new()
$after = [Collections.Generic.List[string]]::new()
foreach ($line in $delta) {
    if ($line.StartsWith('@@ ')) {
        # Each previous hunk must replace entries in place.
        if ($before.Count -ne $after.Count) { return $false }
        $inHunk = $true
    }
    elseif ($inHunk -and $line.StartsWith('-')) { $before.Add($line) }
    elseif ($inHunk -and $line.StartsWith('+')) { $after.Add($line) }
}
if (!$before.Count -or $before.Count -ne $after.Count) { return $false }
for ($i = 0; $i -lt $before.Count; $i++) {
    $old = $before[$i].Substring(1)
    $new = $after[$i].Substring(1)
    if ($old -cnotmatch $state -or $new -cnotmatch $state -or
        ![string]::Equals(($old -creplace $state, '#'), ($new -creplace $state, '#'), [StringComparison]::Ordinal)) { return $false }
}
return $true
