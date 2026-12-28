# DU3: Claude Duet, the owner's Claude app, gives the first check of saved changes that Codex wrote. It is a reviewer only: it never
# writes code, never checks a change of Claude Code (same model), never checks a repair or says FIXED, and is not in Quota.ps1.
# It is off unless all of these hold: .worker-state\duet\config.json has Enabled true (a JSON boolean), a CreditExpiresUtc in the
# future and KeySha256, the owner's fingerprint of Duet's public key; and the newest commit on HEAD that changed
# scripts\duet-public-key.xml and is no longer pending in reviews.json (so it was checked by another agent and released) holds a
# key with exactly that fingerprint. A key change in a commit that still waits for its check counts for nothing.
# CreditExpiresUtc is only a time limit: it cannot show which credit pays for Duet's work.
#   config.json  {"Enabled":true,"CreditExpiresUtc":"2027-01-09T07:59:00Z","KeySha256":"<64 hex>","HoldMinutes":120,"ClaimMinutes":90,"MaxInvalid":3,"MaxOpen":6}
#   inbox\<commit>.json    Relay offers a change with a Ticket, its diff in diffs\<commit>.diff (git show, LF) and its SHA256.
#                          Only Relay writes here.
#   working\<commit>.json  Duet's claim: Commit, Ticket of the offer, its own ClaimTicket, ClaimedAt, ClaimedBy duet. A claim past
#                          ClaimMinutes ends and the offer gets a new Ticket, so an answer to the old claim can never count.
#   outbox\<commit>.json   Duet's verdict, signed with the private key that only Duet holds (outside this PC). For each answer
#                          Relay tries the release lock once; when it is busy every answer and claim waits for the next round.
#                          Under the lock it reads config.json and the key again, then checks the signature, that the claim is
#                          current and not past its deadline now, the diff and the state of the change, and applies it.
#   holds\<commit>.json    when the first offer for this state of the change was made, and bad answers. Never reset by an answer.
#   archive\               every answer and offer Relay is done with: applied, stale, invalid, withdrawn, given-up or expired.
# Relay never waits for Duet: Claude Code leaves at most MaxOpen offered changes alone, each for HoldMinutes from its first offer,
# then checks it as before. The first valid verdict wins; a later one is archived. docs\DUET_REVIEW.md is Duet's side.
# Needs RelayRelease.ps1 and RelayReview.ps1. Only Set-ReviewResult writes reviews.json, under the release lock.
$script:duetTime = 'yyyyMMddTHHmmssZ' # no dashes: ConvertFrom-Json of PowerShell 7 would turn the extended form into a date
function Get-DuetPaths($root) {
    $base = [IO.Path]::Combine($root,'.worker-state','duet')
    $paths = @{ Base=$base }
    foreach ($name in 'inbox','working','outbox','archive','diffs','holds') { $paths[$name] = [IO.Path]::Combine($base,$name) }
    $paths
}
function Format-DuetTime([DateTime]$at) { $at.ToUniversalTime().ToString($script:duetTime,[Globalization.CultureInfo]::InvariantCulture) }
function Get-DuetTime($value) {
    if ($null -eq $value -or "$value" -eq '') { return }
    if ($value -is [DateTime]) { if ($value.Kind -eq 'Unspecified') { return }; return $value.ToUniversalTime() }
    $styles = [Globalization.DateTimeStyles]'AdjustToUniversal,AssumeUniversal'
    $at = [DateTime]::MinValue
    if ([DateTime]::TryParseExact("$value",$script:duetTime,[Globalization.CultureInfo]::InvariantCulture,$styles,[ref]$at)) { return $at }
    if ("$value" -match '^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$' -and [DateTime]::TryParseExact("$value",'yyyy-MM-ddTHH:mm:ssZ',[Globalization.CultureInfo]::InvariantCulture,$styles,[ref]$at)) { return $at }
}
function Get-DuetNow { (Get-Date).ToUniversalTime() }
# The public half of Duet's key from the newest commit that changed it and is no longer pending, with its fingerprint.
# Nothing: no such key (never committed, deleted by a released commit, or every version still waits for its check).
function Get-DuetPublicKey($root) {
    $ErrorActionPreference = 'Continue'
    $batch = Get-PendingRelease $root
    $pending = @(if ($batch) { $batch.Items | Where-Object { $_ } | ForEach-Object { $_.Commit } })
    $commits = @(& git.exe -C $root log -n 20 --format=%H HEAD -- scripts/duet-public-key.xml 2>$null)
    if ($LASTEXITCODE) { return }
    foreach ($commit in $commits) {
        if ($commit -notmatch '^[a-f0-9]{40}$' -or $pending -contains $commit) { continue }
        $xml = ((& git.exe -C $root show "${commit}:scripts/duet-public-key.xml" 2>$null) -join '').Trim()
        if ($LASTEXITCODE -or $xml -notmatch '^<RSAKeyValue><Modulus>[A-Za-z0-9+/=]{340,}</Modulus><Exponent>[A-Za-z0-9+/=]{1,8}</Exponent></RSAKeyValue>$') { return }
        return [pscustomobject]@{ Xml=$xml; Sha256=(Get-DuetSha256Bytes (Get-DuetText $xml)); Commit=$commit }
    }
}
# State on, expired or off, with the reason. Only on lets Duet hold or record anything.
function Get-DuetConfig($root) {
    $off = { param($state,$why) [pscustomobject]@{ State=$state; Reason=$why; HoldMinutes=0; ClaimMinutes=90; MaxInvalid=3; MaxOpen=0; Expires=$null; Key=$null; Developer=$false; DevClaimHours=8; MaxClaimFiles=20; MaxDevTasks=1 } }
    $file = [IO.Path]::Combine($root,'.worker-state','duet','config.json')
    if (![IO.File]::Exists($file)) { return (& $off off 'no config.json') }
    $saved = [IO.File]::ReadAllText($file) | ConvertFrom-Json -ErrorAction Stop
    if ($null -ne $saved.Enabled -and $saved.Enabled -isnot [bool]) { throw 'Duet config: Enabled must be true or false' }
    if ($saved.Enabled -ne $true) { return (& $off off 'Enabled is not true') }
    $config = & $off on ''
    $defaults = @{ HoldMinutes=120; ClaimMinutes=90; MaxInvalid=3; MaxOpen=6 }
    foreach ($name in 'HoldMinutes','ClaimMinutes','MaxInvalid','MaxOpen') {
        $config.$name = $defaults[$name]
        if ($null -ne $saved.$name) {
            if ($saved.$name -isnot [int] -and $saved.$name -isnot [long]) { throw "Duet config: $name must be a whole number" }
            $value = [int]$saved.$name
            if ($value -lt 0 -or $value -gt 1440) { throw "Duet config: $name out of range" }
            $config.$name = $value
        }
    }
    if ($config.ClaimMinutes -lt 10) { throw 'Duet config: ClaimMinutes below 10' }
    if ($config.MaxInvalid -lt 1) { throw 'Duet config: MaxInvalid below 1' }
    if ($config.MaxOpen -gt 20) { throw 'Duet config: MaxOpen above 20' }
    # Duet as a developer too (RelayDuetWork.ps1): off unless Developer is the JSON boolean true.
    if ($null -ne $saved.Developer -and $saved.Developer -isnot [bool]) { throw 'Duet config: Developer must be true or false' }
    $config.Developer = $saved.Developer -eq $true
    foreach ($limit in @(@('DevClaimHours',1,48),@('MaxClaimFiles',1,50),@('MaxDevTasks',1,3))) {
        $name = $limit[0]
        if ($null -ne $saved.$name) {
            if ($saved.$name -isnot [int] -and $saved.$name -isnot [long]) { throw "Duet config: $name must be a whole number" }
            if ([int]$saved.$name -lt $limit[1] -or [int]$saved.$name -gt $limit[2]) { throw "Duet config: $name must be $($limit[1]) to $($limit[2])" }
            $config.$name = [int]$saved.$name
        }
    }
    $config.Expires = Get-DuetTime $saved.CreditExpiresUtc
    if (!$config.Expires) { throw 'Duet config: CreditExpiresUtc must be a UTC time like 2027-01-09T07:59:00Z' }
    if ((Get-DuetNow) -ge $config.Expires) { $config.State = 'expired'; $config.Reason = "the time limit ended at $(Format-DuetTime $config.Expires)"; return $config }
    if ("$($saved.KeySha256)" -cnotmatch '^[a-f0-9]{64}$') { return (& $off off 'config.json has no KeySha256 of the owner') }
    $key = Get-DuetPublicKey $root
    if (!$key) { return (& $off off 'no checked and released scripts/duet-public-key.xml') }
    if ($key.Sha256 -cne "$($saved.KeySha256)") { return (& $off off "the released key $($key.Sha256.Substring(0,12)) is not the owner's KeySha256") }
    $config.Key = $key.Xml
    $config
}
function Get-DuetSha256Bytes([byte[]]$bytes) {
    if ($null -eq $bytes) { $bytes = New-Object byte[] 0 } # an empty text
    $sha = [Security.Cryptography.SHA256]::Create()
    try { ([BitConverter]::ToString($sha.ComputeHash($bytes))).Replace('-','').ToLowerInvariant() } finally { $sha.Dispose() }
}
function Get-DuetText($text) { ,((New-Object Text.UTF8Encoding $false).GetBytes([string]$text)) }
# The change exactly as Relay shows it to a reviewer (Invoke-PendingReviews), as text with LF line ends.
function Get-DuetDiff($root,$commit) {
    $ErrorActionPreference = 'Continue'
    $lines = & git.exe -C $root show --no-color --format=short $commit -- . ':(exclude)docs/inventory/cp03-native-cumulative-source-manifest-*.json' 2>$null
    if ($LASTEXITCODE) { throw "Cannot read pending change $commit" }
    @($lines) -join "`n"
}
# What Duet signs: every field that decides the verdict, the text by its SHA256. docs\DUET_REVIEW.md has the same order.
function Get-DuetPayload($v) {
    (@('DU2',$v.Commit,$v.Ticket,$v.ClaimTicket,$v.ClaimedAt,$v.DiffSha256,$v.Reviewer,$v.Verdict,(Get-DuetSha256Bytes (Get-DuetText "$($v.Text)")),$v.ReviewedAt) | ForEach-Object { "$_" }) -join "`n"
}
function Test-DuetSignature($key,$v) {
    try {
        $rsa = New-Object Security.Cryptography.RSACryptoServiceProvider
        try {
            $rsa.FromXmlString($key)
            $rsa.VerifyData((Get-DuetText (Get-DuetPayload $v)),[Convert]::FromBase64String("$($v.Signature)"),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
        } finally { $rsa.Dispose() }
    } catch { $false }
}
function Read-DuetJson($path) {
    try { [IO.File]::ReadAllText($path) | ConvertFrom-Json -ErrorAction Stop } catch { $null }
}
# Creates the file only if it is not there yet: two writers can never both succeed.
function New-DuetFile($path,$text) {
    $tmp = "$path.$([guid]::NewGuid().ToString('N')).tmp"
    [IO.File]::WriteAllBytes($tmp,(Get-DuetText $text))
    try { [IO.File]::Move($tmp,$path) } catch { [IO.File]::Delete($tmp); throw }
}
function Set-DuetFile($path,$text) {
    $tmp = "$path.$([guid]::NewGuid().ToString('N')).tmp"
    [IO.File]::WriteAllBytes($tmp,(Get-DuetText $text))
    if ([IO.File]::Exists($path)) { [IO.File]::Replace($tmp,$path,[NullString]::Value) } else { [IO.File]::Move($tmp,$path) }
}
# What the check of an item depends on besides its diff. When it changes, an older offer or verdict is stale.
function Get-DuetStateHash($batch,$item) {
    Get-DuetSha256Bytes (Get-DuetText ((@($item.Commit,$item.Writer,$item.Note,$item.Fixes,$batch.Old) | ForEach-Object { "$_" }) -join "`n|`n"))
}
# A first check of a change Codex wrote, nobody has judged it, and it is no repair.
function Test-DuetCandidate($item) { [bool]($item -and $item.Writer -ceq 'codex' -and !$item.Approved -and !$item.Fault -and !$item.Fixes) }
function Find-DuetOffer($paths,$commit) {
    $file = [IO.Path]::Combine($paths.inbox,"$commit.json")
    if ([IO.File]::Exists($file)) { [pscustomobject]@{ File=$file; Offer=(Read-DuetJson $file) } }
}
function Find-DuetClaim($paths,$commit) {
    $file = [IO.Path]::Combine($paths.working,"$commit.json")
    if ([IO.File]::Exists($file)) { [pscustomobject]@{ File=$file; Claim=(Read-DuetJson $file) } }
}
function Get-DuetHold($paths,$commit) {
    $file = [IO.Path]::Combine($paths.holds,"$commit.json")
    if ([IO.File]::Exists($file)) { Read-DuetJson $file }
}
function Save-DuetHold($paths,$hold) { Set-DuetFile ([IO.Path]::Combine($paths.holds,"$($hold.Commit).json")) ($hold | ConvertTo-Json) }
function Add-DuetArchive($paths,$commit,$result,$reason,$offer,$verdict) {
    $record = [ordered]@{ Commit=$commit; Result=$result; Reason=$reason; At=(Format-DuetTime (Get-DuetNow)); Offer=$offer; Verdict=$verdict }
    $name = if ($commit -match '^[a-f0-9]{40}$') { $commit } else { 'unknown' }
    $stamp = (Get-DuetNow).ToString('yyyyMMddHHmmssfff')
    New-DuetFile ([IO.Path]::Combine($paths.archive,"$name-$stamp-$([guid]::NewGuid().ToString('N').Substring(0,6))-$result.json")) ($record | ConvertTo-Json -Depth 5)
}
# The offer of one commit leaves inbox or working for the archive. Answers are archived on their own and never take an offer with them.
function Remove-DuetOffer($paths,$commit,$result,$reason) {
    $found = Find-DuetOffer $paths $commit
    $claim = Find-DuetClaim $paths $commit
    if (!$found -and !$claim) { return }
    Add-DuetArchive $paths $commit $result $reason $(if ($found) { $found.Offer }) $(if ($claim) { $claim.Claim })
    if ($found) { [IO.File]::Delete($found.File) }
    if ($claim) { [IO.File]::Delete($claim.File) }
    [IO.File]::Delete([IO.Path]::Combine($paths.diffs,"$commit.diff"))
}
# True: Claude Code leaves this item to Duet for now. Never for a change of Claude, never after HoldMinutes from the first offer.
function Test-DuetHold($root,$item) {
    try {
        if (!(Test-DuetCandidate $item)) { return $false }
        $config = Get-DuetConfig $root
        if ($config.State -ne 'on' -or !$config.HoldMinutes) { return $false }
        $paths = Get-DuetPaths $root
        if (!(Find-DuetOffer $paths $item.Commit)) { return $false }
        $hold = Get-DuetHold $paths $item.Commit
        $first = if ($hold) { Get-DuetTime $hold.FirstOffered }
        if (!$hold -or $hold.GivenUp -or !$first) { return $false }
        return [bool]($first -gt (Get-DuetNow).AddMinutes(-$config.HoldMinutes))
    } catch { return $false }
}
# A bad answer counts against the commit. After MaxInvalid, Duet gives it up and Claude Code checks it.
function Add-DuetInvalid($paths,$commit,$config) {
    $hold = Get-DuetHold $paths $commit
    if (!$hold) { return }
    $hold.Invalid = 1 + [int]$hold.Invalid
    if ($hold.Invalid -ge $config.MaxInvalid) {
        $hold.GivenUp = $true
        Remove-DuetOffer $paths $commit 'given-up' "$($hold.Invalid) bad answers"
    }
    Save-DuetHold $paths $hold
}
# One answer from the outbox. Called under the release lock. Returns Line for the log, and Stop when Duet is no longer on:
# then this answer and all after it stay in the outbox untouched.
function Receive-DuetVerdict($root,$paths,$file) {
    $config = Get-DuetConfig $root
    if ($config.State -ne 'on') { return [pscustomobject]@{ Stop=$true; Line="answers not applied: Duet is $($config.State) ($($config.Reason))" } }
    $name = [IO.Path]::GetFileNameWithoutExtension($file)
    $v = Read-DuetJson $file
    $commit = if ($name -match '^[a-f0-9]{40}$') { $name } else { 'unknown' }
    $found = if ($commit -ne 'unknown') { Find-DuetOffer $paths $commit }
    $end = {
        param($result,$why)
        Add-DuetArchive $paths $commit $result $why $(if ($found) { $found.Offer }) $v
        [IO.File]::Delete($file)
        if ($result -eq 'invalid' -and $commit -ne 'unknown') { Add-DuetInvalid $paths $commit $config }
        [pscustomobject]@{ Stop=$false; Line="$result answer for $($commit.Substring(0,[Math]::Min(8,$commit.Length))): $why" }
    }
    if ($commit -eq 'unknown') { return (& $end invalid "file name $name is no commit") }
    if (!$v) { return (& $end invalid 'not valid JSON') }
    if ("$($v.Commit)" -cne $commit) { return (& $end invalid 'Commit does not match the file name') }
    if ("$($v.Reviewer)" -cne 'duet') { return (& $end invalid "Reviewer is '$($v.Reviewer)', not duet") }
    foreach ($field in 'Ticket','ClaimTicket') { if ("$($v.$field)" -notmatch '^[a-f0-9]{32}$') { return (& $end invalid "$field is no 32-digit hex") } }
    foreach ($field in 'ClaimedAt','ReviewedAt') { if ("$($v.$field)" -notmatch '^\d{8}T\d{6}Z$' -or !(Get-DuetTime $v.$field)) { return (& $end invalid "$field is no time like 20261228T021500Z") } }
    if (!(Test-DuetSignature $config.Key $v)) { return (& $end invalid 'the signature does not match the released key of Duet') }
    # From here on Duet itself wrote it. It counts only for the claim that is current now, inside its deadline.
    $held = Find-DuetClaim $paths $commit
    if (!$found -or !$found.Offer -or !$held -or !$held.Claim) { return (& $end stale 'no current claim: the check was given back or withdrawn') }
    $offer = $found.Offer; $claim = $held.Claim
    if ("$($offer.Ticket)" -cne "$($v.Ticket)" -or "$($claim.Ticket)" -cne "$($v.Ticket)" -or "$($claim.Commit)" -cne $commit -or
        "$($claim.ClaimTicket)" -cne "$($v.ClaimTicket)" -or "$($claim.ClaimedAt)" -cne "$($v.ClaimedAt)" -or "$($claim.ClaimedBy)" -cne 'duet') {
        return (& $end stale 'it answers another claim than the current one')
    }
    $offered = Get-DuetTime $offer.Offered; $claimed = Get-DuetTime $v.ClaimedAt; $reviewed = Get-DuetTime $v.ReviewedAt
    $deadline = $claimed.AddMinutes($config.ClaimMinutes); $now = Get-DuetNow
    if (!$offered -or $claimed -lt $offered.AddMinutes(-2) -or $reviewed -lt $claimed -or $reviewed -ge $deadline -or $reviewed -gt $now.AddMinutes(5)) {
        return (& $end stale 'outside the deadline of its claim')
    }
    # Strict: the claim has to be current at import too. At or past its deadline the answer is stale and the ticket rotates.
    if ($now -ge $deadline) { return (& $end stale 'the claim had run out when Relay read the answer') }
    if ("$($v.Verdict)" -cnotin @($offer.Words) -or "$($v.Verdict)" -cnotin 'APPROVE','REJECT') { return (& $end invalid "verdict '$($v.Verdict)' was not offered") }
    $text = "$($v.Text)".Trim()
    if (!$text) { return (& $end invalid 'no review text') }
    if ($text.Length -gt 8000) { $text = $text.Substring(0,8000) }
    if ("$($v.DiffSha256)" -cne "$($offer.DiffSha256)") { return (& $end invalid 'DiffSha256 does not match the offer') }
    $batch = Get-PendingRelease $root
    $item = $batch.Items | Where-Object { $_.Commit -eq $commit } | Select-Object -First 1
    if (!(Test-DuetCandidate $item)) { return (& $end stale 'the change is no longer waiting for its first check') }
    if ((Get-DuetStateHash $batch $item) -cne "$($offer.StateHash)") { return (& $end stale 'the notes of the change changed after the offer') }
    $now = Get-DuetSha256Bytes (Get-DuetText (Get-DuetDiff $root $commit))
    $diffFile = [IO.Path]::Combine($paths.diffs,"$commit.diff")
    if ($now -cne "$($offer.DiffSha256)" -or ![IO.File]::Exists($diffFile) -or (Get-DuetSha256Bytes ([IO.File]::ReadAllBytes($diffFile))) -cne $now) {
        return (& $end invalid 'the commit or its diff file differs from what was offered')
    }
    try { Set-ReviewResult $root $commit 'duet' "$($v.Verdict)" $text $commit }
    catch { return (& $end invalid "Set-ReviewResult refused it: $($_.Exception.Message)") }
    Add-DuetArchive $paths $commit applied "Set-ReviewResult by duet: $($v.Verdict)" $offer $v
    [IO.File]::Delete($file); [IO.File]::Delete($found.File); [IO.File]::Delete($held.File); [IO.File]::Delete($diffFile)
    [IO.File]::Delete([IO.Path]::Combine($paths.holds,"$commit.json"))
    [pscustomobject]@{ Stop=$false; Line="duet on ${commit}: $($v.Verdict)" }
}
# Called by Invoke-PendingReviews before Claude Code and Codex are asked. Returns lines for the log; nothing when nothing changed.
function Sync-DuetReviews($root) {
    $ErrorActionPreference = 'Stop'
    $config = Get-DuetConfig $root
    if ($config.State -eq 'off') { return }
    $paths = Get-DuetPaths $root
    foreach ($place in 'inbox','working','outbox','archive','diffs','holds') { [void][IO.Directory]::CreateDirectory($paths[$place]) }
    $said = @()
    $now = Get-DuetNow
    if ($config.State -eq 'expired') {
        # The credit is over: answers and offers go, holds end, and Claude Code checks everything as before.
        foreach ($file in [IO.Directory]::GetFiles($paths.outbox,'*.json')) {
            Add-DuetArchive $paths ([IO.Path]::GetFileNameWithoutExtension($file)) expired $config.Reason $null (Read-DuetJson $file); [IO.File]::Delete($file)
        }
        foreach ($place in 'inbox','working') {
            foreach ($file in [IO.Directory]::GetFiles($paths[$place],'*.json')) {
                $commit = [IO.Path]::GetFileNameWithoutExtension($file)
                if (![IO.File]::Exists($file)) { continue }
                Remove-DuetOffer $paths $commit expired $config.Reason
                $said += "offer $($commit.Substring(0,[Math]::Min(8,$commit.Length))) withdrawn: $($config.Reason)"
            }
        }
        foreach ($file in [IO.Directory]::GetFiles($paths.holds,'*.json')) { [IO.File]::Delete($file) }
        return $said
    }
    $before = @((Get-PendingRelease $root).Items | Where-Object { $_ } | ForEach-Object { $_.Commit })
    # 1. Answers, the oldest first. Each takes the release lock once, without waiting: when Relay's release work holds it,
    #    every answer and every claim stays as it is until the next round, and nothing else of this sync runs.
    $answers = @([IO.Directory]::GetFiles($paths.outbox,'*.json') | Sort-Object { [IO.File]::GetLastWriteTimeUtc($_) })
    for ($at = 0; $at -lt $answers.Count; $at++) {
        $file = $answers[$at]
        $guard = Open-ReleaseLock $root -Once
        if (!$guard) { $said += "the release lock is busy, $($answers.Count - $at) answers wait for the next round"; return $said }
        $result = $null
        try { $result = Receive-DuetVerdict $root $paths $file }
        catch { $said += "answer $([IO.Path]::GetFileName($file)) not read yet: $($_.Exception.Message)" }
        finally { $guard.Dispose() }
        if ($result) { $said += $result.Line; if ($result.Stop) { return $said } }
    }
    $batch = Get-PendingRelease $root
    $items = @(if ($batch) { $batch.Items | Where-Object { $_ } })
    $left = @($items | ForEach-Object { $_.Commit })
    $out = @($before | Where-Object { $left -notcontains $_ })
    if ($out.Count) { $said += "RELEASED up to $($out[-1]), $($out.Count) changes. It is installed when the game is closed." }
    # 2. Claims. One that belongs to no current offer goes. One past ClaimMinutes, or with a claim time that is missing or in
    #    the future, ends: the offer gets a new Ticket, so no answer to that claim can count any more.
    foreach ($file in [IO.Directory]::GetFiles($paths.working,'*.json')) {
        $commit = [IO.Path]::GetFileNameWithoutExtension($file)
        try {
            $claim = Read-DuetJson $file
            $found = if ($commit -match '^[a-f0-9]{40}$') { Find-DuetOffer $paths $commit }
            if (!$claim -or !$found -or !$found.Offer -or "$($claim.Commit)" -cne $commit -or "$($claim.Ticket)" -cne "$($found.Offer.Ticket)") {
                Add-DuetArchive $paths $commit stale 'a claim without a current offer' $(if ($found) { $found.Offer }) $claim
                [IO.File]::Delete($file); continue
            }
            $claimed = if ("$($claim.ClaimedAt)" -match '^\d{8}T\d{6}Z$') { Get-DuetTime $claim.ClaimedAt }
            if ($claimed -and $claimed -le $now.AddMinutes(5) -and $claimed -gt $now.AddMinutes(-$config.ClaimMinutes)) { continue }
            $back = [ordered]@{}
            foreach ($p in $found.Offer.PSObject.Properties) { $back[$p.Name] = $p.Value }
            $back.Ticket = [guid]::NewGuid().ToString('N'); $back.Offered = Format-DuetTime $now; $back.Cycle = 1 + [int]$found.Offer.Cycle
            Set-DuetFile $found.File ($back | ConvertTo-Json -Depth 4)
            Add-DuetArchive $paths $commit returned 'the claim ran out without an answer' $found.Offer $claim
            [IO.File]::Delete($file)
            $said += "the check of $($commit.Substring(0,8)) ran out, it is offered again"
        } catch { $said += "claim $commit not given back: $($_.Exception.Message)" }
    }
    # 3. Offers whose change was judged, released or changed, or whose diff file was touched, are withdrawn.
    foreach ($place in 'inbox') {
        foreach ($file in [IO.Directory]::GetFiles($paths[$place],'*.json')) {
            $commit = [IO.Path]::GetFileNameWithoutExtension($file)
            try {
                $offer = Read-DuetJson $file
                $item = $items | Where-Object { $_.Commit -eq $commit } | Select-Object -First 1
                $diffFile = [IO.Path]::Combine($paths.diffs,"$commit.diff")
                $why = if (!$offer) { 'unreadable offer' }
                    elseif (!(Test-DuetCandidate $item)) { 'the change is no longer waiting for its first check' }
                    elseif ((Get-DuetStateHash $batch $item) -cne "$($offer.StateHash)") { 'the notes of the change changed' }
                    elseif (![IO.File]::Exists($diffFile) -or (Get-DuetSha256Bytes ([IO.File]::ReadAllBytes($diffFile))) -cne "$($offer.DiffSha256)") { 'the diff file was changed or removed' }
                if ($why) { Remove-DuetOffer $paths $commit withdrawn $why; $said += "offer $($commit.Substring(0,[Math]::Min(8,$commit.Length))) withdrawn: $why" }
            } catch { $said += "offer $commit not checked: $($_.Exception.Message)" }
        }
    }
    # Holds of changes that are no longer pending go.
    foreach ($file in [IO.Directory]::GetFiles($paths.holds,'*.json')) {
        if ($left -notcontains [IO.Path]::GetFileNameWithoutExtension($file)) { [IO.File]::Delete($file) }
    }
    # 4. New offers, the oldest change first, while fewer than MaxOpen are open. Each state of a change is offered until Duet gives it up.
    $open = @([IO.Directory]::GetFiles($paths.inbox,'*.json')).Count
    $offered = 0
    foreach ($item in $items) {
        if ($open -ge $config.MaxOpen) { break }
        if (!(Test-DuetCandidate $item)) { continue }
        $id = $item.Commit
        if (Find-DuetOffer $paths $id) { continue }
        $state = Get-DuetStateHash $batch $item
        $hold = Get-DuetHold $paths $id
        if ($hold -and "$($hold.StateHash)" -ceq $state -and $hold.GivenUp) { continue }
        try {
            $bytes = Get-DuetText (Get-DuetDiff $root $id)
            $diffFile = [IO.Path]::Combine($paths.diffs,"$id.diff")
            [IO.File]::WriteAllBytes($diffFile,$bytes)
            $notes = @()
            $noteFile = "$root\.worker-state\gemini\$id.txt"
            if ([IO.File]::Exists($noteFile)) { $notes += [IO.File]::ReadAllText($noteFile) }
            if ($item.Note) { $notes += $item.Note }
            if ($batch.Old) { $notes += "An earlier check of many changes together named these faults. Look only at those that this change brought in:`n$($batch.Old)" }
            $offer = [ordered]@{
                Version=2; Commit=$id; Writer='codex'; Ticket=[guid]::NewGuid().ToString('N'); Offered=(Format-DuetTime $now); Cycle=1
                DiffPath=$diffFile; DiffSha256=(Get-DuetSha256Bytes $bytes); DiffBytes=$bytes.Length; StateHash=$state
                Words=@('APPROVE','REJECT'); Notes=($notes -join "`n"); Subject="$(& git.exe -C $root log -1 --format=%s $id 2>$null)"
            }
            # The hold starts at the first offer of this state and is never moved by a new cycle or a bad answer.
            if (!$hold -or "$($hold.StateHash)" -cne $state) { Save-DuetHold $paths ([ordered]@{ Commit=$id; StateHash=$state; FirstOffered=(Format-DuetTime $now); Invalid=0; GivenUp=$false }) }
            New-DuetFile ([IO.Path]::Combine($paths.inbox,"$id.json")) ($offer | ConvertTo-Json -Depth 4)
            $offered++; $open++
        } catch { $said += "$($id.Substring(0,8)) not offered: $($_.Exception.Message)" }
    }
    if ($offered) { $said += "$offered Codex changes offered for a check" }
    foreach ($file in [IO.Directory]::GetFiles($paths.archive,'*.json')) {
        if ([IO.File]::GetLastWriteTimeUtc($file) -lt $now.AddDays(-30)) { [IO.File]::Delete($file) }
    }
    $said
}
