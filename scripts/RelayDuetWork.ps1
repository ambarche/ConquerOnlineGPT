# DU3: Claude Duet as a developer next to Codex. Duet never touches this folder or git: it works on copies of the files it
# claimed, and Relay brings a finished task in as a unit of its own (Work.ps1 begin/finish -Agent duet), builds and tests it with
# Test-Unit, and saves it with -Writer duet -Review pending. Only Codex checks a change of Duet (RelayReview.ps1), never Claude
# Code or Duet itself. Duet's work is off unless config.json also has "Developer": true. Everything Duet writes is signed.
#   units.txt "@duet <task>"   a task for Duet. Relay's writers never take such a line; Relay removes it when Duet's unit is saved.
#   dev\claims\<id>.json       Duet's claim of one such line, with the files it will change (id: first 16 hex of SHA256 of the line).
#   dev\work\<id>\             accepted.json from Relay, base\ (the files at Base) and edit\ (Duet's copies, the only place it edits).
#   dev\ready\<id>.json        Duet's finished task: Done, Rest, Deleted, line Edits of the shared docs, and the manifest SHA256.
#   dev\results\<id>.json      what Relay did with it: accepted, refused, failed (with the test output), stale, saved, expired.
# Codex's writer is told which files are claimed, and a change of Codex that touches one fails before its build.
# Relay never waits for Duet: a task is brought in only when it is ready, at most one per unit of Relay, and claims run out.
$script:duetShared = 'docs/STATUS.md','docs/INTEGRATION_BACKLOG.md','docs/inventory/COVERAGE.csv'
# Files Duet never changes: the rules, the driver, the review and release code, its own key and bridge, git and the state.
$script:duetForbidden = '^(scripts/DuetLocal\.ps1|AGENTS\.md|CLAUDE\.md|TRACKER\.md|Relay\.cmd|scripts/(Relay[^/]*|Work|Quota|TrackerState|Undo-DuetReviews|Test-RelayDuet[^/]*)\.(ps1|mjs|py)|scripts/duet-public-key\.xml|\.git(/|$)|\.gitignore$|\.worker-state(/|$)|build(-next)?/)'
function Get-DuetWorkPaths($root) {
    $base = [IO.Path]::Combine($root,'.worker-state','duet','dev')
    $paths = @{ Base=$base }
    foreach ($name in 'claims','work','ready','results','archive') { $paths[$name] = [IO.Path]::Combine($base,$name) }
    $paths
}
function Get-DuetTaskId($line) { (Get-DuetSha256Bytes (Get-DuetText $line)).Substring(0,16) }
function Get-DuetTaskLines($root) {
    $list = [IO.Path]::Combine($root,'.worker-state','units.txt')
    if (![IO.File]::Exists($list)) { return }
    @([IO.File]::ReadAllLines($list) | Where-Object { $_ -match '^@duet \S' })
}
# A path Duet may claim: inside the folder, with / and no dots that climb, not one of the shared docs and not forbidden.
function Test-DuetPath($path) {
    "$path" -match '^[A-Za-z0-9_][A-Za-z0-9_ .()+-]*(/[A-Za-z0-9_][A-Za-z0-9_ .()+-]*)*$' -and "$path" -notmatch '(^|/)\.\.?(/|$)' -and
        "$path" -notmatch $script:duetForbidden -and $script:duetShared -notcontains "$path" -and "$path".Length -le 200
}
function Get-DuetClaimPayload($c) { (@('DU3-CLAIM',$c.TaskId,(Get-DuetSha256Bytes (Get-DuetText "$($c.Line)")),(@($c.Files) -join ';'),$c.ClaimTicket,$c.ClaimedAt) | ForEach-Object { "$_" }) -join "`n" }
function Get-DuetReadyPayload($r) {
    (@('DU3-READY',$r.TaskId,$r.ClaimTicket,$r.ManifestSha256,(Get-DuetSha256Bytes (Get-DuetText "$($r.Done)")),(Get-DuetSha256Bytes (Get-DuetText "$($r.Rest)")),$r.ReadyAt) | ForEach-Object { "$_" }) -join "`n"
}
function Test-DuetSigned($key,$payload,$signature) {
    try {
        $rsa = New-Object Security.Cryptography.RSACryptoServiceProvider
        try {
            $rsa.FromXmlString($key)
            $rsa.VerifyData((Get-DuetText $payload),[Convert]::FromBase64String("$signature"),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
        } finally { $rsa.Dispose() }
    } catch { $false }
}
# What Duet hands in, as one text: each claimed file that is in edit\ by its SHA256, each deleted file, each line edit. duet_sign.py makes the same.
function Get-DuetManifest($editDir,$files,$deleted,$edits) {
    $lines = @()
    [string[]]$sorted = @($files | ForEach-Object { "$_" }); [Array]::Sort($sorted,[StringComparer]::Ordinal)
    foreach ($file in $sorted) {
        $path = [IO.Path]::Combine($editDir,($file -replace '/',[IO.Path]::DirectorySeparatorChar))
        if (@($deleted) -contains $file) { $lines += "$file`tdeleted" }
        elseif ([IO.File]::Exists($path)) { $lines += "$file`t$(Get-DuetSha256Bytes ([IO.File]::ReadAllBytes($path)))" }
    }
    foreach ($edit in @($edits)) { if ($edit) { $lines += "edit`t$($edit.File)`t$(Get-DuetSha256Bytes (Get-DuetText "$($edit.Old)"))`t$(Get-DuetSha256Bytes (Get-DuetText "$($edit.New)"))" } }
    $lines -join "`n"
}
function Write-DuetResult($wp,$id,$result,$text) {
    Set-DuetFile ([IO.Path]::Combine($wp.results,"$id.json")) ([ordered]@{ TaskId=$id; Result=$result; Text="$text"; At=(Format-DuetTime (Get-DuetNow)) } | ConvertTo-Json)
}
function Move-DuetWorkArchive($wp,$id,$result) {
    $stamp = (Get-DuetNow).ToString('yyyyMMddHHmmssfff')
    foreach ($place in 'claims','ready') {
        $file = [IO.Path]::Combine($wp[$place],"$id.json")
        if ([IO.File]::Exists($file)) { [IO.File]::Move($file,[IO.Path]::Combine($wp.archive,"$id-$stamp-$place-$result.json")) }
    }
    $dir = [IO.Path]::Combine($wp.work,$id)
    if ([IO.Directory]::Exists($dir)) { [IO.Directory]::Move($dir,[IO.Path]::Combine($wp.archive,"$id-$stamp-work-$result")) }
}
function Get-DuetAccepted($wp,$id) {
    $file = [IO.Path]::Combine($wp.work,$id,'accepted.json')
    if ([IO.File]::Exists($file)) { Read-DuetJson $file }
}
# The files of every accepted claim that has not run out. Empty when Duet's work is off.
function Get-DirectDuetFiles($root) {
    $path=[IO.Path]::Combine($root,'.worker-state','direct','active.json')
    if([IO.File]::Exists($path)){
        $c=[IO.File]::ReadAllText($path) | ConvertFrom-Json -ErrorAction Stop
        if([long]$c.Until -gt [DateTime]::UtcNow.Ticks){$c.Files}
    }
}
function Get-DuetClaimedFiles($root) {
    Get-DirectDuetFiles $root
    try {
        $config = Get-DuetConfig $root
        if ($config.State -ne 'on' -or !$config.Developer) { return @() }
        $wp = Get-DuetWorkPaths $root
        if (![IO.Directory]::Exists($wp.work)) { return @() }
        $now = Get-DuetNow
        @(foreach ($dir in [IO.Directory]::GetDirectories($wp.work)) {
            $accepted = Read-DuetJson ([IO.Path]::Combine($dir,'accepted.json'))
            if ($accepted -and (Get-DuetTime $accepted.Expires) -gt $now) { @($accepted.Files) }
        })
    } catch { @() }
}
# For the writer's prompt: what not to touch now.
function Get-DuetClaimNote($root) {
    $files = @(Get-DuetClaimedFiles $root)
    if ($files.Count) { "Duet works on these files now; do not change them: $($files -join ', ')." }
}
# Nothing, or why the writer's change has to give back files that Duet claimed. Relay checks it before the build.
function Test-DuetOverlap($root) {
    $claimed = @(Get-DuetClaimedFiles $root)
    if (!$claimed.Count) { return }
    $ErrorActionPreference = 'Continue'
    $changed = @(& git.exe -C $root -c core.quotepath=false status --porcelain --untracked-files=all 2>$null | ForEach-Object { $_.Substring(3) -split ' -> ' } | ForEach-Object { $_.Trim('"') })
    if ($LASTEXITCODE) { return 'Cannot check the files against Duet claims.' }
    $both = @($changed | Where-Object { $claimed -contains $_ })
    if ($both.Count) { "Duet has claimed these files, so this unit must not change them: $($both -join ', '). Put them back as they were and do the rest without them." }
}
# Claims and their end. Called by Sync-DuetWork. Returns lines for the log.
function Sync-DuetClaims($root,$config,$wp) {
    $said = @()
    $now = Get-DuetNow
    $lines = @(Get-DuetTaskLines $root)
    # Accepted claims that ran out, or whose line is gone, end. Their files are free again.
    foreach ($dir in [IO.Directory]::GetDirectories($wp.work)) {
        $id = [IO.Path]::GetFileName($dir)
        $accepted = Read-DuetJson ([IO.Path]::Combine($dir,'accepted.json'))
        $why = if (!$accepted) { 'unreadable claim' }
            elseif ((Get-DuetTime $accepted.Expires) -le $now) { "the claim ran out after $($config.DevClaimHours) hours" }
            elseif ($lines -notcontains "$($accepted.Line)") { 'its line is no longer in units.txt' }
        if ($why) { Write-DuetResult $wp $id expired $why; Move-DuetWorkArchive $wp $id expired; $said += "task $id ended: $why" }
    }
    $taken = @(Get-DirectDuetFiles $root) + @(foreach ($dir in [IO.Directory]::GetDirectories($wp.work)) { @((Read-DuetJson ([IO.Path]::Combine($dir,'accepted.json'))).Files) })
    $active = @([IO.Directory]::GetDirectories($wp.work)).Count
    # Use queue order on every filesystem. A second task must not preempt an earlier one.
    $rank = @{}
    for ($i=0; $i -lt $lines.Count; $i++) {
        $taskId = Get-DuetTaskId $lines[$i]
        if (!$rank.ContainsKey($taskId)) { $rank[$taskId]=$i }
    }
    $ordered = @([IO.Directory]::GetFiles($wp.claims,'*.json') | Sort-Object {
        $key = [IO.Path]::GetFileNameWithoutExtension($_)
        if ($rank.ContainsKey($key)) { $rank[$key] } else { [int]::MaxValue }
    }, { $_ })
    foreach ($file in $ordered) {
        $id = [IO.Path]::GetFileNameWithoutExtension($file)
        if ([IO.Directory]::Exists([IO.Path]::Combine($wp.work,$id))) { continue }
        $c = Read-DuetJson $file
        $files = @(if ($c) { @($c.Files) | ForEach-Object { "$_" } })
        $why = if (!$c -or $id -notmatch '^[a-f0-9]{16}$' -or "$($c.TaskId)" -cne $id) { 'unreadable claim' }
            elseif ("$($c.ClaimedBy)" -cne 'duet' -or "$($c.ClaimTicket)" -notmatch '^[a-f0-9]{32}$' -or "$($c.ClaimedAt)" -notmatch '^\d{8}T\d{6}Z$') { 'claim fields are wrong' }
            elseif (!(Get-DuetTime $c.ClaimedAt) -or (Get-DuetTime $c.ClaimedAt) -gt $now.AddMinutes(5) -or (Get-DuetTime $c.ClaimedAt).AddHours($config.DevClaimHours) -le $now) { 'claim time is outside the task window' }
            elseif (!(Test-DuetSigned $config.Key (Get-DuetClaimPayload $c) $c.Signature)) { 'the signature does not match the released key of Duet' }
            elseif ((Get-DuetTaskId "$($c.Line)") -cne $id -or $lines -notcontains "$($c.Line)") { 'no such @duet line in units.txt' }
            elseif (!$files.Count -or $files.Count -gt $config.MaxClaimFiles) { "a claim names 1 to $($config.MaxClaimFiles) files" }
            elseif (@($files | Where-Object { !(Test-DuetPath $_) }).Count) { "Duet may not change $(@($files | Where-Object { !(Test-DuetPath $_) }) -join ', ')" }
            elseif (@($files | Select-Object -Unique).Count -ne $files.Count) { 'a file is named twice' }
            elseif (@($files | Where-Object { $taken -contains $_ }).Count) { "already claimed: $(@($files | Where-Object { $taken -contains $_ }) -join ', ')" }
            elseif ($active -ge $config.MaxDevTasks) { 'Duet already works on as many tasks as allowed' }
        if ($why) { Write-DuetResult $wp $id refused $why; Move-DuetWorkArchive $wp $id refused; $said += "claim $id refused: $why"; continue }
        try {
            $head = "$(& git.exe -C $root rev-parse HEAD 2>$null)".Trim()
            if ($LASTEXITCODE -or $head -notmatch '^[a-f0-9]{40}$') { throw 'no HEAD' }
            $dir = [IO.Path]::Combine($wp.work,$id)
            foreach ($side in 'base','edit') {
                foreach ($path in $files) {
                    $bytes = Get-DuetBlob $root $head $path
                    if ($null -eq $bytes) { continue } # a new file
                    $to = [IO.Path]::Combine($dir,$side,($path -replace '/',[IO.Path]::DirectorySeparatorChar))
                    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))
                    [IO.File]::WriteAllBytes($to,$bytes)
                }
            }
            $accepted = [ordered]@{ TaskId=$id; Line="$($c.Line)"; Files=$files; Base=$head; ClaimTicket="$($c.ClaimTicket)"; Accepted=(Format-DuetTime $now); Expires=(Format-DuetTime $now.AddHours($config.DevClaimHours)) }
            [void][IO.Directory]::CreateDirectory([IO.Path]::Combine($dir,'edit'))
            New-DuetFile ([IO.Path]::Combine($dir,'accepted.json')) ($accepted | ConvertTo-Json)
            Write-DuetResult $wp $id accepted "Edit only work\$id\edit, until $($accepted.Expires)."
            $taken += $files; $active++
            $said += "task $id accepted for Duet: $($files -join ', ')"
        } catch { $said += "claim $id not accepted yet: $($_.Exception.Message)" }
    }
    $said
}
# A file at a commit as bytes, or nothing when it is not there. Read from git, so the CRLF of this PC's working copy stays out.
function Get-DuetBlob($root,$commit,$path) {
    $psi = New-Object Diagnostics.ProcessStartInfo
    $psi.FileName = if ($IsLinux -or $IsMacOS) { 'git' } else { 'git.exe' }
    $psi.Arguments = "-C `"$root`" cat-file blob `"${commit}:$path`""
    $psi.UseShellExecute = $false; $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true; $psi.CreateNoWindow = $true
    $process = [Diagnostics.Process]::Start($psi)
    try {
        $errors = $process.StandardError.ReadToEndAsync()
        $memory = New-Object IO.MemoryStream
        $process.StandardOutput.BaseStream.CopyTo($memory)
        $process.WaitForExit(); $null = $errors.Result
        if ($process.ExitCode) { return }
        ,$memory.ToArray()
    } finally { $process.Dispose() }
}
# The ready task that can be brought in now, checked, or nothing. Bad ones are refused with their reason.
function Get-DuetReady($root,$config,$wp) {
    foreach ($file in @([IO.Directory]::GetFiles($wp.ready,'*.json') | Sort-Object { [IO.File]::GetLastWriteTimeUtc($_) })) {
        $id = [IO.Path]::GetFileNameWithoutExtension($file)
        $r = Read-DuetJson $file
        $accepted = Get-DuetAccepted $wp $id
        $edit = [IO.Path]::Combine($wp.work,$id,'edit')
        $deleted = @(if ($r) { @($r.Deleted) | Where-Object { $_ } | ForEach-Object { "$_" } })
        $edits = @(if ($r) { @($r.Edits) | Where-Object { $_ } })
        $files = @(if ($accepted) { @($accepted.Files) | ForEach-Object { "$_" } })
        $extra = @(if ([IO.Directory]::Exists($edit)) { [IO.Directory]::GetFiles($edit,'*','AllDirectories') | ForEach-Object { $_.Substring($edit.Length + 1) -replace '\\','/' } | Where-Object { $files -notcontains $_ } })
        $why = if (!$r -or "$($r.TaskId)" -cne $id) { 'unreadable' }
            elseif (!$accepted) { 'no accepted claim for it' }
            elseif ("$($r.ClaimTicket)" -cne "$($accepted.ClaimTicket)") { 'it belongs to another claim' }
            elseif ("$($r.ReadyAt)" -notmatch '^\d{8}T\d{6}Z$' -or !(Get-DuetTime $r.ReadyAt) -or (Get-DuetTime $r.ReadyAt) -gt (Get-DuetNow).AddMinutes(5)) { 'ReadyAt is wrong' }
            elseif (!(Test-DuetSigned $config.Key (Get-DuetReadyPayload $r) $r.Signature)) { 'the signature does not match the released key of Duet' }
            elseif ("$($r.Done)".Trim().Length -lt 5 -or "$($r.Done)$($r.Rest)" -match '[\r\n"]' -or "$($r.Done)$($r.Rest)" -match '(?i)team\s*:|write\s*=|review\s*=') { 'Done and Rest are one line each, without quotes or Team, write= or review=' }
            elseif ($extra.Count) { "edit\ holds files that were not claimed: $($extra -join ', ')" }
            elseif (@($deleted | Where-Object { $files -notcontains $_ }).Count) { 'it deletes a file that was not claimed' }
            elseif (@($edits | Where-Object { $script:duetShared -notcontains "$($_.File)" -or !"$($_.New)".Trim() -or "$($_.Old)$($_.New)" -match '[\r\n]' }).Count) { 'line edits are only one line each, in STATUS, backlog or COVERAGE' }
            elseif ((Get-DuetManifest $edit $files $deleted $edits | ForEach-Object { Get-DuetSha256Bytes (Get-DuetText $_) }) -cne "$($r.ManifestSha256)") { 'the files in edit\ are not the ones Duet signed' }
        if ($why) { Write-DuetResult $wp $id refused "Ready refused: $why"; Move-DuetWorkArchive $wp $id 'ready-refused'; continue }
        # Another unit changed a claimed file since the base: Duet has to start that task again from the present files.
        $ErrorActionPreference = 'Continue'
        $since = @(& git.exe -C $root -c core.quotepath=false diff --name-only "$($accepted.Base)" HEAD 2>$null)
        $moved = @($files | Where-Object { $since -contains $_ })
        if ($LASTEXITCODE -or $moved.Count) {
            Write-DuetResult $wp $id stale "These files changed since your base $($accepted.Base.Substring(0,8)): $($moved -join ', '). Claim the task again."
            Move-DuetWorkArchive $wp $id stale; continue
        }
        return [pscustomobject]@{ Id=$id; File=$file; Ready=$r; Accepted=$accepted; Edit=$edit; Files=$files; Deleted=$deleted; Edits=$edits }
    }
}
# Puts a ready task into this folder. Nothing: done; otherwise why it could not be done (nothing is left half done by Relay's undo).
function Install-DuetTask($root,$task) {
    foreach ($path in $task.Files) {
        $to = [IO.Path]::Combine($root,($path -replace '/',[IO.Path]::DirectorySeparatorChar))
        $from = [IO.Path]::Combine($task.Edit,($path -replace '/',[IO.Path]::DirectorySeparatorChar))
        if ($task.Deleted -contains $path) { if ([IO.File]::Exists($to)) { [IO.File]::Delete($to) }; continue }
        if (![IO.File]::Exists($from)) { continue } # claimed, left as it was
        $base = [IO.Path]::Combine($root,'.worker-state','duet','dev','work',$task.Id,'base',($path -replace '/',[IO.Path]::DirectorySeparatorChar))
        if ([IO.File]::Exists($base) -and (Get-DuetSha256Bytes ([IO.File]::ReadAllBytes($base))) -ceq (Get-DuetSha256Bytes ([IO.File]::ReadAllBytes($from)))) { continue } # not changed
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))
        [IO.File]::Copy($from,$to,$true)
    }
    foreach ($edit in $task.Edits) {
        $file = [IO.Path]::Combine($root,("$($edit.File)" -replace '/',[IO.Path]::DirectorySeparatorChar))
        $text = if ([IO.File]::Exists($file)) { [IO.File]::ReadAllText($file) } else { '' }
        $eol = if ($text -match "`r`n") { "`r`n" } else { "`n" }
        $lines = [Collections.Generic.List[string]]@($text -split "`r?`n")
        if ("$($edit.Old)") {
            $at = @(for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i] -ceq "$($edit.Old)") { $i } })
            if ($at.Count -ne 1) { return "The line to replace in $($edit.File) is there $($at.Count) times, not once: $($edit.Old)" }
            $lines[$at[0]] = "$($edit.New)"
        } else {
            if ($lines.Count -and $lines[$lines.Count - 1] -eq '') { $lines.Insert($lines.Count - 1,"$($edit.New)") } else { $lines.Add("$($edit.New)") }
        }
        [IO.File]::WriteAllText($file,($lines -join $eol),(New-Object Text.UTF8Encoding $false))
    }
}
# A task can wait across a fetch or build. Read the live policy at both boundaries.
function Assert-DuetTaskCurrent($root,$wp,$task,$config) {
    $current = Get-DuetConfig $root
    if ($current.State -ne 'on' -or !$current.Developer -or $current.Key -cne $config.Key) { throw 'Developer approval is no longer current' }
    $a = Get-DuetAccepted $wp $task.Id
    if (!$a -or $a.ClaimTicket -cne $task.Accepted.ClaimTicket -or $a.Base -cne $task.Accepted.Base -or
        $a.Line -cne $task.Accepted.Line -or ($a.Files -join ';') -cne ($task.Files -join ';') -or
        $a.Expires -cne $task.Accepted.Expires -or (Get-DuetTime $a.Expires) -le (Get-DuetNow) -or
        @(Get-DuetTaskLines $root) -cnotcontains $a.Line) { throw 'The task was withdrawn or its claim expired' }
    $since = @(& git.exe -C $root -c core.quotepath=false diff --no-renames --name-only $a.Base HEAD 2>$null)
    if ($LASTEXITCODE -or @($task.Files | Where-Object { $since -contains $_ }).Count) { throw 'The base of the claimed files changed' }
    $snapshot = Get-DuetManifest $task.Edit $task.Files $task.Deleted $task.Edits
    if ((Get-DuetSha256Bytes (Get-DuetText $snapshot)) -cne $task.Ready.ManifestSha256) { throw 'The task changed during handoff' }
}
# Relay's step before each unit of its own (Relay.ps1 calls it with its Invoke-Work, Test-Unit and Say).
# True: a task of Duet was brought in, saved or not. Never waits for Duet.
function Invoke-DuetIntegration($root) {
    $config = Get-DuetConfig $root
    if ($config.State -ne 'on' -or !$config.Developer) { return $false }
    $wp = Get-DuetWorkPaths $root
    foreach ($place in 'claims','work','ready','results','archive') { [void][IO.Directory]::CreateDirectory($wp[$place]) }
    foreach ($line in @(Sync-DuetClaims $root $config $wp)) { Say "Duet: $line" }
    $task = Get-DuetReady $root $config $wp
    if (!$task) { return $false }
    # Defer the handoff to a later round during an active release.
    $probe = Open-ReleaseLock $root -Once
    if (!$probe) { Say 'Duet task deferred while the release lock is held.'; return $false }
    $probe.Dispose()
    $unit = "$($task.Accepted.Line)" -replace '^@duet ',''
    $answer = Invoke-Work begin -Agent duet -Text $unit
    if ($answer -notmatch '(?m)^STARTED') { Say "Duet: $answer"; return $false }
    try { Assert-DuetTaskCurrent $root $wp $task $config }
    catch {
        $reason = $_.Exception.Message
        Say (Invoke-Work finish -Agent duet -Text 'nothing')
        Write-DuetResult $wp $task.Id deferred $reason
        return $false
    }
    $why = $null
    try {
        $why = Install-DuetTask $root $task
        if (!$why) {
            $ErrorActionPreference = 'Continue'
            $changed = @(& git.exe -C $root -c core.quotepath=false status --porcelain --untracked-files=all 2>$null | ForEach-Object { $_.Substring(3) -split ' -> ' } | ForEach-Object { $_.Trim('"') })
            if ($LASTEXITCODE) { throw 'Cannot verify the list of changed files' }
            $outside = @($changed | Where-Object { $task.Files -notcontains $_ -and $script:duetShared -notcontains $_ })
            if ($outside.Count) { $why = "It changed files it did not claim: $($outside -join ', ')" }
            elseif (!$changed.Count) { $why = 'It changes nothing.' }
        }
        if (!$why) { $why = Test-Unit }
        if (!$why) { Assert-DuetTaskCurrent $root $wp $task $config }
    } catch { $why = "Relay could not bring it in: $($_.Exception.Message)" }
    if ($why) {
        $why = ("$why" -replace '\s+',' ').Trim(); $why = $why.Substring(0,[Math]::Min(3000,$why.Length))
        Say "Duet's task $($task.Id) did not pass: $why"
        Say (Invoke-Work undo -Agent duet -Text "Duet: $($why.Substring(0,[Math]::Min(300,$why.Length)))")
        Say (Invoke-Work finish -Agent duet -Text 'nothing')
        Write-DuetResult $wp $task.Id failed $why
        [IO.File]::Move($task.File,[IO.Path]::Combine($wp.archive,"$($task.Id)-$((Get-DuetNow).ToString('yyyyMMddHHmmssfff'))-ready-failed.json"))
        return $true
    }
    $done = "$($task.Ready.Done)".Trim()
    $prior = "$(& git.exe -C $root rev-parse HEAD)".Trim()
    $answer = Invoke-Work finish -Agent duet -Text $done -Writer duet -Review pending -RelayTested $script:testedPins
    Say $answer
    if ($answer -match '(?m)^SAVED') {
        $line = "$($task.Accepted.Line)"
        Edit-BotLines ([IO.Path]::Combine($root,'.worker-state','units.txt')) { param($lines) $lines | Where-Object { $_ -cne $line } }
        $rest = "$($task.Ready.Rest)".Trim()
        if ($rest) { Edit-BotLines ([IO.Path]::Combine($root,'.worker-state','units.txt')) { param($lines) $lines; "@duet $unit [rest: $($rest -replace '[\r\n]+',' ')]" } }
        Write-DuetResult $wp $task.Id saved $answer
        Move-DuetWorkArchive $wp $task.Id saved
    } else {
        $after = "$(& git.exe -C $root rev-parse HEAD)".Trim()
        if (!$LASTEXITCODE -and $prior -match '^[0-9a-f]{40}$' -and $prior -ceq $after -and $answer -match '(?m)^STOP:') {
            Say (Invoke-Work undo -Agent duet -Text 'Duet checkpoint refused before commit')
            Say (Invoke-Work finish -Agent duet -Text 'nothing')
        }
        Write-DuetResult $wp $task.Id failed "Check the checkpoint before retrying: $answer"
        [IO.File]::Move($task.File,[IO.Path]::Combine($wp.archive,"$($task.Id)-$((Get-DuetNow).ToString('yyyyMMddHHmmssfff'))-ready-failed.json"))
    }
    $true
}
