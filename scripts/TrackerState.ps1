# A unit may change only the state of an existing item. Daily rewrites stay independent.
param([string]$Repo, [switch]$Owned, [switch]$Stage, [switch]$Revert, [string]$Expected,
    [ValidateSet('PLANNED','IN WORK','FIXED-UNTESTED','TESTED OK')][string]$To)
$Repo = (Resolve-Path -LiteralPath $Repo).Path
$path = Join-Path $Repo 'TRACKER.md'
$receipt = Join-Path $Repo '.worker-state\tracker-unit.txt'
$driver = Join-Path $Repo '.worker-state\driver.json'
$state = '(?<=[ \t])(?:PLANNED|IN WORK|FIXED-UNTESTED|TESTED OK)(?=[ \t]*$)'
function Find-Entry([string]$text,[string]$entry) {
    $pattern = '(?m)(?:^|(?<=^\uFEFF))' + [regex]::Escape($entry) + '(?=\r?$)'
    $hits = [regex]::Matches($text,$pattern)
    if ($hits.Count -gt 1) { throw 'Ambiguous tracker entry.' }
    if ($hits.Count) { return $hits[0].Index }
    return -1
}
if ($Owned -or $Expected -or $Stage -or $Revert) {
    $ErrorActionPreference = 'Stop'
    if (!(Test-Path -LiteralPath $driver)) { return $false }
    $id = ([IO.File]::ReadAllText($driver) | ConvertFrom-Json).trackerId
    if (!$id) { return $false }
    $unit = $null
    if (Test-Path -LiteralPath $receipt) {
        $raw = [IO.File]::ReadAllText($receipt)
        if ($raw.StartsWith('{')) {
            $saved = $raw | ConvertFrom-Json
            if ($saved.id -ceq $id) { $unit = $saved }
        }
    }
    if (!$unit) {
        if (!$Expected) { return $false }
        if (!(Test-Path -LiteralPath $path)) { throw 'Tracker missing during unit edit.' }
        $stamp = (Get-FileHash -LiteralPath $path).Hash
        & git.exe -C $Repo diff --quiet HEAD -- TRACKER.md
        if ($LASTEXITCODE) { throw 'Independent tracker edit pending.' }
        & git.exe -C $Repo ls-files --error-unmatch -- TRACKER.md > $null
        if ($LASTEXITCODE) { throw 'Tracker is not saved yet.' }
    }
    if ($Revert) {
        foreach ($edit in $unit.edits) {
            $edit | Add-Member NoteProperty to ([regex]::Match($edit.after,$state).Value)
        }
        if (!(Test-Path -LiteralPath $path)) {
            foreach ($edit in $unit.edits) {
                if ($edit.before -cne $edit.after) { $edit | Add-Member NoteProperty unresolved $true -PassThru }
            }
            return
        }
    }
    $encoding = [Text.UTF8Encoding]::new($false,$true)
    $access = if ($Expected -or $Revert) { 'ReadWrite' } else { 'Read' }
    $stream = [IO.File]::Open($path,'Open',$access,'None')
    try {
        if (!$unit) {
            if ((Get-FileHash -InputStream $stream).Hash -cne $stamp) { throw 'Tracker changed during edit.' }
            $stream.Position = 0
        }
        $bytes = [byte[]]::new($stream.Length)
        if ($stream.Read($bytes,0,$bytes.Length) -ne $bytes.Length) { throw 'Incomplete tracker read.' }
        $body = $encoding.GetString($bytes)
        if (!$unit) { $unit = @{ id=$id; baseline=$body; edits=@() } }
        if ($Expected) {
            if (!$To -or $Expected -cnotmatch $state) { throw 'Supply the exact tracker line and new state.' }
            $pos = Find-Entry $body $Expected
            if ($pos -lt 0) { throw 'Tracker item changed.' }
            $new = $Expected -creplace $state,$To
            $prior = @($unit.edits | Where-Object { $_.after -ceq $Expected })
            if ($prior.Count) { $prior[0].after = $new }
            else {
                if ((Find-Entry $unit.baseline $Expected) -lt 0 -or $unit.edits.before -ccontains $Expected) { throw 'Independent tracker edit pending.' }
                $unit.edits = @($unit.edits) + @{ before=$Expected; after=$new }
            }
            $body = $body.Remove($pos,$Expected.Length).Insert($pos,$new)
            [void](Find-Entry $body $new)
            [IO.File]::WriteAllText($receipt,($unit | ConvertTo-Json -Depth 5 -Compress))
        } else {
            # Require every transition for review and finish. Undo only exact matches in the current layout.
            $projected = $unit.baseline
            $found = $false
            foreach ($edit in $unit.edits) {
                if ($edit.before -ceq $edit.after) { continue }
                $pos = Find-Entry $body $edit.after
                if ($Revert) {
                    $unresolved = $pos -lt 0 -and (Find-Entry $body $edit.before) -lt 0
                    $edit | Add-Member NoteProperty unresolved $unresolved -PassThru
                }
                if ($pos -lt 0) {
                    if ($Revert) { continue }
                    throw "Tracker rewrite conflict. Restore the recorded line before saving: $($edit.after)"
                }
                $found = $true
                if ($Revert) {
                    $body = $body.Remove($pos,$edit.after.Length).Insert($pos,$edit.before)
                } elseif ($Stage) {
                    $at = Find-Entry $projected $edit.before
                    $projected = $projected.Remove($at,$edit.before.Length).Insert($at,$edit.after)
                }
            }
            if ($Owned -or !$found) { return $found }
            if ($Stage) {
                $temp = "$receipt.tmp"
                try {
                    [IO.File]::WriteAllBytes($temp,$encoding.GetBytes($projected))
                    $blob = & git.exe -C $Repo hash-object -w --path=TRACKER.md -- $temp
                    if ($LASTEXITCODE) { throw 'Cannot prepare tracker entry.' }
                    & git.exe -C $Repo update-index --cacheinfo "100644,$blob,TRACKER.md"
                    if ($LASTEXITCODE) { throw 'Cannot stage tracker entry.' }
                } finally { [IO.File]::Delete($temp) }
                return
            }
        }
        $next = $encoding.GetBytes($body)
        $stream.Position = 0
        $stream.Write($next,0,$next.Length)
        $stream.SetLength($next.Length)
    } finally { $stream.Dispose() }
    return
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
