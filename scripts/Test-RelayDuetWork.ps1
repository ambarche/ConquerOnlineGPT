# DU3: Claude Duet as a developer. Each scenario in a fresh throwaway repository with a false Work.ps1 and a false build;
# no agent, real build or live release path. The checks are the coordination rules of the owner, 28 December 2026.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
. "$PSScriptRoot\Quota.ps1"
. "$PSScriptRoot\RelayRelease.ps1"
. "$PSScriptRoot\RelayReview.ps1"
. "$PSScriptRoot\RelayDuet.ps1"
. "$PSScriptRoot\RelayDuetWork.ps1"
. "$PSScriptRoot\Bot.ps1"
$tree = [Management.Automation.Language.Parser]::ParseFile("$PSScriptRoot\Relay.ps1",[ref]$null,[ref]$null)
foreach ($node in $tree.EndBlock.Statements) {
    if ($node -is [Management.Automation.Language.FunctionDefinitionAst] -and
        $node.Name -in 'Get-Other','Get-LastLine','Invoke-Locked','Sync-ReviewRepairs','Invoke-TakeOut','Invoke-PendingReviews','Get-PlannedUnit') {
        . ([scriptblock]::Create($node.Extent.Text))
    }
}
if ($IsLinux -or $IsMacOS) { function git.exe { & git @args } } # only for a logic run outside Windows
$passed = 0
function Say($text) { $script:log += "$text" }
function Get-Reserve { }
function Get-GeminiRoom { $false }
function Get-Room { New-Usage claude 10 $null 20 $null ''; New-Usage codex 10 $null 20 $null '' }
function Get-Foreign { }
function Save-Tracker { }
function Ask($agent,$prompt) { $script:asked += "$agent $([regex]::Match($prompt,'[a-f0-9]{40}').Value.Substring(0,8))"; [pscustomobject]@{ Ok=$true; Text="fine`nAPPROVE"; Why='' } }
function Expect($ok,$what) { if (!$ok) { throw "DU3W [$script:scenario] $what. $($script:log -join ' / ')" } }
$parent = Join-Path (Split-Path -Parent $PSScriptRoot) '.worker-state'
$keys = New-Object Security.Cryptography.RSACryptoServiceProvider 3072
$otherKey = New-Object Security.Cryptography.RSACryptoServiceProvider 2048
$pin = Get-DuetSha256Bytes (Get-DuetText $keys.ToXmlString($false).Trim())
$realNow = ${function:Get-DuetNow}
function Invoke-FixtureGit { $out = & git.exe -C $script:fixture -c core.safecrlf=false @args; if ($LASTEXITCODE) { throw "Fixture git $args failed" }; $out }
function Write-Fixture($path,$text) {
    $file = [IO.Path]::Combine($script:fixture,($path -replace '/',[IO.Path]::DirectorySeparatorChar))
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file)); [IO.File]::WriteAllText($file,$text)
}
function Read-Fixture($path) { [IO.File]::ReadAllText([IO.Path]::Combine($script:fixture,($path -replace '/',[IO.Path]::DirectorySeparatorChar))) }
# The false Work.ps1: begin takes a lock, finish commits with the Team line and records the review like the real one, undo stashes.
function Invoke-Work([string]$action,$Agent,$Text,$Writer,$Review,$RelayTested,$Repair) {
    $script:works += "$action $Agent $Writer $Review"
    $lock = [IO.Path]::Combine($script:fixture,'.worker-state','driver.json')
    switch ($action) {
        'begin' { if ([IO.File]::Exists($lock)) { return 'STOP: A unit is in work' }; [IO.File]::WriteAllText($lock,(@{ agent=$Agent; unit=$Text } | ConvertTo-Json)); "STARTED: $Agent on: $Text" }
        'undo' { $null = Invoke-FixtureGit stash push -q --include-untracked -m "failed $Agent"; $id = "$(Invoke-FixtureGit rev-parse 'stash@{0}')".Trim(); "UNDONE: the last good version is back (git stash $id)." }
        'finish' {
            if (!(Invoke-FixtureGit status --porcelain)) { [IO.File]::Delete($lock); return 'RELEASED: there was nothing to save.' }
            if ($Review -eq $Writer) { return "STOP: $Writer wrote it" }
            if ($Writer -eq 'duet' -and $Review -notin 'codex','pending') { return 'STOP: Duet wrote it, so Codex has to check it' }
            $null = Invoke-FixtureGit add -A
            $null = Invoke-FixtureGit commit -q -m $Text -m "Team: driver=$Agent write=$Writer review=$Review"
            Save-TestedUnit $script:fixture "$(Invoke-FixtureGit rev-parse HEAD)".Trim() $Writer $Review $RelayTested 'none'
            [IO.File]::Delete($lock)
            "SAVED on this PC: $Text"
        }
    }
}
# The false build and tests.
function Test-Unit {
    if ($script:testFault) { return $script:testFault }
    [void][IO.Directory]::CreateDirectory("$script:dir\release-tested")
    [IO.File]::WriteAllText("$script:dir\release-tested\pins.json",'{"x":"tested"}')
    $script:testedPins = Get-ReleaseHash "$script:dir\release-tested\pins.json"
}
function Set-Config($extra = '') {
    [IO.File]::WriteAllText([IO.Path]::Combine($script:fixture,'.worker-state','duet','config.json'),"{`"Enabled`":true,`"CreditExpiresUtc`":`"2099-01-01T00:00:00Z`",`"KeySha256`":`"$pin`",`"Developer`":true$extra}")
}
function New-Fixture {
    $script:fixture = Join-Path $parent ('duetwork-' + [guid]::NewGuid().ToString('N'))
    $script:dir = "$script:fixture\.worker-state"
    [void][IO.Directory]::CreateDirectory([IO.Path]::Combine($script:fixture,'.worker-state','duet')); [void][IO.Directory]::CreateDirectory($script:dir)
    $script:wp = Get-DuetWorkPaths $script:fixture
    $null = Invoke-FixtureGit init -q
    $null = Invoke-FixtureGit config user.email 'fixture@example.invalid'
    $null = Invoke-FixtureGit config user.name 'fixture'
    Write-Fixture '.gitignore' ".worker-state/`n"
    Write-Fixture 'scripts/duet-public-key.xml' ($keys.ToXmlString($false) + "`n")
    Write-Fixture 'src/Shop.cs' "class Shop { int Price = 10; }`n"
    Write-Fixture 'src/Npc.cs' "class Npc { }`n"
    Write-Fixture 'docs/STATUS.md' "# Status`n- QUEUE: shop price OPEN`n- QUEUE: npc talk OPEN`n"
    $null = Invoke-FixtureGit add -A
    $null = Invoke-FixtureGit commit -q -m 'base'
    $script:list = [IO.Path]::Combine($script:fixture,'.worker-state','units.txt')
    [IO.File]::WriteAllText($script:list,"@duet Fix the shop price`r`nNpc talk`r`n@duet Npc greets`r`n")
    $script:repo = $script:fixture; $script:state = $script:dir; $script:reviewAttempts = @{}
    $script:log = @(); $script:asked = @(); $script:works = @(); $script:waitingTold = $null; $script:testFault = $null
    Set-Config
}
function Remove-Fixture {
    if ($script:fixture -and (Split-Path $script:fixture -Leaf) -match '^duetwork-[a-f0-9]{32}$' -and (Split-Path $script:fixture -Parent) -eq $parent -and (Test-Path -LiteralPath $script:fixture)) {
        Remove-Item -LiteralPath $script:fixture -Recurse -Force
    }
}
function Get-Signature($payload,$key = $keys) { [Convert]::ToBase64String($key.SignData((Get-DuetText $payload),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)) }
# What Duet does: a signed claim of a @duet line with its files.
function Send-Claim($line,$files,$key = $keys) {
    $c = [ordered]@{ TaskId=(Get-DuetTaskId $line); Line=$line; Files=@($files); ClaimTicket=[guid]::NewGuid().ToString('N'); ClaimedAt=(Format-DuetTime (Get-DuetNow)); ClaimedBy='duet' }
    $c.Signature = Get-Signature (Get-DuetClaimPayload ([pscustomobject]$c)) $key
    [void][IO.Directory]::CreateDirectory($script:wp.claims)
    [IO.File]::WriteAllText([IO.Path]::Combine($script:wp.claims,"$($c.TaskId).json"),($c | ConvertTo-Json))
    $c.TaskId
}
function Set-Edit($id,$path,$text) {
    $file = [IO.Path]::Combine($script:wp.work,$id,'edit',($path -replace '/',[IO.Path]::DirectorySeparatorChar))
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file)); [IO.File]::WriteAllText($file,$text)
}
function Send-Ready($id,$done,$edits = @(),$deleted = @(),$rest = '',$change = @{},$key = $keys) {
    $accepted = Get-DuetAccepted $script:wp $id
    $r = [ordered]@{ TaskId=$id; ClaimTicket=$accepted.ClaimTicket; Done=$done; Rest=$rest; Deleted=@($deleted); Edits=@($edits); ReadyAt=(Format-DuetTime (Get-DuetNow)) }
    $r.ManifestSha256 = Get-DuetSha256Bytes (Get-DuetText (Get-DuetManifest ([IO.Path]::Combine($script:wp.work,$id,'edit')) @($accepted.Files) @($deleted) @($edits | ForEach-Object { [pscustomobject]$_ })))
    foreach ($k in $change.Keys) { $r[$k] = $change[$k] }
    $r.Signature = Get-Signature (Get-DuetReadyPayload ([pscustomobject]$r)) $key
    [void][IO.Directory]::CreateDirectory($script:wp.ready)
    [IO.File]::WriteAllText([IO.Path]::Combine($script:wp.ready,"$id.json"),($r | ConvertTo-Json -Depth 4))
}
function Get-Result($id) { Read-DuetJson ([IO.Path]::Combine($script:wp.results,"$id.json")) }
function Get-Pending($id) { (Get-PendingRelease $script:fixture).Items | Where-Object { $_.Commit -eq $id } | Select-Object -First 1 }
function Get-Lines { @([IO.File]::ReadAllLines($script:list) | Where-Object { $_ }) }
function Invoke-Scenario($name,[scriptblock]$body) {
    $script:scenario = $name
    try { New-Fixture; & $body; $script:passed++ }
    catch { if ("$_" -like 'DU3W *') { throw }; throw "DU3W [$name] $_ at $($_.InvocationInfo.ScriptName):$($_.InvocationInfo.ScriptLineNumber). $($script:log -join ' / ')" }
    finally { Set-Item function:script:Get-DuetNow $script:realNow; Remove-Fixture }
}
$shop = '@duet Fix the shop price'
try {
    Invoke-Scenario 'developer off' {
        Set-Config ',"Developer":false' # the later value wins in the JSON object
        [IO.File]::WriteAllText([IO.Path]::Combine($fixture,'.worker-state','duet','config.json'),"{`"Enabled`":true,`"CreditExpiresUtc`":`"2099-01-01T00:00:00Z`",`"KeySha256`":`"$pin`"}")
        $null = Send-Claim $shop 'src/Shop.cs'
        Expect (!(Invoke-DuetIntegration $fixture) -and ![IO.Directory]::Exists($wp.work) -and !$works.Count) 'worked without Developer true'
        [IO.File]::WriteAllText([IO.Path]::Combine($fixture,'.worker-state','duet','config.json'),"{`"Enabled`":true,`"CreditExpiresUtc`":`"2099-01-01T00:00:00Z`",`"KeySha256`":`"$pin`",`"Developer`":`"true`"}")
        $refused = $false; try { $null = Get-DuetConfig $fixture } catch { $refused = $_.Exception.Message -like '*Developer must be true or false*' }
        Expect $refused 'took Developer as text'
        Expect ((Get-PlannedUnit) -eq 'Npc talk') "Relay's writer took a line of Duet"
    }
    Invoke-Scenario 'claims' {
        $otherFirst = Send-Claim '@duet Npc greets' 'src/Shop.cs'
        $id = Send-Claim $shop 'src/Shop.cs'
        $bad = @(
            $otherFirst,
            (Send-Claim '@duet No such line' 'src/Npc.cs')
        )
        $null = Invoke-DuetIntegration $fixture
        $accepted = Get-DuetAccepted $wp $id
        Expect ($accepted -and (@($accepted.Files) -join ',') -eq 'src/Shop.cs' -and (Get-Result $id).Result -eq 'accepted') 'did not accept the claim'
        Expect ([IO.File]::ReadAllText([IO.Path]::Combine($wp.work,$id,'edit','src','Shop.cs')) -eq "class Shop { int Price = 10; }`n") 'the copy is not the file at HEAD'
        Expect ((Get-Result $bad[0]).Text -match 'already claimed' -and (Get-Result $bad[1]).Text -match 'no such @duet line') 'accepted a claim of a claimed file or of no line'
        foreach ($case in @(@('scripts/Relay.ps1','may not change'),@('docs/STATUS.md','may not change'),@('../outside.txt','may not change'),@('scripts/duet-public-key.xml','may not change'))) {
            Set-Config ',"MaxDevTasks":3'
            $other = Send-Claim '@duet Npc greets' $case[0]
            $null = Invoke-DuetIntegration $fixture
            Expect ((Get-Result $other).Text -match $case[1] -and !(Get-DuetAccepted $wp $other)) "accepted a claim of $($case[0])"
        }
        $other = Send-Claim '@duet Npc greets' 'src/Npc.cs' $otherKey
        $null = Invoke-DuetIntegration $fixture
        Expect ((Get-Result $other).Text -match 'signature') 'accepted a claim with another key'
        Set-Config
        $other = Send-Claim '@duet Npc greets' 'src/Npc.cs'
        $null = Invoke-DuetIntegration $fixture
        Expect ((Get-Result $other).Text -match 'as many tasks as allowed') 'went past MaxDevTasks'
        # Codex is told, and a change of Codex to a claimed file fails before its build.
        Expect ((Get-DuetClaimNote $fixture) -match 'src/Shop.cs') 'the writer is not told about the claim'
        Write-Fixture 'src/Npc.cs' "class Npc { int Hi; }`n"
        Expect (!(Test-DuetOverlap $fixture)) 'refused a change of a free file'
        Write-Fixture 'src/Shop.cs' "class Shop { int Price = 11; }`n"
        Expect ((Test-DuetOverlap $fixture) -match 'src/Shop.cs') 'let Codex change a claimed file'
    }
    Invoke-Scenario 'task saved, checked by Codex only' {
        $id = Send-Claim $shop 'src/Shop.cs'
        $null = Invoke-DuetIntegration $fixture
        Set-Edit $id 'src/Shop.cs' "class Shop { int Price = 12; }`n"
        Send-Ready $id 'Players pay the original shop price.' @(@{ File='docs/STATUS.md'; Old='- QUEUE: shop price OPEN'; New='- QUEUE: shop price UNVERIFIED' })
        $begin = $works.Count
        Expect (Invoke-DuetIntegration $fixture) 'did not bring the task in'
        $head = "$(Invoke-FixtureGit rev-parse HEAD)".Trim()
        $body = (Invoke-FixtureGit log -1 '--format=%B') -join "`n"
        Expect ($body -match 'Team: driver=duet write=duet review=pending' -and (Read-Fixture 'src/Shop.cs') -match 'Price = 12' -and (Read-Fixture 'docs/STATUS.md') -match 'shop price UNVERIFIED') "saved the wrong thing: $body"
        Expect ((@($works | Select-Object -Skip $begin) -join '|') -eq 'begin duet  |finish duet duet pending') "wrong checkpoint steps: $($works -join '|')"
        Expect ((Get-Pending $head).Writer -eq 'duet' -and !(Get-Pending $head).Approved) 'the change of Duet was not left for a check'
        Expect ((Get-Lines) -notcontains $shop -and (Get-Result $id).Result -eq 'saved' -and !(Get-DuetAccepted $wp $id)) 'the task stayed open'
        Expect (!(Test-DuetOverlap $fixture) -and !(Get-DuetClaimNote $fixture)) 'the files stayed claimed after the save'
        Invoke-PendingReviews
        Expect ($asked -contains "codex $($head.Substring(0,8))" -and $asked -notcontains "claude $($head.Substring(0,8))" -and !(Get-Pending $head) -and [IO.File]::ReadAllText("$dir\release.txt").Trim() -ceq $head -and ($log -join '|').Contains("codex on $($head): APPROVE")) "the change of Duet was not checked by Codex: $asked"
        $e = "$(Invoke-FixtureGit rev-parse HEAD)".Trim()
        foreach ($case in @(@('claude','Only Codex'),@('duet','A writer cannot'))) {
            Write-Fixture 'src/Npc.cs' "class Npc { int $($case[0]); }`n"
            $null = Invoke-FixtureGit add -A; $null = Invoke-FixtureGit commit -q -m 'duet again'
            $c2 = "$(Invoke-FixtureGit rev-parse HEAD)".Trim()
            $null = Test-Unit
            Save-TestedUnit $fixture $c2 duet pending $script:testedPins 'none'
            $refused = $false; try { Set-ReviewResult $fixture $c2 $case[0] APPROVE 'ok' $c2 } catch { $refused = $_.Exception.Message -like "$($case[1])*" }
            Expect $refused "$($case[0]) approved a change of Duet"
        }
        $refused = $false; try { $null = Test-Unit; Save-TestedUnit $fixture ('e'*40) duet claude $script:testedPins 'none' } catch { $refused = $_.Exception.Message -like 'Only Codex*' }
        Expect $refused 'a change of Duet was saved as checked by Claude'
        $null = Get-PendingRelease $fixture # reviews.json must still be readable: the refusal came before anything was written
    }
    Invoke-Scenario 'failed tests keep the claim' {
        $id = Send-Claim $shop 'src/Shop.cs'
        $null = Invoke-DuetIntegration $fixture
        Set-Edit $id 'src/Shop.cs' "class Shop { int Price = 12 }`n"
        Send-Ready $id 'Players pay the original shop price.'
        $script:testFault = 'Test-NativeItems.ps1 failed: FAIL shop price'
        $head = "$(Invoke-FixtureGit rev-parse HEAD)".Trim()
        Expect (Invoke-DuetIntegration $fixture) 'did not try the task'
        Expect ("$(Invoke-FixtureGit rev-parse HEAD)".Trim() -eq $head -and (Read-Fixture 'src/Shop.cs') -match 'Price = 10;' -and !(Invoke-FixtureGit status --porcelain)) 'a failed task stayed in the folder or was saved'
        Expect ((Get-Result $id).Result -eq 'failed' -and (Get-Result $id).Text -match 'FAIL shop price' -and (Get-DuetAccepted $wp $id) -and ($works -join '|') -match 'undo duet') 'Duet did not get the test output, or lost its claim'
        $script:testFault = $null
        Set-Edit $id 'src/Shop.cs' "class Shop { int Price = 12; }`n"
        Send-Ready $id 'Players pay the original shop price.'
        # A file outside the claim that turns up in the folder stops the task before its build.
        Set-Edit $id 'src/Shop.cs' "class Shop { int Price = 13; }`n"
        Send-Ready $id 'Players pay the original shop price.'
        Write-Fixture 'src/Stray.cs' 'class Stray { }'
        $null = Invoke-DuetIntegration $fixture
        Expect ((Get-Result $id).Text -match 'did not claim: src/Stray.cs' -and "$(Invoke-FixtureGit rev-parse HEAD)".Trim() -eq $head) 'saved a file that Duet did not claim'
        Set-Edit $id 'src/Shop.cs' "class Shop { int Price = 12; }`n"
        Send-Ready $id 'Players pay the original shop price.'
        $null = Invoke-DuetIntegration $fixture
        Expect ((Get-Result $id).Result -eq 'saved') 'the fixed task was not saved'
    }
    Invoke-Scenario 'stale base' {
        $id = Send-Claim $shop 'src/Shop.cs'
        $null = Invoke-DuetIntegration $fixture
        Write-Fixture 'src/Shop.cs' "class Shop { int Price = 10; int Tax; }`n"
        $null = Invoke-FixtureGit add -A; $null = Invoke-FixtureGit commit -q -m 'by hand'
        $head = "$(Invoke-FixtureGit rev-parse HEAD)".Trim()
        Set-Edit $id 'src/Shop.cs' "class Shop { int Price = 12; }`n"
        Send-Ready $id 'Players pay the original shop price.'
        Expect (!(Invoke-DuetIntegration $fixture)) 'brought in a task on an old base'
        Expect ("$(Invoke-FixtureGit rev-parse HEAD)".Trim() -eq $head -and (Read-Fixture 'src/Shop.cs') -match 'Tax' -and (Get-Result $id).Result -eq 'stale' -and !$works.Count) 'overwrote a newer change'
    }
    Invoke-Scenario 'refused ready tasks' {
        $id = Send-Claim $shop 'src/Shop.cs'
        $null = Invoke-DuetIntegration $fixture
        $cases = @(
            @{ Name='file not claimed'; Do={ Set-Edit $id 'src/Npc.cs' 'x'; Send-Ready $id 'Players pay the original shop price.' }; Text='not claimed' },
            @{ Name='changed after signing'; Do={ Set-Edit $id 'src/Shop.cs' 'a'; Send-Ready $id 'Players pay the original shop price.'; Set-Edit $id 'src/Shop.cs' 'b' }; Text='not the ones Duet signed' },
            @{ Name='Team line'; Do={ Set-Edit $id 'src/Shop.cs' 'a'; Send-Ready $id 'Team: driver=relay write=codex review=claude' }; Text='Team' },
            @{ Name='edit of a code file by line'; Do={ Set-Edit $id 'src/Shop.cs' 'a'; Send-Ready $id 'Players pay the original shop price.' @(@{ File='src/Npc.cs'; Old='class Npc { }'; New='class Npc { int A; }' }) }; Text='line edits are only' },
            @{ Name='delete not claimed'; Do={ Set-Edit $id 'src/Shop.cs' 'a'; Send-Ready $id 'Players pay the original shop price.' @() @('src/Npc.cs') }; Text='deletes a file' },
            @{ Name='other key'; Do={ Set-Edit $id 'src/Shop.cs' 'a'; Send-Ready $id 'Players pay the original shop price.' @() @() '' @{} $otherKey }; Text='signature' }
        )
        foreach ($case in $cases) {
            $id = Send-Claim $shop 'src/Shop.cs'
            $null = Invoke-DuetIntegration $fixture
            & $case.Do
            Expect (!(Invoke-DuetIntegration $fixture)) "brought in: $($case.Name)"
            Expect ((Get-Result $id).Text -match $case.Text -and !$works.Count -and !(Invoke-FixtureGit status --porcelain)) "wrong refusal for $($case.Name): $((Get-Result $id).Text)"
        }
    }
    Invoke-Scenario 'line edit that does not fit' {
        $id = Send-Claim $shop 'src/Shop.cs'
        $null = Invoke-DuetIntegration $fixture
        Set-Edit $id 'src/Shop.cs' "class Shop { int Price = 12; }`n"
        Send-Ready $id 'Players pay the original shop price.' @(@{ File='docs/STATUS.md'; Old='- QUEUE: no such line'; New='- QUEUE: x' })
        $head = "$(Invoke-FixtureGit rev-parse HEAD)".Trim()
        $null = Invoke-DuetIntegration $fixture
        Expect ("$(Invoke-FixtureGit rev-parse HEAD)".Trim() -eq $head -and (Get-Result $id).Text -match 'not once' -and !(Invoke-FixtureGit status --porcelain)) 'saved a task whose STATUS line was not there'
    }
    Invoke-Scenario 'claim runs out' {
        $id = Send-Claim $shop 'src/Shop.cs'
        $null = Invoke-DuetIntegration $fixture
        Expect ((Test-DuetOverlap $fixture) -eq $null) 'no change yet, still a refusal'
        Write-Fixture 'src/Shop.cs' "class Shop { int Price = 11; }`n"
        Expect (Test-DuetOverlap $fixture) 'the claim did not hold'
        $script:fakeNow = (Get-Date).ToUniversalTime().AddHours(9)
        Set-Item function:script:Get-DuetNow { $script:fakeNow }
        Expect (!(Test-DuetOverlap $fixture)) 'a claim held Codex past DevClaimHours'
        $null = Invoke-DuetIntegration $fixture
        Expect ((Get-Result $id).Result -eq 'expired' -and !(Get-DuetAccepted $wp $id)) 'the claim did not end'
    }
    Invoke-Scenario 'nothing ready: no unit, no wait' {
        $id = Send-Claim $shop 'src/Shop.cs'
        $clock = [Diagnostics.Stopwatch]::StartNew()
        foreach ($round in 1..3) { Expect (!(Invoke-DuetIntegration $fixture)) 'made a unit without a ready task' }
        Expect ($clock.Elapsed.TotalSeconds -lt 30 -and !$works.Count) 'waited for Duet or took the lock'
        # Switched off while a task is ready: nothing comes in.
        Set-Edit $id 'src/Shop.cs' "class Shop { int Price = 12; }`n"
        Send-Ready $id 'Players pay the original shop price.'
        [IO.File]::WriteAllText([IO.Path]::Combine($fixture,'.worker-state','duet','config.json'),"{`"Enabled`":false}")
        Expect (!(Invoke-DuetIntegration $fixture) -and !$works.Count) 'brought a task in while Duet is off'
    }
    Invoke-Scenario 'rollback with a change of Duet pending' {
        $id = Send-Claim $shop 'src/Shop.cs'
        $null = Invoke-DuetIntegration $fixture
        Set-Edit $id 'src/Shop.cs' "class Shop { int Price = 12; }`n"
        Send-Ready $id 'Players pay the original shop price.'
        $null = Invoke-DuetIntegration $fixture
        $other = Send-Claim '@duet Npc greets' 'src/Npc.cs'
        $null = Invoke-DuetIntegration $fixture
        $out = & "$PSScriptRoot\Undo-DuetReviews.ps1" -Repo $fixture
        Expect ($out -match 'written=1 REVERT=wait') "rollback did not say that the revert has to wait: $out"
        Expect (!(Get-DuetAccepted $wp $other) -and (Get-DuetConfig $fixture).State -eq 'off' -and (Get-Lines) -contains '@duet Npc greets') 'rollback left Duet working or dropped its task line'
        Expect ((@((Get-PendingRelease $fixture).Items | Where-Object { $_.Writer -eq 'duet' })).Count -eq 1) 'rollback relabelled the change of Duet'
    }
    Invoke-Scenario 'busy release defers ready work and retries' {
        $id = Send-Claim $shop 'src/Shop.cs'
        $null = Invoke-DuetIntegration $fixture
        Set-Edit $id 'src/Shop.cs' 'class Shop { int Price = 12; }'
        Send-Ready $id 'Shop fixture change.'
        $held = Open-ReleaseLock $fixture
        try { Expect (!(Invoke-DuetIntegration $fixture) -and !$works.Count -and (Test-Path "$($wp.ready)\$id.json")) 'busy release consumed task' }
        finally { $held.Dispose() }
        Expect ((Invoke-DuetIntegration $fixture) -and (Get-Result $id).Result -eq 'saved') 'retry after busy release failed'
    }
    Invoke-Scenario 'revoked while begin runs' {
        $id = Send-Claim $shop 'src/Shop.cs'
        $null = Invoke-DuetIntegration $fixture
        Set-Edit $id 'src/Shop.cs' 'class Shop { int Price = 12; }'
        Send-Ready $id 'Shop fixture change.'
        $driverStub = (Get-Command Invoke-Work).ScriptBlock
        function Invoke-Work {
            if ($args[0] -eq 'begin') { Write-Fixture '.worker-state/duet/config.json' '{"Enabled":false}' }
            & $driverStub @args
        }
        $null=Invoke-DuetIntegration $fixture
        Expect ((Get-Result $id).Result -eq 'deferred' -and !(Test-Path "$dir\driver.json") -and (Read-Fixture 'src/Shop.cs') -match 'Price = 10;') 'revocation at begin ignored'
    }
    Invoke-Scenario 'claim expires during build' {
        $id = Send-Claim $shop 'src/Shop.cs'
        $null = Invoke-DuetIntegration $fixture
        Set-Edit $id 'src/Shop.cs' 'class Shop { int Price = 12; }'
        Send-Ready $id 'Shop fixture change.'
        function Test-Unit { Set-Item function:script:Get-DuetNow { (Get-Date).ToUniversalTime().AddHours(9) } }
        $null = Invoke-DuetIntegration $fixture
        Expect ((Get-Result $id).Result -eq 'failed' -and !(Test-Path "$dir\driver.json") -and (Read-Fixture 'src/Shop.cs') -match 'Price = 10;') 'expired task saved'
    }
    Invoke-Scenario 'finish refused before commit' {
        $id = Send-Claim $shop 'src/Shop.cs'
        $null = Invoke-DuetIntegration $fixture
        Set-Edit $id 'src/Shop.cs' 'class Shop { int Price = 12; }'
        Send-Ready $id 'Shop fixture change.'
        $driverStub = (Get-Command Invoke-Work).ScriptBlock
        function Invoke-Work {
            if ($args[0] -eq 'finish' -and $args -contains '-Writer') { return 'STOP: test receipt missing' }
            & $driverStub @args
        }
        $null=Invoke-DuetIntegration $fixture
        Expect ((Get-Result $id).Result -eq 'failed' -and !(Test-Path "$dir\driver.json") -and (Read-Fixture 'src/Shop.cs') -match 'Price = 10;') 'failed finish left changes or lock'
    }
    Invoke-Scenario 'real Work with disposable file origin' {
        $env:GIT_ALLOW_PROTOCOL='file'
        foreach ($module in 'Work','TrackerState','RelayRelease','RelayReview') {
            [IO.File]::Copy("$PSScriptRoot\$module.ps1","$fixture\scripts\$module.ps1")
        }
        Write-Fixture 'AGENTS.md' 'isolated test'
        Write-Fixture 'docs/ATTEMPTS.md' 'test log'
        $null = Invoke-FixtureGit branch -M main
        $null = Invoke-FixtureGit add -A
        $null = Invoke-FixtureGit commit -qm 'fixture scripts'
        $null = Invoke-FixtureGit init --quiet --bare .worker-state/origin.git
        $null = Invoke-FixtureGit remote add origin "$dir\origin.git"
        $null = Invoke-FixtureGit push -q origin main
        function Invoke-Work {
            $words = @($args | ForEach-Object { "$_".Replace('"', "'") })
            (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$fixture\scripts\Work.ps1" @words | Out-String).Trim()
        }
        function Test-Unit {
            Write-Fixture '.worker-state/release-tested/ClassicEvolution.Native/Build.Result.json' '{}'
            Write-Fixture '.worker-state/release-tested/pins.json' '{"fixture":true}'
            $script:testedPins = Get-ReleaseHash "$dir\release-tested\pins.json"
        }
        $id = Send-Claim $shop 'src/Shop.cs'
        $null = Invoke-DuetIntegration $fixture
        Set-Edit $id 'src/Shop.cs' 'class Shop { int Price = 23; }'
        Send-Ready $id 'Fixture change for independent review.'
        Expect (Invoke-DuetIntegration $fixture) 'real begin failed'
        $head = "$(Invoke-FixtureGit rev-parse HEAD)".Trim()
        $remote = "$(Invoke-FixtureGit --git-dir="$dir\origin.git" rev-parse refs/heads/main)".Trim()
        $item=Get-Pending $head
        Expect ((Get-Result $id).Result -eq 'saved' -and $head -eq $remote -and $item.Writer -eq 'duet' -and !$item.Approved -and !(Test-Path "$dir\driver.json")) 'real finish or file origin failed'
        Invoke-PendingReviews
        Expect (!(Get-Pending $head) -and [IO.File]::ReadAllText("$dir\release.txt").Trim() -ceq $head -and $asked.Count -eq 1 -and $asked[0] -like 'codex *') 'real pending item did not reach simulated Codex review and release'
    }
    "DUET_WORK=PASS ($passed scenarios)"
} finally { $keys.Dispose(); $otherKey.Dispose() }
