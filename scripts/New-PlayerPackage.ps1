# Run by the owner through Make-PlayerPackage.cmd, after a build. Makes the one folder that a player gets (docs\DECISION.md, part S6):
#   build\ClassicEvolution.Player\Classic Evolution   the launcher, OriginalClient (the game), how to begin, and the address when one is given
#   build\ClassicEvolution.Player\package-contents.txt   every file of it with SHA256 and size, and what was checked
# The game files are copied from the owner's client copy, which is only read. Each copy must have the hash of the list that is pinned
# in the launcher, or of the signed update that is installed. At the end the launcher of the package checks the package itself.
# Starts no game and no server, sends nothing. build\ is not in git.
param([string]$ServerAddress = '', [switch]$OnlyFunctions)
$ErrorActionPreference = 'Stop'

function Get-Sha([string]$path) {
    $sha = [Security.Cryptography.SHA256]::Create(); $file = [IO.File]::OpenRead($path)
    try { [BitConverter]::ToString($sha.ComputeHash($file)).Replace('-', '') } finally { $file.Dispose(); $sha.Dispose() }
}
# One IPv4 address or name, and :port when it is not 18766: the rule of ReadRoad in LauncherRoad.cs.
function Test-PlayerAddress([string]$address) {
    $m = [regex]::Match($address, '\A([A-Za-z0-9][A-Za-z0-9.-]{0,252})(?::([0-9]{1,5}))?\z')
    $m.Success -and $m.Groups[1].Value -notin '184.175.115.24', '169.254.68.168', '127.0.0.1', 'localhost' -and
        (-not $m.Groups[2].Success -or ([int]$m.Groups[2].Value -gt 0 -and [int]$m.Groups[2].Value -le 65535))
}
# The words of Test-ClassicEvolutionBaseline.py, as letters of one byte and of two bytes, in any case.
$serverWords = 'albetros', 'mysql', 'ce_cp03', 'password', 'dpapi', 'serverpair', 'gracefulstop', 'client-address', 'powershell', 'serverdoor'
$ownWords = 'cq gpt', 'ambaroski', 'c:\users'
function Find-Words([string]$path, [string[]]$words) {
    $latin = [Text.Encoding]::GetEncoding(28591); $text = $latin.GetString([IO.File]::ReadAllBytes($path)).ToLowerInvariant()
    foreach ($word in $words) { if ($text.Contains($word) -or $text.Contains($latin.GetString([Text.Encoding]::Unicode.GetBytes($word)))) { $word } }
    if ($path -notlike '*Server.exe' -and [regex]::IsMatch($text, '[a-z]\0:\0\\\0') -or ($path -notlike '*.exe' -and [regex]::IsMatch($text, '\b[a-z]:\\'))) { 'a path of a PC' }
}

# Copies the game to $to. $written is the rule of the launcher for files that the game writes itself; the launcher does not check
# these, so the owner's own ones (accounts, logs, characters) stay here. Returns name and hash of every file that was put there.
function Copy-PlayerGame([string]$manifest, [string]$client, [string]$written, [string]$to) {
    $wanted = New-Object 'Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
    foreach ($line in [IO.File]::ReadLines($manifest)) {
        if ($line.IndexOf('|') -ne 64) { throw 'The list of the client files is damaged. Make a new build first.' }
        $wanted.Add($line.Substring(65), $line.Substring(0, 64))
    }
    $done = New-Object 'Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
    $state = "$client\update-state"
    if ([IO.File]::Exists("$state\journal.txt") -or [IO.Directory]::Exists("$client\update-before")) { throw 'An update of the game is not finished. Open your launcher once, then make the package again.' }
    if ([IO.File]::Exists("$state\installed.txt")) {
        # The signed list goes along, so the launcher of the player knows these files; it checks the signature itself.
        $lines = [IO.File]::ReadAllText("$state\installed.txt").Split("`n")
        for ($i = 3; $i -lt $lines.Length - 2; $i++) { $part = $lines[$i].Split([char[]]'|', 3); $wanted[$part[2]] = $part[1] }
        [void][IO.Directory]::CreateDirectory("$to\update-state")
        foreach ($name in 'installed.txt', 'installed-copy.txt') { [IO.File]::Copy("$state\installed.txt", "$to\update-state\$name"); $done["update-state\$name"] = Get-Sha "$to\update-state\$name" }
    }
    foreach ($name in $wanted.Keys) {
        if ([IO.Path]::IsPathRooted($name) -or $name -match '(\A|\\)\.\.?(\\|\z)|[:/]') { throw "Not a path inside the game: $name" }
        $source = "$client\$name"; $target = "$to\$name"; $hash = $wanted[$name]
        if ($name -match $written) {
            # The player gets the list too. The build leaves these lines out; an older list still names the owner's characters.
            if ($name -notlike 'ini\*' -or $name -eq 'ini\GameSetup.ini') { throw 'The list of the client files names logs, characters or accounts of the owner. Make a new build first.' }
            # The places of the question boxes change while he plays. Only these numbers may differ from the list.
            if ($name -eq 'ini\MsgBoxEx.ini' -and @([IO.File]::ReadAllLines($source) | Where-Object { $_ -notmatch '\A\s*(\[\w+\]|BoxRect=[0-9.,-]+)?\s*\z' }).Count -eq 0) { $hash = Get-Sha $source }
        }
        if (-not [IO.File]::Exists($source)) { throw "A game file is missing: $name" }
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        [IO.File]::Copy($source, $target); [IO.File]::SetAttributes($target, 'Normal')
        if ((Get-Sha $target) -ne $hash) { throw "A game file is not the approved one: $name" }
        $done[$name] = $hash.ToUpperInvariant()
        if ($done.Count % 5000 -eq 0) { Write-Host "$($done.Count) of $($wanted.Count) game files" }
    }
    # The owner's file names his accounts. The same sections, without them; window 1024 x 768 as SaveScreenMode writes it.
    [void][IO.Directory]::CreateDirectory("$to\ini"); $target = "$to\ini\GameSetup.ini"
    [IO.File]::WriteAllText($target, ((@('[ScreenMode]', 'ScrWidth=1024', 'ScrHeight=768', 'FullScrType=1', 'ScreenModeRecord=2', '[GameMode]', 'NormalTimes=1', 'GameModeRecord=0',
        '[Group]', 'GroupRecord=0', '[Server]', 'ServerRecord=0', '[Account]', 'AccountRecord=', '[AccountList]', 'AccountNum=0') -join "`r`n") + "`r`n"), [Text.Encoding]::ASCII)
    $done['ini\GameSetup.ini'] = Get-Sha $target
    foreach ($name in 'debug', 'Log', 'screenshot') { [void][IO.Directory]::CreateDirectory("$to\$name") } # empty, as in a new game
    , $done
}

$readme = @'
CLASSIC EVOLUTION

What you need
- Windows 10 (version 1903 or newer) or Windows 11, and about 3 GB of free space.

How to begin
1. Copy this whole folder to a drive of your PC, for example to the desktop. Do not use "Program Files" or a network drive.
2. Start ClassicEvolution.Launcher.exe. It looks for updates and checks the game files. This can take some minutes the first time.
3. Press Play when the button is on. It is on when the files are right and the server answers.

Good to know
- The file server-address.txt beside the launcher holds the address of the server, in one line. If it is not there, or the
  address is a new one, ask the owner of the server for it.
- With this file Windows asks for administrator rights at Play. The launcher then gives this PC the two addresses that the game
  looks for, until the next restart of Windows. Nothing else is changed.
- Keep the launcher open while you play. The game reaches the server through it.
- Do not change, add or delete files in the folder OriginalClient. The launcher then refuses to start the game.
- Windows may say that it does not know the publisher of the launcher. Use only a copy that you got from the owner of the server.
'@

# Everything of the package in the empty folder $to. Returns name and hash of every file in it. $server is only read, to compare.
function New-PlayerFolder([string]$launcher, [string]$client, [string]$server, [string]$written, [string]$to, [string]$address) {
    if ($address -and -not (Test-PlayerAddress $address)) { throw 'The address must be one IPv4 address or name of your PC, for example 192.168.1.20 or play.example.com.' }
    [void][IO.Directory]::CreateDirectory($to)
    $files = New-Object 'Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
    foreach ($name in 'ClassicEvolution.Launcher.exe', 'ClassicEvolution.Launcher.exe.config', 'original-client-manifest.txt') { [IO.File]::Copy("$launcher\$name", "$to\$name") }
    [IO.File]::WriteAllText("$to\READ-ME.txt", ($readme -replace "`r?`n", "`r`n") + "`r`n", [Text.Encoding]::ASCII)
    if ($address) { [IO.File]::WriteAllText("$to\server-address.txt", "$address`r`n", [Text.Encoding]::ASCII) }
    foreach ($path in [IO.Directory]::GetFiles($to)) { $files[[IO.Path]::GetFileName($path)] = Get-Sha $path }
    $game = Copy-PlayerGame "$to\original-client-manifest.txt" $client $written "$to\OriginalClient"
    foreach ($name in $game.Keys) { $files["OriginalClient\$name"] = $game[$name] }

    # Nothing of the server. First the proof that the search finds the words where they are.
    $found = @(Find-Words "$server\ClassicEvolution.Server.exe" $serverWords)
    if ($found.Count -ne $serverWords.Count) { throw 'The search for the words of the server does not work.' }
    foreach ($name in 'ClassicEvolution.Launcher.exe', 'ClassicEvolution.Launcher.exe.config', 'READ-ME.txt') { # server-address.txt holds only the address, see above
        $found = @(Find-Words "$to\$name" ($serverWords + $ownWords)); if ($found.Count) { throw "$name holds something of the server or of this PC: $($found -join ', ')" }
    }
    $secret = @{}; foreach ($path in [IO.Directory]::GetFiles($server)) { if ($path -match '\.(exe|dll|cfg)\z|\\update-key\.txt\z') { $secret[(Get-Sha $path)] = [IO.Path]::GetFileName($path) } }
    foreach ($name in $files.Keys) {
        if ($secret.ContainsKey($files[$name])) { throw "The package holds the server file $($secret[$files[$name]]) as $name" }
        if ($name -match 'albetros|mysql|ce_cp03|config_|\.cfg|update-key|ClassicEvolution\.Server|Launcher\.Test|new-generation-local') { throw "The package holds a file with a name of the server: $name" }
    }
    , $files
}
# The launcher of the package checks its own list, every game file, the signed update and the programs, as on the PC of the player.
# Without a window, game or server. Returns nothing, or the reason. Its log and lock do not stay in the package.
function Test-PlayerLauncher([string]$to) {
    $run = Start-Process -FilePath "$to\ClassicEvolution.Launcher.exe" -ArgumentList '--check' -WorkingDirectory $to -PassThru -Wait
    $log = if ([IO.File]::Exists("$to\launcher-result.log")) { [IO.File]::ReadAllText("$to\launcher-result.log").Trim() } else { 'no answer' }
    foreach ($name in 'launcher-result.log', 'launcher.lock') { [IO.File]::Delete("$to\$name") }
    if ($run.ExitCode -ne 0 -or $log -notmatch 'INTEGRITY PASS') { "The launcher refuses the package: $log" }
}
# The lines of the list. The folder must hold exactly the files that were put there.
function Get-PlayerList([string]$to, $files) {
    $lines = foreach ($path in [IO.Directory]::GetFiles($to, '*', 'AllDirectories')) {
        $name = $path.Substring($to.Length + 1); if (-not $files.ContainsKey($name)) { throw "A file is in the package that does not belong there: $name" }
        "$($files[$name])|$((New-Object IO.FileInfo $path).Length)|$name"
    }
    if (@($lines).Count -ne $files.Count) { throw 'A file of the package is missing.' }
    $lines
}
if ($OnlyFunctions) { return }

Set-StrictMode -Version Latest
$repo = Split-Path $PSScriptRoot; $launcher = "$repo\build\ClassicEvolution.Launcher"; $server = "$repo\build\ClassicEvolution.Native"
$home6 = "$repo\build\ClassicEvolution.Player"; $final = "$home6\Classic Evolution"; $new = "$home6\new"; $old = "$home6\old"
try {
    foreach ($path in "$server\Build.Result.json", "$launcher\ClassicEvolution.Launcher.exe", "$launcher\new-generation-local.txt") { if (-not [IO.File]::Exists($path)) { throw "Make a build first. Missing: $path" } }
    $built = [IO.File]::ReadAllText("$server\Build.Result.json") | ConvertFrom-Json
    if ((Get-Sha "$launcher\ClassicEvolution.Launcher.exe") -ne $built.launcherSha256 -or (Get-Sha "$server\ClassicEvolution.Server.exe") -ne $built.serverSha256) { throw 'The programs are not those of the last build. Make a build first.' }
    $client = [IO.File]::ReadAllText("$launcher\new-generation-local.txt").Trim()
    # One rule for the files that the game writes, in the source of both programs.
    $rule = [regex]::Match([IO.File]::ReadAllText("$repo\src\ClassicEvolution.NativeBaseline\Launcher\Updates.cs"), '@"(\\A\(ini\\\\\(GameSetup[^"]+\\z)"')
    if (-not $rule.Success) { throw 'The rule for the files of the player was not found in Updates.cs.' }
    foreach ($path in $new, $old) { if ([IO.Directory]::Exists($path)) { [IO.Directory]::Delete($path, $true) } } # left by a run that was stopped
    [void][IO.Directory]::CreateDirectory($home6)
    if ((New-Object IO.DriveInfo ([IO.Path]::GetPathRoot($home6))).AvailableFreeSpace -lt 4GB) { throw 'The package needs 4 GB of free space on this drive.' }
    Write-Host 'Copying and checking the game. This takes some minutes.'
    $files = New-PlayerFolder $launcher $client $server $rule.Groups[1].Value $new $ServerAddress.Trim()
    Write-Host 'The launcher of the package checks it.'
    $refused = Test-PlayerLauncher $new; if ($refused) { throw $refused }
    $list = @(Get-PlayerList $new $files | Sort-Object { $_.Substring(65) }); $size = ($list | ForEach-Object { [long]$_.Split('|')[1] } | Measure-Object -Sum).Sum
    if ([IO.Directory]::Exists($final)) {
        # A package that somebody already used holds his screenshots and settings: it is kept under another name.
        if ([IO.File]::Exists("$final\launcher.lock")) { [IO.Directory]::Move($final, "$final used until $((Get-Date).ToString('yyyyMMdd-HHmmss'))") } else { [IO.Directory]::Move($final, $old) }
    }
    [IO.Directory]::Move($new, $final)
    [IO.File]::WriteAllLines("$home6\package-contents.txt", [string[]](@("Classic Evolution, package for a player, $((Get-Date).ToString('yyyy-MM-dd HH:mm'))", "$($list.Count) files, $size bytes",
        'CHECKED every game file has the hash of the list in the launcher or of the signed update; only ini\MsgBoxEx.ini may have other box places',
        'CHECKED the launcher of the package accepts the package (--check)',
        'CHECKED no file of the package is a program, library, config or key of the server program folder, or has such a name',
        "CHECKED launcher and texts hold none of the words $($serverWords -join ', ') (all found in the server program) and no path of this PC",
        'LEFT OUT the logs, characters and account names of the owner, also their lines in original-client-manifest.txt; ini\GameSetup.ini is new', "SERVER ADDRESS $(if ($ServerAddress.Trim()) { $ServerAddress.Trim() } else { 'none' })", '', 'SHA256|size|file') + $list))
    if ([IO.Directory]::Exists($old)) { [IO.Directory]::Delete($old, $true) }
    "PLAYER_PACKAGE=PASS files=$($list.Count) bytes=$size"
    "The folder for a player: $final"
    if (-not $ServerAddress.Trim()) { 'It holds no address, so it only reaches a server on the same PC. For a player on another PC start this again and give the address of your PC.' }
}
catch {
    "PLAYER_PACKAGE=FAIL $($_.Exception.Message)"
    if ([IO.Directory]::Exists($old) -and -not [IO.Directory]::Exists($final)) { [IO.Directory]::Move($old, $final) }
    try { if ([IO.Directory]::Exists($new)) { [IO.Directory]::Delete($new, $true) } } catch { "This folder is not needed and can be deleted: $new" }
    exit 1
}
