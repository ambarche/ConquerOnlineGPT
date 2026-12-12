$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$inputRoot = 'C:\ChatInput'
$outputRoot = 'C:\ChatEvidence'
$runtime = 'C:\ChatRuntime'
$sqlRoot = 'C:\ChatDatabase'
$template = 'C:\ChatRuntimeTemplate'
$snapshot = 'C:\ChatSeed\RecoverySnapshot.sql'
$mysqlHome = 'C:\Program Files\MySQL\MySQL Server 8.4'
$schema = 'albetros_recovery_task02_20261129'
$pipe = 'CCEChatSandbox'
$mysqld = Join-Path $mysqlHome 'bin\mysqld.exe'
$mysql = Join-Path $mysqlHome 'bin\mysql.exe'
$admin = Join-Path $mysqlHome 'bin\mysqladmin.exe'
$common = @('--no-defaults', '--no-login-paths', '--protocol=PIPE', "--socket=$pipe", '--user=root')
$runtimeLog = Join-Path $runtime 'launch-loopback5517.log'
$ownerExe = Join-Path $runtime 'StartAlbetros.Loopback5517.exe'
$runLog = Join-Path $outputRoot 'SandboxRun.log'
$utf8 = [Text.UTF8Encoding]::new($false)
$script:readyCount = 0
$script:dbSecret = $null
$script:loginSecret = $null

function Redact([string]$Text) {
    if ($script:dbSecret) { $Text = $Text.Replace($script:dbSecret, '[redacted]') }
    if ($script:loginSecret) { $Text = $Text.Replace($script:loginSecret, '[redacted]') }
    $Text
}

function Report([string]$Text) {
    [IO.File]::AppendAllText($runLog, [DateTime]::UtcNow.ToString('o') + ' ' + (Redact $Text) + [Environment]::NewLine, $utf8)
}

function New-FixtureSecret([int]$Bytes) {
    $random = [byte[]]::new($Bytes)
    $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $generator.GetBytes($random) } finally { $generator.Dispose() }
    [BitConverter]::ToString($random).Replace('-', '').ToLowerInvariant()
}

function Invoke-Sql([string]$Statement) {
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $rows = @($Statement | & $mysql @common --batch --raw --skip-column-names 2>&1)
        if ($LASTEXITCODE -ne 0) { throw (Redact ($rows -join [Environment]::NewLine)) }
        $rows
    } finally { $ErrorActionPreference = $old }
}

function Start-Database([bool]$WithGameTcp) {
    $network = if ($WithGameTcp) { @('--bind-address=127.0.0.1', '--port=3306') } else { @('--skip-networking') }
    $args2 = @('--no-defaults', '--enable-named-pipe', "--socket=$pipe", '--mysqlx=OFF', '--skip-log-bin',
        '--event-scheduler=OFF', '--local-infile=0', ('--basedir="' + $mysqlHome + '"'), ('--datadir="' + $sqlRoot + '\data"'),
        ('--log-error="' + (Join-Path $sqlRoot 'Database.err') + '"')) + $network
    $script:database = Start-Process $mysqld -ArgumentList $args2 -PassThru -WindowStyle Hidden
    for ($attempt = 0; $attempt -lt 60; $attempt++) {
        if ($script:database.HasExited) { throw 'Sandbox MySQL exited before it became ready.' }
        $old = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            & $admin @common ping 2>$null | Out-Null
            $ready = $LASTEXITCODE -eq 0
        } finally { $ErrorActionPreference = $old }
        if ($ready) { return }
        Start-Sleep -Milliseconds 500
    }
    throw 'Sandbox MySQL readiness timed out.'
}

function Stop-Database {
    if ($script:database -and !$script:database.HasExited) {
        & $admin @common shutdown | Out-Null
        if ($LASTEXITCODE -ne 0 -or !$script:database.WaitForExit(15000)) { throw 'Sandbox MySQL shutdown was not confirmed.' }
    }
}

function Initialize-FixtureConsole {
    if (-not ('FixtureConsole' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

public static class FixtureConsole
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public uint Size;
        public string Reserved, Desktop, Title;
        public uint X, Y, Width, Height, ScreenWidth, ScreenHeight, FillAttribute, Flags;
        public ushort ShowWindow, ReservedSize;
        public IntPtr ReservedData, StandardInput, StandardOutput, StandardError;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr Process, Thread;
        public uint ProcessId, ThreadId;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct KeyEvent
    {
        [MarshalAs(UnmanagedType.Bool)] public bool KeyDown;
        public ushort RepeatCount, VirtualKey, ScanCode;
        public char Character;
        public uint ControlKeyState;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct InputRecord
    {
        public ushort EventType;
        public KeyEvent Key;
    }
    [DllImport("kernel32.dll")] private static extern bool FreeConsole();
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcess(string application, StringBuilder parameters, IntPtr processSecurity, IntPtr threadSecurity,
        bool inheritHandles, uint creationFlags, IntPtr environment, string directory, ref StartupInfo startup, out ProcessInformation processInfo);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AttachConsole(uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool WriteConsoleInput(SafeFileHandle input, InputRecord[] records, uint count, out uint written);

    public static uint Start(string cmd, string arguments, string directory)
    {
        const uint CreateNewConsole = 0x10;
        var startup = new StartupInfo { Size = (uint)Marshal.SizeOf(typeof(StartupInfo)), Title = "Classic Evolution isolated chat fixture" };
        ProcessInformation process;
        if (!CreateProcess(cmd, new StringBuilder(arguments), IntPtr.Zero, IntPtr.Zero, false, CreateNewConsole,
            IntPtr.Zero, directory, ref startup, out process))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        CloseHandle(process.Process);
        CloseHandle(process.Thread);
        return process.ProcessId;
    }

    public static void Enter(uint pid, string text)
    {
        FreeConsole();
        if (!AttachConsole(pid)) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            using (SafeFileHandle input = CreateFile("CONIN$", 0xC0000000u, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (input.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                var events = new InputRecord[text.Length * 2];
                for (int index = 0; index < text.Length; index++)
                {
                    var key = new KeyEvent { KeyDown = true, RepeatCount = 1, Character = text[index],
                        VirtualKey = text[index] == '\r' ? (ushort)13 : (ushort)0 };
                    events[index * 2] = new InputRecord { EventType = 1, Key = key };
                    key.KeyDown = false;
                    events[index * 2 + 1] = new InputRecord { EventType = 1, Key = key };
                }
                uint written;
                if (!WriteConsoleInput(input, events, (uint)events.Length, out written) || written != events.Length)
                    throw new IOException("Failed to supply the isolated launcher's console confirmation.");
            }
        }
        finally { FreeConsole(); }
    }
}
'@
    }
}

function Send-OwnerConfirmation([int]$ProcessId, [string]$Secret) {
    [FixtureConsole]::Enter([uint32]$ProcessId, ('TEST' + [char]13))
    Start-Sleep -Milliseconds 400
    [FixtureConsole]::Enter([uint32]$ProcessId, ($Secret + [char]13))
}

function Start-ReviewedRealm {
    foreach ($port in @(5816,9959,9960)) {
        if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) { throw "Sandbox realm port $port occupied." }
    }
    Initialize-FixtureConsole
    $cmd = Join-Path $env:windir 'System32\cmd.exe'
    $cmdLine = '"{0}" /d /s /c ""{1}" --loopback > "{2}" 2> "{3}""' -f $cmd,$ownerExe,(Join-Path $sqlRoot 'Owner.stdout'),(Join-Path $sqlRoot 'Owner.stderr')
    $ownerPid = [FixtureConsole]::Start($cmd, $cmdLine, $runtime)
    $script:owner = [Diagnostics.Process]::GetProcessById([int]$ownerPid)
    # Retain a process handle while the console wrapper is alive, so ExitCode
    # remains observable after a fast, graceful exit.
    $null = $script:owner.Handle
    Start-Sleep -Seconds 1
    if ($script:owner.HasExited) { throw 'Reviewed launcher exited before the isolated console confirmation.' }
    Send-OwnerConfirmation $script:owner.Id $script:dbSecret
    for ($attempt = 0; $attempt -lt 120; $attempt++) {
        if (Test-Path -LiteralPath $runtimeLog) {
            if (@(Select-String -LiteralPath $runtimeLog -Pattern 'LOCAL_STOP_READY' -SimpleMatch).Count -gt $script:readyCount) {
                $script:readyCount++
                Report 'PASS pinned launcher reports authenticated isolated database and PID-owned Game/Login listeners'
                return
            }
        }
        if ($script:owner.HasExited) { throw "Reviewed launcher exited with code $($script:owner.ExitCode) before Game/Login readiness." }
        Start-Sleep -Milliseconds 500
    }
    throw 'Reviewed Game/Login readiness timed out.'
}

function Stop-ReviewedRealm {
    if ($script:owner -and !$script:owner.HasExited) {
        $priorReceipts = @(Select-String -LiteralPath $runtimeLog -Pattern 'GAME_GRACEFUL_STOP_CONFIRMED' -SimpleMatch).Count
        Push-Location $runtime
        try {
            & $ownerExe --stop-local | ForEach-Object { Report "Stop request: $_" }
            $stopCode = $LASTEXITCODE
        } finally { Pop-Location }
        $exited = $script:owner.WaitForExit(120000)
        $ownerCode = if ($exited) { $script:owner.ExitCode } else { $null }
        $receipts = @(Select-String -LiteralPath $runtimeLog -Pattern 'GAME_GRACEFUL_STOP_CONFIRMED' -SimpleMatch).Count
        $listeners = @(Get-NetTCPConnection -State Listen -LocalPort 5816,9959,9960 -ErrorAction SilentlyContinue).Count
        Report "Realm stop receipt: request=$stopCode exited=$exited ownerCode=$ownerCode freshReceipts=$($receipts-$priorReceipts) listeners=$listeners"
        if ($stopCode -ne 0 -or !$exited -or $ownerCode -ne 0 -or $receipts -ne ($priorReceipts+1) -or $listeners -ne 0) {
            throw 'Reviewed realm graceful shutdown was not confirmed.'
        }
        Report 'PASS reviewed realm graceful shutdown'
    }
}

function Invoke-ClientProbe([switch]$AfterRestart,[switch]$Death,[switch]$Original) {
    $probe = "$inputRoot\GraphicalProbe\OpenConquer.Client.Tests.dll"
    if (!(Test-Path -LiteralPath $probe)) { throw 'Authenticated sandbox probe is missing.' }
    $clientArgs = @('exec', '--runtimeconfig', "$inputRoot\GraphicalRuntime\OpenConquer.Client.runtimeconfig.json", '--depsfile', "$inputRoot\GraphicalRuntime\OpenConquer.Client.deps.json", "$inputRoot\GraphicalRuntime\OpenConquer.Client.Tests.dll", 'C:\ChatCatalog', 'C:\ChatContent')
    if ($Original) { $clientArgs += '--original' } elseif ($Death) { $clientArgs += '--death' } elseif ($AfterRestart) { $clientArgs += '--after-restart' }
    $env:CCE_CHAT_FIXTURE_PASSWORD = $script:loginSecret
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & 'C:\ChatDotnet\dotnet.exe' @clientArgs 2>&1 | ForEach-Object { Report "$_" }
        if ($LASTEXITCODE -ne 0) { throw "Authenticated chat probe exited $LASTEXITCODE." }
    } finally {
        $ErrorActionPreference = $old
        Remove-Item Env:CCE_CHAT_FIXTURE_PASSWORD -ErrorAction SilentlyContinue
    }
}

$failure = $false
try {
    $addresses = @([Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() |
        Where-Object NetworkInterfaceType -ne ([Net.NetworkInformation.NetworkInterfaceType]::Loopback) |
        ForEach-Object { $_.GetIPProperties().UnicastAddresses } |
        Where-Object { $_.Address.AddressFamily -eq [Net.Sockets.AddressFamily]::InterNetwork })
    if ($env:COMPUTERNAME -eq 'AMBAROSKI' -or $addresses.Count -ne 0 -or !(Test-Path $template)) {
        throw 'The network-disabled Windows Sandbox fixture was not verified.'
    }
    Report 'PASS sandbox has no non-loopback IPv4 addresses'
    $env:Path = "$inputRoot\VcRuntime;$env:Path"
    if ((Get-FileHash -LiteralPath $snapshot).Hash -ne '784B9B9FA986195AC8F71446FECCD8B7C5114A30F9B06E356870FAD56E477B5D') {
        throw 'Offline snapshot hash mismatch.'
    }
    $null = New-Item -ItemType Directory -Path "$sqlRoot\data"
    & robocopy.exe $template $runtime /E /COPY:DAT /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw 'Sandbox runtime materialization failed.' }
    # Discard historical host readiness receipts from the guest-local copy only.
    if (Test-Path -LiteralPath $runtimeLog) { Remove-Item -LiteralPath $runtimeLog -Force }
    $script:readyCount = 0
    Report 'PASS guest readiness starts from fresh owner log'
    foreach ($role in @('Game', 'Login')) {
        $dir = Join-Path $runtime "Albetros.$role\bin\Debug"
        Copy-Item -LiteralPath "$dir\config_AMBAROSKI.cfg" -Destination "$dir\config_$($env:COMPUTERNAME).cfg"
        Copy-Item -LiteralPath "$dir\AMBAROSKI.cfg.xml" -Destination "$dir\$($env:COMPUTERNAME).cfg.xml"
    }
    $initOptions = @('--no-defaults', '--initialize-insecure', ('--basedir="' + $mysqlHome + '"'), ('--datadir="' + $sqlRoot + '\data"'))
    $init = Start-Process $mysqld -ArgumentList $initOptions -Wait -PassThru -WindowStyle Hidden -RedirectStandardError "$sqlRoot\Initialize.err"
    if ($init.ExitCode -ne 0) { throw "Sandbox MySQL initialize exit $($init.ExitCode)." }
    Start-Database $false
    $null = Invoke-Sql "CREATE DATABASE $schema"
    $localSnapshot = Join-Path $sqlRoot 'RecoverySnapshot.sql'
    Copy-Item -LiteralPath $snapshot -Destination $localSnapshot
    if ((Get-FileHash -LiteralPath $localSnapshot).Hash -ne (Get-FileHash -LiteralPath $snapshot).Hash) {
        throw 'Guest-local snapshot copy failed verification.'
    }
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & $mysql @common "--database=$schema" --execute='source C:/ChatDatabase/RecoverySnapshot.sql' *> "$sqlRoot\Restore.err"
        if ($LASTEXITCODE -ne 0) { throw "Offline snapshot restore exit $LASTEXITCODE." }
    } finally { $ErrorActionPreference = $old }
    Report 'PASS exact offline snapshot restored in sandbox'
    # Apply the already reviewed WORLD-INTEGRATION-01 CharacterSchema proposal
    # only to the isolated, freshly restored snapshot. The pinned seed is the backup.
    if ($sqlRoot -ne 'C:\ChatDatabase' -or $pipe -ne 'CCEChatSandbox' -or $schema -ne 'albetros_recovery_task02_20261129') {
        throw 'Character schema adoption is restricted to this sandbox fixture.'
    }
    $before = Invoke-Sql "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA='$schema' AND TABLE_NAME='characters' AND COLUMN_NAME IN ('Language','Donation')"
    if ($before -eq '0') {
        if ((Invoke-Sql "SELECT COUNT(*) FROM $schema.nobility") -ne '0' -or (Invoke-Sql "SELECT COUNT(*) FROM $schema.dyna_rank_rec") -ne '0') {
            throw 'Character schema proposal requires empty nobility tables.'
        }
        $null = Invoke-Sql "ALTER TABLE $schema.characters ADD COLUMN Language VARCHAR(8) NOT NULL DEFAULT 'xxx', ADD COLUMN Donation BIGINT NOT NULL DEFAULT 0"
    } elseif ($before -ne '2') {
        throw 'Partial character schema adoption requires reconciliation.'
    }
    $qualified = Invoke-Sql "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA='$schema' AND TABLE_NAME='characters' AND IS_NULLABLE='NO' AND ((COLUMN_NAME='Language' AND COLUMN_TYPE='varchar(8)' AND COLUMN_DEFAULT='xxx') OR (COLUMN_NAME='Donation' AND COLUMN_TYPE='bigint' AND COLUMN_DEFAULT='0'))"
    if ($qualified -ne '2') { throw 'Character schema compatibility check failed.' }
    Report 'PASS reviewed character schema adoption (Language, Donation)'
    if ($sqlRoot -ne 'C:\ChatDatabase' -or $pipe -ne 'CCEChatSandbox' -or $schema -ne 'albetros_recovery_task02_20261129') { throw 'Friend schema fixture only' }
    if ((Invoke-Sql "SELECT COUNT(*) FROM (SELECT userid,friend FROM $schema.friend GROUP BY userid,friend HAVING COUNT(*)>1) d") -ne '0') { throw 'Friend duplicate pairs require reconciliation' }
    $null = Invoke-Sql "ALTER TABLE $schema.friend ENGINE=InnoDB, ADD UNIQUE KEY uq_friend_pair (userid,friend)"
    if ((Invoke-Sql "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema='$schema' AND table_name='friend' AND engine='InnoDB'") -ne '1') { throw 'Friend adoption failed' }
    Report 'PASS isolated transactional Friend schema adoption'
    $script:dbSecret = New-FixtureSecret 12
    $script:loginSecret = New-FixtureSecret 6
    $null = Invoke-Sql @"
USE $schema;
DELETE FROM accounts;
DELETE FROM characters;
DELETE FROM chatlogging;
INSERT INTO accounts (UID,username,password,Permission) VALUES
 (10000101,'ChatFixtureA','$script:loginSecret',1),(10000102,'ChatFixtureB','$script:loginSecret',1),
 (10000103,'ChatFixtureC','$script:loginSecret',1),(10000104,'ChatFixtureD','$script:loginSecret',5);
INSERT INTO characters (UID,Name,Level,Money,Map,X,Y,PreviousMap,PreviousX,PreviousY) VALUES
 (10000101,'ChatAlice',50,1250000,1002,406,389,1002,406,389),
 (10000102,'ChatBob',50,1000000,1002,407,389,1002,407,389),
 (10000103,'ChatOutsider',50,1000000,1002,407,389,1002,407,389),
 (10000104,'ChatService',50,1000000,1002,406,389,1002,406,389);
INSERT INTO guild (name,leader_id,leader_name) VALUES ('FixtureGuild',10000101,'ChatAlice');
SET @fixture_guild=LAST_INSERT_ID();
INSERT INTO guildattr (id,guild_id,``rank``) VALUES (10000101,@fixture_guild,1000),(10000102,@fixture_guild,990);
DELETE FROM friend WHERE userid IN (10000101,10000102) OR friend IN (10000101,10000102);
CREATE USER 'albetros_recovery_local'@'127.0.0.1' IDENTIFIED BY '$script:dbSecret' REQUIRE SSL;
GRANT SELECT, INSERT, UPDATE, DELETE, EXECUTE ON $schema.* TO 'albetros_recovery_local'@'127.0.0.1';
"@
    & "$inputRoot\Adopt-ChatFamilySchema.ps1" -FixtureDirectory $sqlRoot -Pipe $pipe -Schema $schema -BackupFile "$sqlRoot\BeforeFamily.sql" |
        ForEach-Object { Report $_ }
    $null = Invoke-Sql @"
USE $schema;
INSERT INTO npcs (UID,ID,Mesh,Name,Map,X,Y,Flag)
SELECT 1211,1211,9351,'ClanOfficer',1002,406,390,2
WHERE NOT EXISTS (SELECT 1 FROM npcs WHERE UID=1211);
"@
    if ((Invoke-Sql "SELECT COUNT(*) FROM $schema.npcs WHERE UID=1211 AND ID=1211 AND Map=1002 AND X=406 AND Y=390 AND Mesh=9351 AND Flag=2") -ne '1') {
        throw 'Existing sandbox ClanOfficer row differs from the verified fixture mapping.'
    }
    $null = Invoke-Sql @"
USE $schema;
INSERT INTO cq_family (name,leader_id,leader_name,money,level) VALUES ('FixtureFamily',10000101,'ChatAlice',250000,1);
SET @fixture_family=LAST_INSERT_ID();
INSERT INTO cq_family_attr (id,family_id,money,``rank``) VALUES (10000101,@fixture_family,250000,100),(10000102,@fixture_family,0,10);
"@
    Report 'PASS sandbox-only seeded Family roster'
    Report 'PASS sandbox-only account provisioning and ClanOfficer binding'
    Stop-Database
    Start-Database $true
    # Disposable guest-only fixture: authentic nearby monster without lethal damage.
    $null = Invoke-Sql "UPDATE $schema.monsterinfos SET attack_min=1,attack_max=1,view_range=10,attack_range=1 WHERE id=1"
    $null = Invoke-Sql "INSERT INTO $schema.mobspawns (Map,X,Y,Spread,Frequency,SpawnMob,Amount) VALUES (1002,409,389,0,6000,1,1)"
    Start-ReviewedRealm
    Invoke-ClientProbe -Original
    Stop-ReviewedRealm
} catch {
    $failure = $true
    Report ('FAIL ' + (($_ | Out-String).TrimEnd()))
} finally {
    Remove-Item Env:CCE_CHAT_FIXTURE_PASSWORD -ErrorAction SilentlyContinue
    try { Stop-ReviewedRealm } catch { $failure = $true; Report $_.Exception.Message }
    try { Stop-Database } catch { $failure = $true; Report $_.Exception.Message }
    foreach ($file in @('Initialize.err','Restore.err','Database.err','Owner.stdout','Owner.stderr','launch-loopback5517.log')) {
        $path = if ($file -eq 'launch-loopback5517.log') { $runtimeLog } else { Join-Path $sqlRoot $file }
        if (Test-Path -LiteralPath $path) {
            [IO.File]::WriteAllText((Join-Path $outputRoot $file), (Redact ([IO.File]::ReadAllText($path))), $utf8)
        }
    }
}
if ($failure) { Report 'SANDBOX_EXIT=1' } else { Report 'SANDBOX_EXIT=0' }
& shutdown.exe /s /t 0
