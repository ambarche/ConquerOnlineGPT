# Relay holds this handle during staged writes and publication. The watcher only tries once per tick.
function Open-ReleaseLock($root, [switch]$Once) {
    do {
        try { return [IO.File]::Open("$root\.worker-state\release.lock",'OpenOrCreate','ReadWrite','None') }
        catch [IO.IOException] { if ($Once) { return }; Start-Sleep -Milliseconds 250 }
    } while ($true)
}
function Get-ReleaseHash($path,$held) {
    $stream = if ($held -and $held.ContainsKey($path)) { $held[$path].Position = 0; $held[$path] } else { [IO.File]::OpenRead($path) }
    $sha = [Security.Cryptography.SHA256]::Create()
    try { [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
    finally { $sha.Dispose(); if (!$held -or !$held.ContainsKey($path)) { $stream.Dispose() } }
}
function Remove-ReleaseFolder($root,$path) {
    $parent = [IO.Path]::GetFullPath("$root\.worker-state")
    if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($path)) -ne $parent -or
        [IO.Path]::GetFileName($path) -notmatch '^release-(old|new|undo|tested|[a-f0-9]{40})$') { throw 'Invalid release folder' }
    if ([IO.Directory]::Exists($path)) { [IO.Directory]::Delete($path,$true) }
}
function Copy-TestedRelease($root) {
    $ErrorActionPreference = 'Stop'
    $dir = "$root\.worker-state"
    $from = "$root\build-next"
    $to = "$dir\release-tested"
    Remove-ReleaseFolder $root $to
    $pins = @{}
    # Only built files. Logs, display preferences, locks and client records belong to the live folder.
    foreach ($folder in 'ClassicEvolution.Native','ClassicEvolution.Launcher','ClassicEvolution.BotWindow','Client') {
        foreach ($file in [IO.Directory]::EnumerateFiles("$from\$folder",'*','AllDirectories')) {
            $rel = $file.Substring($from.Length+1)
            if ($rel -match '\\[^\\]+\.log$|\\(display|client-process(-2)?|launcher-preferences)\.txt$|\.lock$') { continue }
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$to\$rel"))
            [IO.File]::Copy($file,"$to\$rel")
            $pins[$rel] = Get-ReleaseHash $file
        }
    }
    [IO.File]::WriteAllText("$to\pins.json",($pins | ConvertTo-Json -Compress))
    Get-ReleaseHash "$to\pins.json"
}
# What waits for a check or a repair: RelayReview.ps1.
function Save-Release($root,[ValidatePattern('^[a-f0-9]{40}$')]$commit,[switch]$Staged) {
    $ErrorActionPreference = 'Stop'
    $dir = "$root\.worker-state"
    $marker = "$dir\release.txt"
    $previous = if ([IO.File]::Exists($marker)) { [IO.File]::ReadAllText($marker) }
    if ($previous -eq $commit) { return }
    if (!$Staged) { [IO.Directory]::Move("$dir\release-tested","$dir\release-$commit") }
    [IO.File]::WriteAllText("$marker.tmp",$commit)
    if ($previous) {
        [IO.File]::Replace("$marker.tmp",$marker,"$marker.bak")
        Remove-ReleaseFolder $root "$dir\release-$previous"
    } else { [IO.File]::Move("$marker.tmp",$marker) }
}
function Assert-Release($path,$pins,$held) {
    foreach ($p in $pins.PSObject.Properties) {
        if ((Get-ReleaseHash "$path\$($p.Name)" $held) -ne $p.Value) { throw "Release pin mismatch $($p.Name)" }
    }
}
function Assert-ProgramPins($path,$held) {
    $native = "$path\ClassicEvolution.Native"
    $receipt = [IO.File]::ReadAllText("$native\Build.Result.json") | ConvertFrom-Json
    $files = @{
        game='ClassicEvolution.Native\Albetros.Game.exe'; login='ClassicEvolution.Native\Albetros.Login.exe'
        server='ClassicEvolution.Native\ClassicEvolution.Server.exe'; bot='ClassicEvolution.Native\ClassicEvolution.Bot.exe'
        launcher='ClassicEvolution.Launcher\ClassicEvolution.Launcher.exe'
        botWindow='ClassicEvolution.BotWindow\ClassicEvolution.BotWindow.exe'
    }
    foreach ($key in $files.Keys) {
        if ((Get-ReleaseHash "$path\$($files[$key])" $held) -ne $receipt.($key+'Sha256')) { throw "Program pin mismatch $key" }
    }
    $runtime = @{
        GameExe='Albetros.Game.exe'; LoginExe='Albetros.Login.exe'
        SharedConfig="config_$env:COMPUTERNAME.cfg"; SharedConfigXml="$env:COMPUTERNAME.cfg.xml"
        GameExeConfig='Albetros.Game.exe.config'; LoginExeConfig='Albetros.Login.exe.config'
        ApprovedClientManifest='..\ClassicEvolution.Launcher\original-client-manifest.txt'
    }
    foreach ($name in 'Albetros.Core.dll','Albetros.Encryption.dll','MySqlHandler.dll','DMapLoader.dll','BouncyCastle.Cryptography.dll','Client-Address.ps1') {
        $runtime[($name -replace '[^a-z0-9]','')] = $name
    }
    $generated = [IO.File]::ReadAllText("$native\RuntimePins.Generated.cs")
    foreach ($key in $runtime.Keys) {
        $hash = Get-ReleaseHash "$native\$($runtime[$key])" $held
        if (!$generated.Contains($key+'="'+$hash+'"')) { throw "Runtime pin mismatch $key" }
    }
}
# Every program in build, held so that nobody can start it.
function Open-ReleasePrograms($live) {
    $held = @{}
    try { foreach ($file in [IO.Directory]::GetFiles($live,'*.exe','AllDirectories')) { $held[$file] = [IO.File]::Open($file,'Open','ReadWrite','None') } }
    catch { Close-ReleaseFiles $held; throw }
    $held
}
function Close-ReleaseFiles($held) {
    foreach ($stream in @($held.Values)) { $stream.Dispose() }
    $held.Clear()
}
function Copy-ReleaseFile($from,$to,$held) {
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))
    if (!$held.ContainsKey($from)) { [IO.File]::Copy($from,$to,$true); return }
    $out = [IO.File]::Create($to)
    try { $held[$from].Position = 0; $held[$from].CopyTo($out) } finally { $out.Dispose() }
}
function Set-ReleaseFile($from,$to,$held) {
    # A program that is new is held from its first byte on, like the others.
    if ($to.EndsWith('.exe') -and !$held.ContainsKey($to)) {
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))
        $held[$to] = [IO.File]::Open($to,'OpenOrCreate','ReadWrite','None')
    }
    if ($held.ContainsKey($to)) {
        $bytes = [IO.File]::ReadAllBytes($from)
        $held[$to].SetLength(0)
        $held[$to].Write($bytes,0,$bytes.Length)
        $held[$to].Flush($true)
        return
    }
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))
    [IO.File]::Copy($from,$to,$true)
}
# Brings back what an interrupted or failed update has replaced. release-new names the files, release-old holds the ones of before.
# A file that is neither the new nor the old one was changed by somebody since: a copy of it is kept in release-kept.
function Restore-Release($root,$client,$held) {
    $dir = "$root\.worker-state"
    if (![IO.File]::Exists("$dir\installing")) { if ($held) { Close-ReleaseFiles $held }; return }
    if (!$held -or !$held.Count) { $held = Open-ReleasePrograms "$root\build" }
    try {
        $commit = [IO.File]::ReadAllText("$dir\installing")
        $jobs = @(foreach ($file in [IO.Directory]::GetFiles("$dir\release-new",'*','AllDirectories')) {
            $rel = $file.Substring("$dir\release-new\".Length)
            [pscustomobject]@{ Target="$root\build\$rel"; New=$file; Old="$dir\release-old\$rel"; Kept="build\$rel" }
        }) + @(foreach ($file in [IO.Directory]::GetFiles("$dir\release-undo",'*','AllDirectories')) {
            $rel = $file.Substring("$dir\release-undo\".Length) -replace '\.absent$',''
            [pscustomobject]@{ Target="$client\$rel"; New="$dir\release-$commit\$rel"; Old="$dir\release-undo\$rel"; Kept="client\$rel" }
        })
        foreach ($job in $jobs) {
            $was = [IO.File]::Exists($job.Old)
            if ([IO.File]::Exists($job.Target)) {
                $now = Get-ReleaseHash $job.Target $held
                if ($was -and $now -eq (Get-ReleaseHash $job.Old)) { continue }
                if (![IO.File]::Exists($job.New) -or $now -ne (Get-ReleaseHash $job.New)) {
                    Copy-ReleaseFile $job.Target "$dir\release-kept\$(Get-Date -Format 'yyyyMMdd-HHmmss')\$($job.Kept)" $held
                }
            }
            if ($was) { Set-ReleaseFile $job.Old $job.Target $held; continue }
            if ($held.ContainsKey($job.Target)) { $held[$job.Target].SetLength(0); $held[$job.Target].Dispose(); $held.Remove($job.Target) } # empty, so it cannot be started in between
            [IO.File]::Delete($job.Target)
        }
        [IO.File]::Delete("$dir\installing")
    } finally { Close-ReleaseFiles $held }
}
function Install-Release($root,$client,$busy) {
    $ErrorActionPreference = 'Stop'
    $dir = "$root\.worker-state"
    $marker = "$dir\release.txt"
    if (![IO.File]::Exists($marker)) { return }
    $guard = Open-ReleaseLock $root -Once
    if (!$guard) { return }
    try {
        if (![IO.File]::Exists($marker) -or (& $busy)) { return }
        $commit = [IO.File]::ReadAllText($marker)
        if ($commit -notmatch '^[a-f0-9]{40}$') { throw 'Invalid release marker' }
        $source = "$dir\release-$commit"
        $live = "$root\build"
        $next = "$dir\release-new"
        $undo = "$dir\release-undo"
        Restore-Release $root $client
        foreach ($name in 'old','new','undo') { Remove-ReleaseFolder $root "$dir\release-$name" }
        $pins = [IO.File]::ReadAllText("$source\pins.json") | ConvertFrom-Json
        Assert-Release $source $pins
        $before = [IO.File]::ReadAllText("$source\Client\before.json") | ConvertFrom-Json
        $writes = @{}
        # A younger build was tested before the older release came into the client. What Relay itself put there is no change of the owner.
        $oursFile = "$dir\installed-ini.json"
        $ours = if ([IO.File]::Exists($oursFile)) { [IO.File]::ReadAllText($oursFile) | ConvertFrom-Json }
        $seen = @{}
        foreach ($p in $before.PSObject.Properties) {
            $name = $p.Name
            if ($name -notmatch '^[\w-]+\.(ini|dat)$') { throw 'Invalid INI name' }
            $rel = "Client\ini\$name"
            $own = "owner-ini\$name"
            $actual = Get-ReleaseHash "$client\$rel"
            if ($actual -eq $pins.$rel) { continue }
            if ($actual -ne $p.Value -and $actual -ne $ours.$name) { throw "Client changed since checks: $name" }
            $seen[$name] = $actual
            if (![IO.File]::Exists("$client\$own") -or ($name -notin 'Shop.dat','emoneyshopv2.ini','Cn_Res.ini','StrRes.ini' -and $actual -ne $ours.$name)) {
                $writes[$own] = "$client\$rel"
            }
            $writes[$rel] = "$source\$rel"
        }
        [void][IO.Directory]::CreateDirectory($undo)
        $local = @{}
        foreach ($p in $pins.PSObject.Properties) {
            $rel = $p.Name
            if ($rel -like 'Client\*') { continue }
            if ($rel -match '\.(cfg|cfg\.xml|dpapi|config)$|\\(update-key|new-generation-local)\.txt$' -and [IO.File]::Exists("$live\$rel")) { $local[$rel] = $p.Value; continue }
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$next\$rel"))
            [IO.File]::Copy("$source\$rel","$next\$rel")
        }
        # What belongs to this PC stays and must be what the programs were tested with.
        Assert-Release $live ([pscustomobject]$local)
        if (& $busy) { return }
        # The folder build stays where it is: an Explorer window or a program that stands in it would forbid to rename it.
        # Every program is held until its new bytes are in it, so nobody can start a half of two versions.
        $held = @{}
        try {
            $held = Open-ReleasePrograms $live
            foreach ($file in [IO.Directory]::GetFiles($live,'*','AllDirectories')) {
                if (!$held.ContainsKey($file)) { [IO.File]::Open($file,'Open','Read','None').Dispose() }
            }
            [void][IO.Directory]::CreateDirectory("$dir\release-old")
            $fresh = [IO.Directory]::GetFiles($next,'*','AllDirectories')
            foreach ($file in $fresh) {
                $rel = $file.Substring("$next\".Length)
                if (![IO.File]::Exists("$live\$rel")) { continue }
                Copy-ReleaseFile "$live\$rel" "$dir\release-old\$rel" $held
            }
            [IO.File]::WriteAllText("$dir\installing",$commit)
            foreach ($file in $fresh) { Set-ReleaseFile $file ("$live\" + $file.Substring("$next\".Length)) $held }
            # Back up the owner's originals before replacing any client file.
            foreach ($rel in ($writes.Keys | Sort-Object -Descending)) {
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$client\$rel"))
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$undo\$rel"))
                $part = "$dir\release-client.tmp"
                [IO.File]::Copy($writes[$rel],$part,$true)
                if ([IO.File]::Exists("$client\$rel")) {
                    [IO.File]::Replace($part,"$client\$rel","$undo\$rel")
                    # Changed between the check above and this moment: the owner's edit is kept aside.
                    if ($rel -like 'Client\*' -and (Get-ReleaseHash "$undo\$rel") -ne $seen[[IO.Path]::GetFileName($rel)]) {
                        Copy-ReleaseFile "$undo\$rel" "$dir\release-kept\$(Get-Date -Format 'yyyyMMdd-HHmmss')\client\$rel" $held
                    }
                } else {
                    [IO.File]::WriteAllText("$undo\$rel.absent",'')
                    [IO.File]::Move($part,"$client\$rel")
                }
            }
            foreach ($name in $before.PSObject.Properties.Name) {
                $rel = "Client\ini\$name"
                if ((Get-ReleaseHash "$client\$rel") -ne $pins.$rel) { throw "Client pin mismatch $name" }
            }
            $installed = @{}
            foreach ($p in $pins.PSObject.Properties) { if ($p.Name -notlike 'Client\*') { $installed[$p.Name] = $p.Value } }
            Assert-Release $live ([pscustomobject]$installed) $held
            if ($pins.'ClassicEvolution.Native\Build.Result.json') { Assert-ProgramPins $live $held }
            $known = @{}
            if ($ours) { foreach ($p in $ours.PSObject.Properties) { $known[$p.Name] = $p.Value } }
            foreach ($name in $before.PSObject.Properties.Name) { $known[$name] = $pins."Client\ini\$name" }
            [IO.File]::WriteAllText($oursFile,($known | ConvertTo-Json -Compress))
            [IO.File]::Delete("$dir\installing")
            [IO.File]::Delete($marker)
            Close-ReleaseFiles $held
        } catch { Restore-Release $root $client $held; throw }
        foreach ($path in "$dir\release-old",$next,$undo,$source) { Remove-ReleaseFolder $root $path }
    } finally { $guard.Dispose() }
}
