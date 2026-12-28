# DU3: Claude Duet as first reviewer of Codex changes. Each scenario in a fresh throwaway repository with its own reviews.json and
# its own test key; no agent, build or live release path. a, c and d are written by Codex, b by Claude.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
. "$PSScriptRoot\Quota.ps1"
. "$PSScriptRoot\RelayRelease.ps1"
. "$PSScriptRoot\RelayReview.ps1"
. "$PSScriptRoot\RelayDuet.ps1"
. "$PSScriptRoot\Bot.ps1"
# Load only the review functions, without starting the driver or its watcher.
$tree = [Management.Automation.Language.Parser]::ParseFile("$PSScriptRoot\Relay.ps1",[ref]$null,[ref]$null)
foreach ($node in $tree.EndBlock.Statements) {
    if ($node -is [Management.Automation.Language.FunctionDefinitionAst] -and
        $node.Name -in 'Get-Other','Get-LastLine','Invoke-Locked','Sync-ReviewRepairs','Invoke-TakeOut','Invoke-PendingReviews') {
        . ([scriptblock]::Create($node.Extent.Text))
    }
}
if ($IsLinux -or $IsMacOS) { function git.exe { & git @args } } # only for a logic run outside Windows
$log = @(); $asked = @(); $claudeFive = 10; $passed = 0
function Say($text) { $script:log += "$text" }
function Get-Reserve { }
function Get-GeminiRoom { $false }
function Get-Room { New-Usage claude $claudeFive $null 20 $null ''; New-Usage codex 100 $null 100 $null '' }
function Get-Foreign { }
function Save-Tracker { }
function Ask($agent,$prompt) { $script:asked += "$agent $([regex]::Match($prompt,'[a-f0-9]{40}').Value.Substring(0,8))"; [pscustomobject]@{ Ok=$true; Text="fine`nAPPROVE"; Why='' } }
function Expect($ok,$what) { if (!$ok) { throw "DU3 [$script:scenario] $what. $($script:log -join ' / ')" } }
$parent = Join-Path (Split-Path -Parent $PSScriptRoot) '.worker-state'
$keys = New-Object Security.Cryptography.RSACryptoServiceProvider 3072
$otherKey = New-Object Security.Cryptography.RSACryptoServiceProvider 2048
$newKey = New-Object Security.Cryptography.RSACryptoServiceProvider 3072
function Get-KeySha($rsa) { Get-DuetSha256Bytes (Get-DuetText $rsa.ToXmlString($false).Trim()) }
$pin = Get-KeySha $keys
$realNow = ${function:Get-DuetNow}
function Invoke-FixtureGit { $out = & git.exe -C $script:fixture -c core.safecrlf=false @args; if ($LASTEXITCODE) { throw "Fixture git $args failed" }; $out }
function Add-Commit($name,$writer) {
    [IO.File]::WriteAllText([IO.Path]::Combine($script:fixture,"$name.txt"),"$name by $writer`n")
    $null = Invoke-FixtureGit add "$name.txt"
    $null = Invoke-FixtureGit commit -q -m "$name" -m "Team: driver=relay write=$writer review=pending"
    "$(Invoke-FixtureGit rev-parse HEAD)".Trim()
}
# A fresh fixture: the committed test key, then a codex, b claude, c codex, d codex, all pending; a has a tested build.
function New-Fixture($config = '{"Enabled":true,"CreditExpiresUtc":"2099-01-01T00:00:00Z","HoldMinutes":120,"ClaimMinutes":90,"MaxInvalid":3,"MaxOpen":6}') {
    $script:fixture = Join-Path $parent ('duet-' + [guid]::NewGuid().ToString('N'))
    $script:dir = "$script:fixture\.worker-state"
    $script:paths = Get-DuetPaths $script:fixture
    [void][IO.Directory]::CreateDirectory([IO.Path]::Combine($script:fixture,'scripts')); [void][IO.Directory]::CreateDirectory($script:dir)
    [void][IO.Directory]::CreateDirectory($script:paths.Base)
    $null = Invoke-FixtureGit init -q
    $null = Invoke-FixtureGit config user.email 'fixture@example.invalid'
    $null = Invoke-FixtureGit config user.name 'fixture'
    [IO.File]::WriteAllText([IO.Path]::Combine($script:fixture,'scripts','duet-public-key.xml'),$keys.ToXmlString($false) + "`n")
    $null = Invoke-FixtureGit add 'scripts/duet-public-key.xml'
    $null = Invoke-FixtureGit commit -q -m 'key'
    $script:a = Add-Commit a codex; $script:b = Add-Commit b claude; $script:c = Add-Commit c codex; $script:d = Add-Commit d codex
    [void][IO.Directory]::CreateDirectory("$script:dir\release-$script:a")
    [IO.File]::WriteAllText("$script:dir\release-$script:a\pins.json",'{"x":"1"}')
    $pins = Get-ReleaseHash "$script:dir\release-$script:a\pins.json"
    Set-Pile @((New-ReviewItem $script:a codex $pins), (New-ReviewItem $script:b claude $null), (New-ReviewItem $script:c codex $null), (New-ReviewItem $script:d codex $null))
    if ($config) { Set-Config $config }
    $script:repo = $script:fixture; $script:state = $script:dir; $script:list = "$script:dir\units.txt"; $script:reviewAttempts = @{}
    [IO.File]::WriteAllText($script:list,"later`r`n")
    $script:log = @(); $script:asked = @(); $script:waitingTold = $null; $script:claudeFive = 10
}
function Remove-Fixture {
    if ($script:fixture -and (Split-Path $script:fixture -Leaf) -match '^duet-[a-f0-9]{32}$' -and (Split-Path $script:fixture -Parent) -eq $parent -and (Test-Path -LiteralPath $script:fixture)) {
        Remove-Item -LiteralPath $script:fixture -Recurse -Force
    }
}
function Set-Pile($items) { Write-PendingRelease $script:fixture $items $null }
function Get-Pending($id) { (Get-PendingRelease $script:fixture).Items | Where-Object { $_.Commit -eq $id } | Select-Object -First 1 }
function Get-Offer($id) { (Find-DuetOffer $script:paths $id).Offer }
function Get-Claim($id) { (Find-DuetClaim $script:paths $id).Claim }
function Get-Archived($id,$result) { @([IO.Directory]::GetFiles($script:paths.archive,"$id-*-$result.json")).Count }
# The owner's fingerprint goes in unless the scenario gives its own or asks for the text as it is.
function Set-Config($text,[switch]$Raw) {
    if (!$Raw -and $text -match '^\{' -and $text -notmatch 'KeySha256') { $text = $text -replace '^\{', "{`"KeySha256`":`"$script:pin`"," }
    [IO.File]::WriteAllText([IO.Path]::Combine($script:paths.Base,'config.json'),$text)
}
# A clock of the test's own, to hit a deadline exactly. Restore-Clock gives back the real one.
function Set-Clock([DateTime]$at) { $script:fakeNow = $at.ToUniversalTime(); Set-Item function:script:Get-DuetNow { $script:fakeNow } }
function Restore-Clock { Set-Item function:script:Get-DuetNow $script:realNow }
function Set-HoldStart($id,$minutesAgo) {
    $hold = Get-DuetHold $script:paths $id; $hold.FirstOffered = Format-DuetTime ((Get-Date).AddMinutes(-$minutesAgo)); Save-DuetHold $script:paths $hold
}
# What Duet does on its side, as duet_sign.py does it: a claim file, then a signed answer as .tmp renamed to .json.
function Invoke-Claim($id,$minutesAgo = 0,$at) {
    $offer = Get-Offer $id
    if (!$at) { $at = (Get-Date).AddMinutes(-$minutesAgo) }
    $claim = [ordered]@{ Commit=$id; Ticket=$offer.Ticket; ClaimTicket=[guid]::NewGuid().ToString('N'); ClaimedAt=(Format-DuetTime $at); ClaimedBy='duet' }
    [IO.File]::WriteAllText([IO.Path]::Combine($script:paths.working,"$id.json"),($claim | ConvertTo-Json))
    [pscustomobject]$claim
}
function New-Answer($id,$verdict,$change = @{},$key = $keys,$claim = (Get-Claim $id),$offer = (Get-Offer $id)) {
    $v = [ordered]@{ Version=2; Commit=$id; Ticket=$offer.Ticket; ClaimTicket=$claim.ClaimTicket; ClaimedAt=$claim.ClaimedAt; DiffSha256=$offer.DiffSha256
        Reviewer='duet'; Verdict=$verdict; Text="Review of $id`n$verdict"; ReviewedAt=(Format-DuetTime (Get-Date)) }
    foreach ($k in $change.Keys) { if ($k -ne 'After') { $v[$k] = $change[$k] } }
    $v.Signature = [Convert]::ToBase64String($key.SignData((Get-DuetText (Get-DuetPayload ([pscustomobject]$v))),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1))
    if ($change.After) { foreach ($k in $change.After.Keys) { $v[$k] = $change.After[$k] } } # changed after signing
    $v
}
function Send-Answer($v) {
    $file = [IO.Path]::Combine($script:paths.outbox,"$($v.Commit).json")
    [IO.File]::WriteAllText("$file.tmp",($v | ConvertTo-Json)); [IO.File]::Move("$file.tmp",$file)
}
function Assert-Unsettled($id) { $i = Get-Pending $id; Expect ($i -and !$i.Approved -and !$i.Fault -and !$i.Fix -and !$i.Judged) "$($id.Substring(0,8)) was settled or judged" }
function Invoke-Scenario($name,[scriptblock]$body) {
    $script:scenario = $name
    try { New-Fixture; & $body; $script:passed++ }
    catch { if ("$_" -like 'DU3 *') { throw }; throw "DU3 [$name] $_ at $($_.InvocationInfo.ScriptName):$($_.InvocationInfo.ScriptLineNumber). $($script:log -join ' / ')" }
    finally { Restore-Clock; Remove-Fixture }
}
try {
    Invoke-Scenario 'off' {
        [IO.File]::Delete([IO.Path]::Combine($paths.Base,'config.json'))
        Expect (!(Sync-DuetReviews $fixture) -and ![IO.Directory]::Exists($paths.inbox)) 'works without config.json'
        Set-Config '{"Enabled":false,"CreditExpiresUtc":"2099-01-01T00:00:00Z"}'
        Expect (!(Sync-DuetReviews $fixture) -and !(Test-DuetHold $fixture (Get-Pending $a))) 'works with Enabled false'
        # Enabled has to be the JSON boolean true: the string "true" and the number 1 are refused.
        foreach ($wrong in '"true"','1','"yes"') {
            Set-Config "{`"Enabled`":$wrong,`"CreditExpiresUtc`":`"2099-01-01T00:00:00Z`"}"
            $refused = $false; try { $null = Get-DuetConfig $fixture } catch { $refused = $_.Exception.Message -like '*Enabled must be true or false*' }
            Expect ($refused -and !(Test-DuetHold $fixture (Get-Pending $a))) "Enabled $wrong switched it on"
        }
        Set-Config '{"Enabled":true,"CreditExpiresUtc":"2099-01-01T00:00:00Z","MaxOpen":"6"}'
        $refused = $false; try { $null = Get-DuetConfig $fixture } catch { $refused = $_.Exception.Message -like '*whole number*' }
        Expect $refused 'took a number as text'
        Set-Config '{"Enabled":true}'
        $missing = $false; try { $null = Get-DuetConfig $fixture } catch { $missing = $_.Exception.Message -like '*CreditExpiresUtc*' }
        Expect $missing 'runs without CreditExpiresUtc'
        Set-Config '{"Enabled":true,"CreditExpiresUtc":"2099-01-01T00:00:00Z"}' -Raw
        Expect ((Get-DuetConfig $fixture).State -eq 'off' -and !(Sync-DuetReviews $fixture)) 'runs without the owner fingerprint'
        Set-Config "{`"Enabled`":true,`"CreditExpiresUtc`":`"2099-01-01T00:00:00Z`",`"KeySha256`":`"$('0'*64)`"}" -Raw
        Expect ((Get-DuetConfig $fixture).State -eq 'off') 'runs with a fingerprint of another key'
        # An uncommitted key file counts for nothing.
        $null = Invoke-FixtureGit rm -q 'scripts/duet-public-key.xml'; $null = Invoke-FixtureGit commit -q -m 'no key'
        [void][IO.Directory]::CreateDirectory([IO.Path]::Combine($fixture,'scripts'))
        [IO.File]::WriteAllText([IO.Path]::Combine($fixture,'scripts','duet-public-key.xml'),$keys.ToXmlString($false))
        Set-Config '{"Enabled":true,"CreditExpiresUtc":"2099-01-01T00:00:00Z"}'
        Expect ((Get-DuetConfig $fixture).State -eq 'off' -and !(Sync-DuetReviews $fixture)) 'uses a key that a released commit deleted'
    }
    # Codex review DU2, finding 5: a key change counts only after its own check and release, and with the owner's fingerprint.
    Invoke-Scenario 'key change needs its own check' {
        [IO.File]::WriteAllText([IO.Path]::Combine($fixture,'scripts','duet-public-key.xml'),$newKey.ToXmlString($false) + "`n")
        $null = Invoke-FixtureGit add 'scripts/duet-public-key.xml'
        $null = Invoke-FixtureGit commit -q -m 'new key' -m 'Team: driver=relay write=codex review=pending'
        $k2 = "$(Invoke-FixtureGit rev-parse HEAD)".Trim()
        Set-Pile (@((Get-PendingRelease $fixture).Items) + @(New-ReviewItem $k2 codex $null))
        Set-Config "{`"Enabled`":true,`"CreditExpiresUtc`":`"2099-01-01T00:00:00Z`",`"KeySha256`":`"$(Get-KeySha $newKey)`"}"
        Expect ((Get-DuetConfig $fixture).State -eq 'off') 'a key change that waits for its check switched Duet on'
        Set-Config '{"Enabled":true,"CreditExpiresUtc":"2099-01-01T00:00:00Z"}'
        Expect ((Get-DuetConfig $fixture).State -eq 'on') 'the checked key stopped working'
        $null = Sync-DuetReviews $fixture
        $null = Invoke-Claim $a; $null = Invoke-Claim $c
        Send-Answer (New-Answer $a APPROVE @{} $newKey); Send-Answer (New-Answer $c APPROVE)
        $null = Sync-DuetReviews $fixture
        Expect (!(Get-Pending $a).Approved -and (Get-Archived $a invalid) -eq 1 -and (Get-Pending $c).Approved -eq 'duet') 'the pending key signed an answer'
        # Released: the new key needs the owner's new fingerprint, and then the old key is done.
        Set-Pile @((Get-PendingRelease $fixture).Items | Where-Object { $_.Commit -ne $k2 })
        Expect ((Get-DuetConfig $fixture).State -eq 'off') 'the old fingerprint accepted a new released key'
        Set-Config "{`"Enabled`":true,`"CreditExpiresUtc`":`"2099-01-01T00:00:00Z`",`"KeySha256`":`"$(Get-KeySha $newKey)`"}"
        Expect ((Get-DuetConfig $fixture).State -eq 'on') 'the released key with its fingerprint did not work'
        $null = Invoke-Claim $d
        Send-Answer (New-Answer $d APPROVE)
        $null = Sync-DuetReviews $fixture
        Send-Answer (New-Answer $a APPROVE @{} $newKey)
        $null = Sync-DuetReviews $fixture
        Expect (!(Get-Pending $d).Approved -and (Get-Archived $d invalid) -eq 1 -and (Get-Archived $a applied) -eq 1) 'the old key still counts or the new one does not'
    }
    Invoke-Scenario 'offers' {
        $said = @(Sync-DuetReviews $fixture)
        Expect (($said -join '|') -match '3 Codex changes offered') "offered wrong: $said"
        Expect ((Get-Offer $a) -and !(Get-Offer $b) -and (Get-Offer $c) -and (Get-Offer $d)) 'offered a change of Claude or left out one of Codex'
        $offer = Get-Offer $a
        Expect ($offer.DiffSha256 -eq (Get-DuetSha256Bytes ([IO.File]::ReadAllBytes($offer.DiffPath))) -and $offer.DiffSha256 -eq (Get-DuetSha256Bytes (Get-DuetText (Get-DuetDiff $fixture $a)))) 'diff SHA256 does not match'
        Expect ((@($offer.Words) -join ',') -eq 'APPROVE,REJECT') 'offers FIXED'
        $ticket = $offer.Ticket
        Expect (!(Sync-DuetReviews $fixture) -and (Get-Offer $a).Ticket -eq $ticket) 'offered a change twice'
        Expect ((Test-DuetHold $fixture (Get-Pending $a)) -and !(Test-DuetHold $fixture (Get-Pending $b))) 'wrong hold'
        # A repair stays with Claude Code and Codex.
        $e = Add-Commit e codex
        $pile = @((Get-PendingRelease $fixture).Items); $pile[1].Fault = 'broken'; $pile[1].FaultBy = 'codex'
        $repair = New-ReviewItem $e codex $null; $repair.Fixes = $b; $pile[1].Fix = $e
        Set-Pile ($pile + @($repair))
        $null = Sync-DuetReviews $fixture
        Expect (!(Get-Offer $e)) 'offered a repair'
        $refused = $false; try { Set-ReviewResult $fixture $e duet APPROVE 'ok' $e } catch { $refused = $_.Exception.Message -like 'Duet only*' }
        Expect $refused 'Set-ReviewResult let Duet judge a repair'
    }
    Invoke-Scenario 'MaxOpen bounds the holds' {
        Set-Config '{"Enabled":true,"CreditExpiresUtc":"2099-01-01T00:00:00Z","MaxOpen":1}'
        $null = Sync-DuetReviews $fixture
        Expect ((Get-Offer $a) -and !(Get-Offer $c) -and !(Get-Offer $d)) 'offered more than MaxOpen'
        Invoke-PendingReviews
        Expect (($asked -join ',') -eq "claude $($c.Substring(0,8)),claude $($d.Substring(0,8))") "Claude Code did not check what is not offered: $asked"
        Assert-Unsettled $a
    }
    Invoke-Scenario 'valid approval and refusal' {
        $null = Sync-DuetReviews $fixture
        $null = Invoke-Claim $a; $null = Invoke-Claim $c
        Send-Answer (New-Answer $a APPROVE); Send-Answer (New-Answer $c REJECT)
        $said = @(Sync-DuetReviews $fixture)
        Expect (($said -join '|') -match "duet on ${a}: APPROVE" -and ($said -join '|') -match "RELEASED up to $a") "did not apply the approval: $said"
        Expect (!(Get-Pending $a) -and [IO.File]::ReadAllText("$dir\release.txt") -eq $a) 'did not release the approved change'
        Expect ((Get-Pending $c).Fault -match "Review of $c" -and (Get-Pending $c).FaultBy -eq 'duet' -and !(Get-Pending $c).Fix) 'did not record the refusal with its reviewer'
        Expect ((Get-Archived $a applied) -eq 1 -and !(Get-Offer $a) -and !(Get-Claim $a) -and ![IO.File]::Exists([IO.Path]::Combine($paths.diffs,"$a.diff"))) 'left the offer behind'
        $refused = $false; try { Set-ReviewResult $fixture $b duet APPROVE 'ok' $d } catch { $refused = $_.Exception.Message -like 'Duet checks only*' }
        Expect $refused 'Set-ReviewResult let Duet approve a change of Claude'
    }
    # Codex review DU1, row 1.
    Invoke-Scenario 'expired claim, answer after the sync' {
        $null = Sync-DuetReviews $fixture
        $old = Invoke-Claim $c 100
        $oldOffer = Get-Offer $c
        $said = @(Sync-DuetReviews $fixture)
        $new = Get-Offer $c
        Expect ($new -and $new.Ticket -ne $oldOffer.Ticket -and !(Get-Claim $c) -and ($said -join '|') -match 'ran out') "did not end the claim with a new ticket: $said"
        Send-Answer (New-Answer $c APPROVE @{ ReviewedAt=(Format-DuetTime (Get-Date)) } $keys $old $oldOffer)
        $null = Sync-DuetReviews $fixture
        Assert-Unsettled $c
        Expect ((Get-Offer $c).Ticket -eq $new.Ticket -and (Get-Archived $c stale) -eq 1) 'lost the new offer or kept the old answer'
    }
    Invoke-Scenario 'expired claim, answer before the sync' {
        $null = Sync-DuetReviews $fixture
        $null = Invoke-Claim $c 100
        $ticket = (Get-Offer $c).Ticket
        Send-Answer (New-Answer $c APPROVE)
        $null = Sync-DuetReviews $fixture
        Assert-Unsettled $c
        Expect ((Get-Archived $c stale) -eq 1 -and (Get-Offer $c) -and (Get-Offer $c).Ticket -ne $ticket) 'accepted an answer past its claim'
    }
    Invoke-Scenario 'claim deadline' {
        $null = Sync-DuetReviews $fixture
        # An old offer: the claim fits it, but the answer comes after the claim ran out.
        foreach ($id in $c,$d) {
            $offer = Get-Offer $id; $offer.Offered = Format-DuetTime ((Get-Date).AddMinutes(-200))
            [IO.File]::WriteAllText((Find-DuetOffer $paths $id).File,($offer | ConvertTo-Json -Depth 4))
        }
        $null = Invoke-Claim $c 100
        Send-Answer (New-Answer $c APPROVE)
        # An answer given inside its claim but read only after the claim ran out is stale too (strict current claim).
        $null = Invoke-Claim $d 100
        Send-Answer (New-Answer $d APPROVE @{ ReviewedAt=(Format-DuetTime ((Get-Date).AddMinutes(-20))) })
        # And an answer with no claim at all never counts.
        Send-Answer (New-Answer $a APPROVE @{} $keys ([pscustomobject]@{ ClaimTicket=('4'*32); ClaimedAt=(Format-DuetTime (Get-Date)) }))
        $null = Sync-DuetReviews $fixture
        Assert-Unsettled $c; Assert-Unsettled $a
        Expect ((Get-Archived $c stale) -eq 1 -and (Get-Archived $a stale) -eq 1 -and (Get-Archived $d stale) -eq 1) 'wrong claim deadline'
        Assert-Unsettled $d
        Expect ((Get-Offer $a) -and (Get-Offer $c) -and (Get-Offer $d)) 'an answer outside its claim removed the offer'
    }
    # Codex review DU2, finding 3: just before, exactly at and just after ClaimMinutes=90, and no claim at all.
    Invoke-Scenario 'strict deadline at 90 minutes' {
        $e = Add-Commit e codex; $f = Add-Commit f codex
        Set-Pile (@((Get-PendingRelease $fixture).Items) + @(New-ReviewItem $e codex $null) + @(New-ReviewItem $f codex $null))
        $null = Sync-DuetReviews $fixture
        $first = (Get-DuetHold $paths $d).FirstOffered
        # From here the clock of the test: T is 100 minutes after the offers, on a whole second.
        $t = (Get-Date).ToUniversalTime().AddMinutes(100)
        $t = $t.AddTicks(-($t.Ticks % [TimeSpan]::TicksPerSecond))
        $null = Invoke-Claim $a -at $t.AddMinutes(-89).AddSeconds(-59)
        $null = Invoke-Claim $c -at $t.AddMinutes(-90)
        $null = Invoke-Claim $d -at $t.AddMinutes(-91)
        foreach ($id in $a,$c,$d) {
            $claim = Get-Claim $id
            Send-Answer (New-Answer $id APPROVE @{ ReviewedAt=(Format-DuetTime ((Get-DuetTime $claim.ClaimedAt).AddMinutes(10))) })
        }
        # Read before the deadline, but its ReviewedAt lies after it: stale too.
        $null = Invoke-Claim $f -at $t.AddMinutes(-88)
        Send-Answer (New-Answer $f APPROVE @{ ReviewedAt=(Format-DuetTime $t.AddMinutes(2)) })
        Send-Answer (New-Answer $e APPROVE @{ ReviewedAt=(Format-DuetTime $t.AddMinutes(-80)) } $keys ([pscustomobject]@{ ClaimTicket=('5'*32); ClaimedAt=(Format-DuetTime $t.AddMinutes(-85)) }))
        $tickets = @{}; foreach ($id in $c,$d) { $tickets[$id] = (Get-Offer $id).Ticket }
        Set-Clock $t
        $null = Sync-DuetReviews $fixture
        Expect ($null -eq (Get-Pending $a) -and (Get-Archived $a applied) -eq 1) 'refused an answer one second before the deadline'
        foreach ($id in $c,$d,$e,$f) { Assert-Unsettled $id; Expect ((Get-Archived $id stale) -eq 1) "$($id.Substring(0,8)) was not archived as stale" }
        foreach ($id in $c,$d) { Expect ((Get-Offer $id).Ticket -ne $tickets[$id] -and !(Get-Claim $id)) 'the ticket did not rotate after the deadline' }
        Expect ((Get-DuetHold $paths $d).FirstOffered -eq $first) 'the deadline moved the hold'
    }
    # Codex review DU2, finding 1: the importer never waits for the release lock and loses nothing while it is taken.
    Invoke-Scenario 'release lock busy' {
        $null = Sync-DuetReviews $fixture
        $null = Invoke-Claim $a; $null = Invoke-Claim $c
        Send-Answer (New-Answer $a APPROVE); Send-Answer (New-Answer $c REJECT)
        $null = Invoke-Claim $d 100
        $held = Open-ReleaseLock $fixture
        try {
            $clock = [Diagnostics.Stopwatch]::StartNew()
            $said = @(Sync-DuetReviews $fixture)
            $clock.Stop()
            Expect ($clock.Elapsed.TotalSeconds -lt 10 -and ($said -join '|') -match 'release lock is busy, 2 answers wait') "waited for the lock or did not say so: $said"
            Expect (@([IO.Directory]::GetFiles($paths.outbox,'*.json')).Count -eq 2 -and (Get-Claim $a) -and (Get-Claim $c) -and (Get-Claim $d)) 'lost an answer or a claim while the lock was busy'
            Expect (!(Get-Pending $a).Approved -and !(Get-Pending $c).Fault) 'applied something without the lock'
        } finally { $held.Dispose() }
        $said = @(Sync-DuetReviews $fixture)
        Expect ((Get-Pending $a) -eq $null -and (Get-Pending $c).FaultBy -eq 'duet') "did not import after the lock came free: $said"
        $null = Sync-DuetReviews $fixture
        Expect ((Get-Archived $a applied) -eq 1 -and (Get-Archived $c applied) -eq 1 -and @([IO.Directory]::GetFiles($paths.outbox,'*.json')).Count -eq 0) 'imported twice'
        $guard = Open-ReleaseLock $fixture -Once
        Expect ($guard) 'left the release lock taken'
        $guard.Dispose()
    }
    # Codex review DU2, finding 2: switched off or expired between the start of the sync and the lock: nothing is applied.
    Invoke-Scenario 'config changes at the lock' {
        $null = Sync-DuetReviews $fixture
        $null = Invoke-Claim $a; $null = Invoke-Claim $c
        Send-Answer (New-Answer $a APPROVE); Send-Answer (New-Answer $c APPROVE)
        $original = ${function:Open-ReleaseLock}
        $script:lockConfig = '{"Enabled":false,"CreditExpiresUtc":"2099-01-01T00:00:00Z"}'
        Set-Item function:script:Open-ReleaseLock { param($root,[switch]$Once) Set-Config $script:lockConfig; & $script:originalLock $root -Once:$Once }
        $script:originalLock = $original
        try {
            $said = @(Sync-DuetReviews $fixture)
            Expect (!(Get-Pending $a).Approved -and !(Get-Pending $c).Approved -and @([IO.Directory]::GetFiles($paths.outbox,'*.json')).Count -eq 2 -and ($said -join '|') -match 'not applied: Duet is off') "applied while switched off: $said"
            Set-Config '{"Enabled":true,"CreditExpiresUtc":"2099-01-01T00:00:00Z"}'
            $script:lockConfig = "{`"Enabled`":true,`"CreditExpiresUtc`":`"$((Get-Date).ToUniversalTime().AddSeconds(-1).ToString('yyyy-MM-ddTHH:mm:ssZ'))`"}"
            $said = @(Sync-DuetReviews $fixture)
            Expect (!(Get-Pending $a).Approved -and !(Get-Pending $c).Approved -and ($said -join '|') -match 'not applied: Duet is expired') "applied after the time limit: $said"
            $script:lockConfig = "{`"Enabled`":true,`"CreditExpiresUtc`":`"2099-01-01T00:00:00Z`",`"KeySha256`":`"$(Get-KeySha $newKey)`"}"
            Set-Config '{"Enabled":true,"CreditExpiresUtc":"2099-01-01T00:00:00Z"}'
            $said = @(Sync-DuetReviews $fixture)
            Expect (!(Get-Pending $a).Approved -and ($said -join '|') -match 'not applied: Duet is off') "applied with a key the owner no longer trusts: $said"
        } finally { Set-Item function:script:Open-ReleaseLock $original }
        Set-Config '{"Enabled":true,"CreditExpiresUtc":"2099-01-01T00:00:00Z"}'
        $null = Sync-DuetReviews $fixture
        Expect ((Get-Pending $a) -eq $null -and (Get-Pending $c).Approved -eq 'duet') 'the kept answers were not applied once Duet was on again'
    }
    # Requested with DU2's review: answers that wait while Relay is stopped are read once by the next run.
    Invoke-Scenario 'stopped Relay picks up queued answers' {
        $null = Sync-DuetReviews $fixture
        $null = Invoke-Claim $a; $null = Invoke-Claim $c; $null = Invoke-Claim $d 100
        Send-Answer (New-Answer $a APPROVE); Send-Answer (New-Answer $c REJECT)
        Send-Answer (New-Answer $d APPROVE @{ ReviewedAt=(Format-DuetTime (Get-Date).AddMinutes(-95)) })
        # A new run: the scripts are loaded again, as Relay.cmd does at its start.
        . "$PSScriptRoot\RelayReview.ps1"; . "$PSScriptRoot\RelayDuet.ps1"
        $said = @(Sync-DuetReviews $fixture)
        Expect ((Get-Pending $a) -eq $null -and (Get-Pending $c).FaultBy -eq 'duet') "the next run did not import: $said"
        Assert-Unsettled $d
        . "$PSScriptRoot\RelayReview.ps1"; . "$PSScriptRoot\RelayDuet.ps1"
        foreach ($round in 1,2) { $null = Sync-DuetReviews $fixture }
        Expect ((Get-Archived $a applied) -eq 1 -and (Get-Archived $c applied) -eq 1 -and (Get-Archived $d stale) -eq 1 -and @([IO.Directory]::GetFiles($paths.outbox,'*.json')).Count -eq 0) 'an answer was read twice'
        Expect ((Get-Pending $c).Fault -match "Review of $c" -and (@((Get-PendingRelease $fixture).Items | Where-Object { $_.Commit -eq $c })).Count -eq 1) 'the refusal was recorded twice'
        Expect ((Get-Offer $d) -and !(Get-Claim $d)) 'the stale claim kept its ticket'
    }
    # Codex review DU1, row 2: no settlement from an ambiguous revision.
    Invoke-Scenario 'FIXED after a younger change' {
        $null = Sync-DuetReviews $fixture
        $null = Invoke-Claim $a
        $e = Add-Commit e codex
        Set-Pile (@((Get-PendingRelease $fixture).Items) + @(New-ReviewItem $e codex $null))
        Send-Answer (New-Answer $a FIXED)
        $null = Sync-DuetReviews $fixture
        Assert-Unsettled $a
        Expect ((Get-Archived $a invalid) -eq 1 -and (Get-Claim $a)) 'accepted FIXED or dropped the current claim'
        $refused = $false; try { Set-ReviewResult $fixture $a duet FIXED 'gone' $e } catch { $refused = $_.Exception.Message -like 'Duet only*' }
        Expect ($refused -and !(Get-Pending $a).Judged -and !(Get-Pending $a).Fix) 'Set-ReviewResult took FIXED from Duet'
    }
    # Codex review DU1, row 3: the rollback after rows 1 and 2 leaves nothing settled.
    Invoke-Scenario 'rollback after the two outcomes' {
        $null = Sync-DuetReviews $fixture
        $old = Invoke-Claim $c 100; $oldOffer = Get-Offer $c
        $null = Sync-DuetReviews $fixture
        Send-Answer (New-Answer $c APPROVE @{} $keys $old $oldOffer)
        $null = Invoke-Claim $a
        Send-Answer (New-Answer $a FIXED)
        $null = Sync-DuetReviews $fixture
        $out = & "$PSScriptRoot\Undo-DuetReviews.ps1" -Repo $fixture
        Expect ($out -match 'approvals=0 faults=0 settled=0 written=0 REVERT=ok') "rollback found something to undo: $out"
        foreach ($id in $a,$c,$d) { Assert-Unsettled $id }
        Expect (![IO.File]::Exists("$dir\release.txt")) 'released something'
    }
    # Codex review DU1, row 4.
    Invoke-Scenario 'another reviewer first' {
        $null = Sync-DuetReviews $fixture
        $null = Invoke-Claim $c
        Send-Answer (New-Answer $c REJECT)
        Set-ReviewResult $fixture $c claude APPROVE 'ok' $c
        $said = @(Sync-DuetReviews $fixture)
        Expect ((Get-Pending $c).Approved -eq 'claude' -and !(Get-Pending $c).Fault -and (Get-Archived $c stale) -eq 1 -and !(Get-Offer $c)) "Duet overruled a check by Claude Code: $said"
    }
    Invoke-Scenario 'bad answers keep the current claim' {
        $null = Sync-DuetReviews $fixture
        $claim = Invoke-Claim $c
        Set-HoldStart $c 30
        $first = (Get-DuetHold $paths $c).FirstOffered
        Send-Answer (New-Answer $c APPROVE @{} $otherKey)
        $null = Sync-DuetReviews $fixture
        Send-Answer (New-Answer $c APPROVE @{ After=@{ Verdict='REJECT' } })
        $null = Sync-DuetReviews $fixture
        Assert-Unsettled $c
        Expect ((Get-Archived $c invalid) -eq 2 -and (Get-Claim $c).ClaimTicket -eq $claim.ClaimTicket -and (Get-DuetHold $paths $c).FirstOffered -eq $first) 'a bad answer touched the claim or moved the hold'
        Send-Answer (New-Answer $c APPROVE @{ Reviewer='claude' })
        $null = Sync-DuetReviews $fixture
        Expect (!(Get-Offer $c) -and (Get-DuetHold $paths $c).GivenUp -and (Get-Archived $c 'given-up') -eq 1) 'did not give up after MaxInvalid'
        $null = Sync-DuetReviews $fixture
        Expect (!(Get-Offer $c) -and !(Test-DuetHold $fixture (Get-Pending $c))) 'offered or held a change it gave up'
        Invoke-PendingReviews
        Expect ($asked -contains "claude $($c.Substring(0,8))") 'Claude Code did not take over'
        # An answer for a change of Claude with no offer is archived and changes nothing.
        Send-Answer (New-Answer $b APPROVE @{} $keys ([pscustomobject]@{ ClaimTicket=('1'*32); ClaimedAt=(Format-DuetTime (Get-Date)) }) ([pscustomobject]@{ Ticket=('2'*32); DiffSha256=('3'*64) }))
        $null = Sync-DuetReviews $fixture
        Expect (!(Get-Pending $b).Approved -and (Get-Archived $b stale) -eq 1) 'approved a change of Claude'
    }
    # Codex review DU1, row 5: no endless hold and no paid fallback.
    Invoke-Scenario 'Duet silent: the hold ends' {
        $null = Sync-DuetReviews $fixture
        Invoke-PendingReviews
        Expect ($asked.Count -eq 0) "Claude checked a held change: $asked"
        $null = Invoke-Claim $a 100
        $null = Sync-DuetReviews $fixture
        Set-HoldStart $a 121
        $script:waitingTold = $null
        Invoke-PendingReviews
        Expect ($asked -contains "claude $($a.Substring(0,8))" -and $null -eq (Get-Pending $a)) "a lost claim held the change for ever: $asked"
    }
    Invoke-Scenario 'credit over' {
        $null = Sync-DuetReviews $fixture
        $null = Invoke-Claim $a
        Send-Answer (New-Answer $a APPROVE)
        Set-Config "{`"Enabled`":true,`"CreditExpiresUtc`":`"$((Get-Date).ToUniversalTime().AddMinutes(-1).ToString('yyyy-MM-ddTHH:mm:ssZ'))`"}"
        $said = @(Sync-DuetReviews $fixture)
        Assert-Unsettled $a
        Expect (!(Get-Offer $a) -and !(Get-Claim $a) -and (Get-Archived $a expired) -ge 1 -and !(Test-DuetHold $fixture (Get-Pending $c))) "kept going after the credit: $said"
        Invoke-PendingReviews
        Expect ($asked.Count -eq 3) "Claude Code did not take over after the credit: $asked"
    }
    Invoke-Scenario 'broken config' {
        $null = Sync-DuetReviews $fixture
        Set-Config 'not json'
        Invoke-PendingReviews
        Expect (($log -join '|') -match 'Duet skipped' -and ($log -join '|') -match 'WAITING' -and $asked.Count -eq 3) 'a broken config stopped or held the review round'
    }
    Invoke-Scenario 'touched offer' {
        $null = Sync-DuetReviews $fixture
        $null = Invoke-Claim $d
        Set-HoldStart $d 100
        $first = (Get-DuetHold $paths $d).FirstOffered
        [IO.File]::AppendAllText((Get-Offer $d).DiffPath,'tampered')
        $null = Sync-DuetReviews $fixture
        Expect ((Get-Archived $d withdrawn) -eq 1 -and (Get-Offer $d) -and !(Get-Claim $d)) 'kept an offer with a changed diff'
        Expect ((Get-DuetHold $paths $d).FirstOffered -eq $first) 'a new offer of the same change moved its hold'
        $null = Invoke-Claim $d 100
        $null = Sync-DuetReviews $fixture
        Expect ((Get-DuetHold $paths $d).FirstOffered -eq $first -and (Get-Offer $d) -and !(Get-Claim $d)) 'a returned claim moved the hold'
        $pile = @((Get-PendingRelease $fixture).Items); ($pile | Where-Object { $_.Commit -eq $c }).Note = 'The writer answers: it is right'
        Set-Pile $pile
        $null = Sync-DuetReviews $fixture
        Expect ((Get-Archived $c withdrawn) -eq 1 -and (Get-Offer $c).Notes -match 'it is right') 'kept an offer with old notes'
        # A claim with a ticket of no current offer, and one with a time in the future, both end.
        [IO.File]::WriteAllText([IO.Path]::Combine($paths.working,"$a.json"),(@{ Commit=$a; Ticket=('9'*32); ClaimTicket=('8'*32); ClaimedAt=(Format-DuetTime (Get-Date)); ClaimedBy='duet' } | ConvertTo-Json))
        $null = Sync-DuetReviews $fixture
        Expect (!(Get-Claim $a) -and (Get-Offer $a)) 'kept a claim of no current offer'
        $null = Invoke-Claim $a -600
        $ticket = (Get-Offer $a).Ticket
        $null = Sync-DuetReviews $fixture
        Expect (!(Get-Claim $a) -and (Get-Offer $a).Ticket -ne $ticket) 'kept a claim from the future'
    }
    Invoke-Scenario 'rollback with mixed reviewers' {
        $e = Add-Commit e codex
        $pile = @((Get-PendingRelease $fixture).Items) + @(New-ReviewItem $e claude $null)
        $pile[1].Approved = 'codex'; $pile[3].Approved = 'claude'; $pile[0].Pins = $null
        Set-Pile $pile
        # A build that was published before: its receipt, pointer and files must be the same after both kinds of rollback.
        $old = ('7'*40)
        [void][IO.Directory]::CreateDirectory("$dir\release-$old")
        [IO.File]::WriteAllText("$dir\release-$old\pins.json",'{"Game.exe":"abc"}')
        [IO.File]::WriteAllText("$dir\release-$old\Game.exe",'old build')
        [IO.File]::WriteAllText("$dir\release.txt",$old)
        $snapshot = { (@("$dir\release.txt","$dir\release-$old\pins.json","$dir\release-$old\Game.exe") | ForEach-Object { if ([IO.File]::Exists($_)) { Get-DuetSha256Bytes ([IO.File]::ReadAllBytes($_)) } else { 'missing' } }) -join ',' }
        $null = Sync-DuetReviews $fixture
        $null = Invoke-Claim $a; $null = Invoke-Claim $c
        Send-Answer (New-Answer $a REJECT); Send-Answer (New-Answer $c APPROVE)
        $null = Sync-DuetReviews $fixture
        $before = & $snapshot
        Expect ($before -notmatch 'missing') 'the published build was removed before the rollback'
        $flag = [IO.Path]::Combine($fixture,'.worker-state',"watch-$PID")
        [IO.File]::WriteAllText($flag,'')
        $stopped = $false; try { $null = & "$PSScriptRoot\Undo-DuetReviews.ps1" -Repo $fixture } catch { $stopped = $_.Exception.Message -like 'Relay is running*' }
        [IO.File]::Delete($flag)
        Expect ($stopped -and (Get-Pending $c).Approved -eq 'duet') 'rolled back while Relay runs'
        Expect ((& "$PSScriptRoot\Undo-DuetReviews.ps1" -Repo $fixture -DryRun) -match 'approvals=1 faults=0' -and (Get-Pending $c).Approved -eq 'duet') 'the dry run wrote something'
        $out = & "$PSScriptRoot\Undo-DuetReviews.ps1" -Repo $fixture
        Expect ($out -match 'approvals=1 faults=0 settled=0 written=0 REVERT=ok') "rollback counted wrong: $out"
        Expect (!(Get-Pending $c).Approved -and (Get-Pending $b).Approved -eq 'codex' -and (Get-Pending $d).Approved -eq 'claude') 'rollback touched another reviewer'
        Expect ((Get-Pending $a).FaultBy -eq 'duet' -and (Get-Pending $a).Fault) 'rollback dropped a refusal'
        Expect ((& $snapshot) -eq $before -and (Get-DuetConfig $fixture).State -eq 'off') 'rollback touched a published build or left Duet on'
        $out = & "$PSScriptRoot\Undo-DuetReviews.ps1" -Repo $fixture -ClearFaults
        Expect ($out -match 'faults=1' -and !(Get-Pending $a).Fault -and !(Get-Pending $a).FaultBy -and (& $snapshot) -eq $before) 'ClearFaults did not take back the refusal, or touched the published build'
        Set-Config '{"Enabled":true,"CreditExpiresUtc":"2099-01-01T00:00:00Z","HoldMinutes":0}'
        Invoke-PendingReviews
        Expect ($asked -contains "claude $($a.Substring(0,8))" -and $asked -contains "claude $($c.Substring(0,8))") "rolled back changes were not checked again: $asked"
    }
    "DUET_REVIEW=PASS ($passed scenarios)"
} finally { Remove-Fixture; $keys.Dispose(); $otherKey.Dispose() }
