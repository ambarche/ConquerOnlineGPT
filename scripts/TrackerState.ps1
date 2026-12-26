# A unit may change only the state of an existing item. Daily rewrites stay independent.
param([string]$Repo, [switch]$Owned, [string]$Expected,
    [ValidateSet('PLANNED','IN WORK','FIXED-UNTESTED','TESTED OK')][string]$To)
$Repo = (Resolve-Path -LiteralPath $Repo).Path
$path = Join-Path $Repo 'TRACKER.md'
$receipt = Join-Path $Repo '.worker-state\tracker-unit.txt'
$driver = Join-Path $Repo '.worker-state\driver.json'
$state = '(?<=[ \t])(?:PLANNED|IN WORK|FIXED-UNTESTED|TESTED OK)(?=[ \t]*$)'
if ($Owned -or $Expected) {
    if (!(Test-Path -LiteralPath $driver) -or !(Test-Path -LiteralPath $path)) { return $false }
    $id = ([IO.File]::ReadAllText($driver) | ConvertFrom-Json).trackerId
    if (!$id) { return $false }
    $stamp = "$id $((Get-FileHash -LiteralPath $path).Hash)"
    $ours = (Test-Path -LiteralPath $receipt) -and [IO.File]::ReadAllText($receipt) -ceq $stamp
    if ($Expected) {
        if (!$To -or $Expected -cnotmatch $state) { throw 'Supply the exact tracker line and new state.' }
        if (!$ours) {
            & git.exe -C $Repo diff --quiet HEAD -- TRACKER.md
            if ($LASTEXITCODE) { throw 'Independent tracker edit pending.' }
            & git.exe -C $Repo ls-files --error-unmatch -- TRACKER.md > $null
            if ($LASTEXITCODE) { throw 'Tracker is not saved yet.' }
        }
        $encoding = [Text.UTF8Encoding]::new($false,$true)
        $stream = [IO.File]::Open($path,'Open','ReadWrite','None')
        try {
            if ("$id $((Get-FileHash -InputStream $stream).Hash)" -cne $stamp) { throw "Tracker changed during edit." }
            $stream.Position = 0
            $bytes = [byte[]]::new($stream.Length)
            if ($stream.Read($bytes,0,$bytes.Length) -ne $bytes.Length) { throw "Incomplete tracker read." }
            $body = $encoding.GetString($bytes)
            $pattern = '(?m)(?:^|(?<=^\uFEFF))' + [regex]::Escape($Expected) + '(?=\r?$)'
            $hits = [regex]::Matches($body,$pattern)
            if ($hits.Count -ne 1) { throw 'Tracker item moved or ambiguous.' }
            $next = $encoding.GetBytes($body.Remove($hits[0].Index,$Expected.Length).Insert($hits[0].Index,($Expected -creplace $state,$To)))
            $stream.Position = 0
            $stream.Write($next,0,$next.Length)
            $stream.SetLength($next.Length)
            $stream.Position = 0
            [IO.File]::WriteAllText($receipt,"$id $((Get-FileHash -InputStream $stream).Hash)")
        } finally { $stream.Dispose() }
        return
    }
    if (!$ours) { return $false }
}
$delta = @(& git.exe -C $Repo -c core.safecrlf=false diff --no-ext-diff --no-color --unified=0 HEAD -- TRACKER.md)
if ($LASTEXITCODE) { throw 'Cannot check tracker changes.' }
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
