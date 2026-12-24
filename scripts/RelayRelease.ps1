# Relay holds this handle during staged writes and publication. The watcher only tries once per tick.
function Open-ReleaseLock($root, [switch]$Once) {
    do {
        try { return [IO.File]::Open("$root\.worker-state\release.lock",'OpenOrCreate','ReadWrite','None') }
        catch [IO.IOException] { if ($Once) { return }; Start-Sleep -Milliseconds 250 }
    } while ($true)
}
function Get-ReleaseHash($path) {
    $stream = [IO.File]::OpenRead($path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
    finally { $sha.Dispose(); $stream.Dispose() }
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
function Save-Release($root,[ValidatePattern('^[a-f0-9]{40}$')]$commit) {
    $ErrorActionPreference = 'Stop'
    $dir = "$root\.worker-state"
    $marker = "$dir\release.txt"
    $previous = if ([IO.File]::Exists($marker)) { [IO.File]::ReadAllText($marker) }
    if ($previous -eq $commit) { return }
    [IO.Directory]::Move("$dir\release-tested","$dir\release-$commit")
    [IO.File]::WriteAllText("$marker.tmp",$commit)
    if ($previous) {
        [IO.File]::Replace("$marker.tmp",$marker,"$marker.bak")
        Remove-ReleaseFolder $root "$dir\release-$previous"
    } else { [IO.File]::Move("$marker.tmp",$marker) }
}
function Assert-Release($path,$pins) {
    foreach ($p in $pins.PSObject.Properties) {
        if ((Get-ReleaseHash "$path\$($p.Name)") -ne $p.Value) { throw "Release pin mismatch $($p.Name)" }
    }
}
function Assert-ProgramPins($path) {
    $native = "$path\ClassicEvolution.Native"
    $receipt = [IO.File]::ReadAllText("$native\Build.Result.json") | ConvertFrom-Json
    $files = @{
        game='ClassicEvolution.Native\Albetros.Game.exe'; login='ClassicEvolution.Native\Albetros.Login.exe'
        server='ClassicEvolution.Native\ClassicEvolution.Server.exe'; bot='ClassicEvolution.Native\ClassicEvolution.Bot.exe'
        launcher='ClassicEvolution.Launcher\ClassicEvolution.Launcher.exe'
        botWindow='ClassicEvolution.BotWindow\ClassicEvolution.BotWindow.exe'
    }
    foreach ($key in $files.Keys) {
        if ((Get-ReleaseHash "$path\$($files[$key])") -ne $receipt.($key+'Sha256')) { throw "Program pin mismatch $key" }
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
        $hash = Get-ReleaseHash "$native\$($runtime[$key])"
        if (!$generated.Contains($key+'="'+$hash+'"')) { throw "Runtime pin mismatch $key" }
    }
}
function Restore-Release($root,$client) {
    $dir = "$root\.worker-state"
    $undo = "$dir\release-undo"
    if (![IO.Directory]::Exists("$dir\release-old")) { return }
    if ([IO.Directory]::Exists("$root\build")) {
        [IO.Directory]::Move("$root\build","$dir\release-new")
    }
    foreach ($file in [IO.Directory]::EnumerateFiles($undo,'*','AllDirectories')) {
        $target = "$client\" + $file.Substring($undo.Length+1)
        if ($target.EndsWith('.absent')) { [IO.File]::Delete($target.Substring(0,$target.Length-7)) }
        elseif ((Get-ReleaseHash $file) -ne (Get-ReleaseHash $target)) { [IO.File]::Copy($file,$target,$true) }
    }
    [IO.Directory]::Move("$dir\release-old","$root\build")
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
        if ([IO.File]::Exists("$dir\installing")) {
            Restore-Release $root $client
            [IO.File]::Delete("$dir\installing")
        }
        foreach ($name in 'old','new','undo') { Remove-ReleaseFolder $root "$dir\release-$name" }
        $pins = [IO.File]::ReadAllText("$source\pins.json") | ConvertFrom-Json
        Assert-Release $source $pins
        $before = [IO.File]::ReadAllText("$source\Client\before.json") | ConvertFrom-Json
        $writes = @{}
        foreach ($p in $before.PSObject.Properties) {
            $name = $p.Name
            if ($name -notmatch '^[\w-]+\.(ini|dat)$') { throw 'Invalid INI name' }
            $rel = "Client\ini\$name"
            $own = "owner-ini\$name"
            $actual = Get-ReleaseHash "$client\$rel"
            if ($actual -eq $pins.$rel) { continue }
            if ($actual -ne $p.Value) { throw "Client changed since checks: $name" }
            if (![IO.File]::Exists("$client\$own") -or $name -notin 'Shop.dat','emoneyshopv2.ini') {
                $writes[$own] = "$client\$rel"
            }
            $writes[$rel] = "$source\$rel"
        }
        [void][IO.Directory]::CreateDirectory($undo)
        foreach ($p in $pins.PSObject.Properties) {
            $rel = $p.Name
            if ($rel -like 'Client\*') { continue }
            if ($rel -match '\.(cfg|cfg\.xml|dpapi|config)$|\\(update-key|new-generation-local)\.txt$' -and [IO.File]::Exists("$live\$rel")) { continue }
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$next\$rel"))
            [IO.File]::Copy("$source\$rel","$next\$rel")
        }
        if (& $busy) { return }
        [IO.File]::WriteAllText("$dir\installing",$commit)
        try {
            [IO.Directory]::Move($live,"$dir\release-old")
            if (& $busy) { throw 'Program opened during promotion' }
            foreach ($file in [IO.Directory]::EnumerateFiles("$dir\release-old",'*','AllDirectories')) {
                $rel = $file.Substring("$dir\release-old\".Length)
                if ([IO.File]::Exists("$next\$rel")) {
                    [IO.File]::Open($file,'Open','Read','None').Dispose()
                    continue
                }
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$next\$rel"))
                [IO.File]::Copy($file,"$next\$rel")
            }
            # Back up the owner's originals before replacing any client file.
            foreach ($rel in ($writes.Keys | Sort-Object -Descending)) {
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$client\$rel"))
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$undo\$rel"))
                $part = "$dir\release-client.tmp"
                [IO.File]::Copy($writes[$rel],$part,$true)
                if ([IO.File]::Exists("$client\$rel")) {
                    [IO.File]::Replace($part,"$client\$rel","$undo\$rel")
                } else {
                    [IO.File]::WriteAllText("$undo\$rel.absent",'')
                    [IO.File]::Move($part,"$client\$rel")
                }
            }
            foreach ($name in $before.PSObject.Properties.Name) {
                $rel = "Client\ini\$name"
                if ((Get-ReleaseHash "$client\$rel") -ne $pins.$rel) { throw "Client pin mismatch $name" }
            }
            $programs = $pins.PSObject.Properties | Where-Object Name -NotLike 'Client\*'
            $installed = @{}
            foreach ($p in $programs) { $installed[$p.Name] = $p.Value }
            Assert-Release $next ([pscustomobject]$installed)
            if ($pins.'ClassicEvolution.Native\Build.Result.json') { Assert-ProgramPins $next }
            [IO.Directory]::Move($next,$live)
            Assert-Release $live ([pscustomobject]$installed)
            if ($pins.'ClassicEvolution.Native\Build.Result.json') { Assert-ProgramPins $live }
            [IO.File]::Delete($marker)
        } catch { Restore-Release $root $client; throw }
        finally { if (![IO.Directory]::Exists("$dir\release-old") -or ![IO.File]::Exists($marker)) { [IO.File]::Delete("$dir\installing") } }
        foreach ($path in "$dir\release-old",$undo,$source) { Remove-ReleaseFolder $root $path }
    } finally { $guard.Dispose() }
}
