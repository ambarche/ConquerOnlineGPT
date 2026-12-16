# CP03: repeatable isolated build and lifecycle smoke. Existing schema only; no DDL.
[CmdletBinding()]
param([switch]$Interactive)
$ErrorActionPreference='Stop'
$root='D:\CQ GPT\Albetros-Validation'
$session=Join-Path $root 'SessionIntegration-20261209'
$original=Join-Path $session 'LauncherCandidate'
$work=Join-Path $original 'CP03'
$src=Join-Path $work 'Source-v3'
$build=Join-Path $work 'Build-v3'
$runtime=Join-Path $work 'Runtime-v3'
$stage=Join-Path $session 'PairStaging-20261209\Candidate'
$legacy=Join-Path $root 'ManagedLegacyIntegration-Checkpoint01-20261206'
$schema='ce_cp03_native5987_test'
$user='ce_cp03_local'
$mysql='C:\Program Files\MySQL\MySQL Server 8.4\bin\mysql.exe'
$csc='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$utf=New-Object System.Text.UTF8Encoding($false,$true)
$null=New-Item -ItemType Directory -Force -Path $src,$build,$runtime
$result=Join-Path $work 'result.json'
$log=Join-Path $build 'launch-native5987.log'
$state=[ordered]@{Status='UNVERIFIED';Step='Preflight';Build='NOT_RUN';ScopeFixture='NOT_RUN';Schema='NOT_CHECKED';Start='NOT_RUN';Stop='NOT_RUN';Play='UNVERIFIED';Reason='';LauncherSHA256='';HandlerSHA256='';Last5LogLines=@()}
$before=0;$startedLauncher=$false;$runtimePassword=$null
function Fail([string]$Code){throw [InvalidOperationException]::new($Code)}
function Hash($Path){if(!(Test-Path -LiteralPath $Path -PathType Leaf)){Fail 'FILE_MISSING'};(Get-FileHash -LiteralPath $Path).Hash}
function Assert-Hash($Path,$Expected){if((Hash $Path) -ne $Expected){Fail 'INPUT_HASH_MISMATCH'}}
function Replace-One([string]$Text,[string]$Old,[string]$New){
    if([regex]::Matches($Text,[regex]::Escape($Old)).Count -ne 1){Fail ('SOURCE_CONTRACT_CHANGED_LINE_'+$MyInvocation.ScriptLineNumber)}
    $Text.Replace($Old,$New)
}
function Write-Text($Path,$Text){[IO.File]::WriteAllText($Path,$Text,$utf)}
function Ports-Free {
    if(@(Get-NetTCPConnection -State Listen -ErrorAction Stop|Where-Object LocalPort -in 5816,9959,9960).Count){Fail 'PORT_IN_USE'}
}
function Safe-Log([string]$Line){
    if($Line -match '(CP03_START_FAIL [A-Z_]+ [A-Z0-9_]+|CP03_STOP_FAIL [A-Z0-9_]+|CP03_PHASE [A-Z_]+|CP03_START_READY|CP03_START_STOP_PASS|CP03_START_STOP_UNVERIFIED|GAME_GRACEFUL_STOP_CONFIRMED|GRACEFUL_STOP_[A-Z_]+|RUNTIME_DATABASE_PASS|STARTUP_PASS|(?:Game|Login) PID [0-9]+|(?:Game|Login): (?:DB_SCOPE_[A-Z_]+|DEPENDENCY_MISSING|CONFIG_MISSING|GAME_START_EXCEPTION|LOGIN_START_EXCEPTION|CP03_GAME_EXCEPTION_[A-Z0-9_]+|CP03_GAME_STAGE [A-Z_]+|MYSQL_ERROR_[0-9]+|MYSQL_CHILD_ERROR|NATIVE_MAP_SYNC|CONFIG_LOADED|SMAP_MISSING_[0-9]+|GRACEFUL_STOP_PASS|SERVER_OUTPUT_REDACTED))$'){return $Matches[1]}
    if($Line -match 'STARTUP_PASS Game 5816; Login 9959/9960\. Gameplay not verified\.$'){return 'STARTUP_PASS'}
    return '[redacted non-whitelisted log line]'
}
function Save-Result {
    if($startedLauncher -and (Test-Path -LiteralPath $log)){
        $state.Last5LogLines=@(Get-Content -LiteralPath $log|Select-Object -Skip $before|Select-Object -Last 5|ForEach-Object {Safe-Log $_})
    }
    $json=$state|ConvertTo-Json -Compress -Depth 4
    Write-Text $result $json
    $json
}
function Compile([string[]]$Arguments,[string]$Code){
    $messages=& $csc @Arguments 2>&1
    if($LASTEXITCODE -ne 0){$messages|Select-Object -Last 8|Write-Host;Fail $Code}
}
function Invoke-ReadOnlySql([string]$Secret,[string]$Sql){
    $info=New-Object Diagnostics.ProcessStartInfo
    $info.FileName=$mysql
    $info.Arguments="--no-defaults --no-login-paths --protocol=TCP --host=127.0.0.1 --port=3306 --ssl-mode=REQUIRED --batch --raw --skip-column-names --binary-mode --default-character-set=utf8mb4 --user=$user --database=$schema"
    $info.UseShellExecute=$false;$info.RedirectStandardInput=$true;$info.RedirectStandardOutput=$true;$info.RedirectStandardError=$true
    $info.EnvironmentVariables['MYSQL_PWD']=$Secret
    $p=New-Object Diagnostics.Process;$p.StartInfo=$info
    try{
        if(!$p.Start()){Fail 'MYSQL_CLIENT_START_FAILED'}
        $info.EnvironmentVariables.Remove('MYSQL_PWD')
        $out=$p.StandardOutput.ReadToEndAsync();$err=$p.StandardError.ReadToEndAsync()
        $bytes=$utf.GetBytes($Sql+[Environment]::NewLine)
        $p.StandardInput.BaseStream.Write($bytes,0,$bytes.Length);$p.StandardInput.Close()
        if(!$p.WaitForExit(30000)){$p.Kill();$p.WaitForExit();Fail 'MYSQL_VALIDATION_TIMEOUT'}
        $stdout=$out.GetAwaiter().GetResult();$stderr=$err.GetAwaiter().GetResult()
        if($p.ExitCode -ne 0){
            if($stderr -match '\bERROR\s+([0-9]+)\b'){Fail ('MYSQL_ERROR_'+$Matches[1])}
            Fail 'MYSQL_VALIDATION_FAILED'
        }
        $stdout.Trim()
    }finally{$p.Dispose()}
}
try {
    Ports-Free
    $running=@(Get-CimInstance Win32_Process -Filter "Name='Albetros.Game.exe' OR Name='Albetros.Login.exe' OR Name='ClassicEvolution.IntegratedLauncher.exe'" | Where-Object {$_.ExecutablePath -and ($_.ExecutablePath.StartsWith($work+'\',[StringComparison]::OrdinalIgnoreCase) -or $_.ExecutablePath.StartsWith($stage+'\',[StringComparison]::OrdinalIgnoreCase))})
    if($running.Count){Fail 'CANDIDATE_ALREADY_RUNNING'}
    Assert-Hash $csc 'CF32CB7E8E5691B962E1B6F92B03D87409DD9E7AFBED71C5BF77B8203CC56EE1'
    $sqlPath=Join-Path $root 'PORT-02-DatabaseSetup-20261129\Initialize-NewRealm.sql'
    Assert-Hash $sqlPath 'DBB13DA6405583084F230A99E5D5FA9C6AC364549B75DAC4CB9562EFB3B3C568'
    $sql=[IO.File]::ReadAllText($sqlPath,$utf)
    $tables=@([regex]::Matches($sql,'(?im)^\s*CREATE TABLE\s+\x60?([A-Za-z0-9_]+)\x60?')|ForEach-Object {'T:'+$_.Groups[1].Value}|Sort-Object)
    $routines=@([regex]::Matches($sql,'(?im)^\s*CREATE PROCEDURE\s+\x60?([A-Za-z0-9_]+)\x60?')|ForEach-Object {'P:'+$_.Groups[1].Value}|Sort-Object)
    if($tables.Count -ne 42 -or $routines.Count -ne 19){Fail 'SQL_SOURCE_OBJECT_COUNT_MISMATCH'}
    $state.Step='RuntimeStage'
    $deny=@('5310','albetros_recovery_task02_20261129')
    foreach($role in @('Game','Login')){
        $originalDir="D:\CQ GPT\Albetros1.1 source\Albetros.$role\bin\Debug"
        foreach($name in @("config_$($env:COMPUTERNAME).cfg",'config_default.cfg')){
            $file=Join-Path $originalDir $name
            if(!(Test-Path -LiteralPath $file)){Fail 'ACTIVE_SCOPE_CONFIG_MISSING'}
            $names=@(Select-String -LiteralPath $file -Pattern '^String:Database.Name = ([A-Za-z0-9_]+)$')
            if($names.Count -ne 1){Fail 'ACTIVE_SCOPE_CONFIG_INVALID'}
            $deny+=$names[0].Matches[0].Groups[1].Value
        }
    }
    $deny=@($deny|Sort-Object -Unique)
    if($schema -in $deny){Fail 'DB_SCOPE_SCHEMA_DENIED'}
    $scope=(@("schema=$schema","user=$user",('deny='+($deny -join ','))) -join [Environment]::NewLine)+[Environment]::NewLine
    foreach($role in @('Game','Login')){
        $from=Join-Path $stage $role;$to=Join-Path $runtime $role
        foreach($name in @("config_$($env:COMPUTERNAME).cfg","$($env:COMPUTERNAME).cfg.xml","Albetros.$role.exe.config")){
            if(!(Test-Path -LiteralPath (Join-Path $from $name))){Fail 'CONFIG_MISSING'}
        }
        Assert-Hash (Join-Path $from "config_$($env:COMPUTERNAME).cfg") 'A9FB3E7CA633A1853D19269528BD2962050A19C042A375543F2ABFD1C0CAD097'
        Assert-Hash (Join-Path $from "$($env:COMPUTERNAME).cfg.xml") 'CDBB7A6930E800DCAAEC8AB94CDE8A4B8F51BFB3F478BC3436269F80B965F36D'
        Assert-Hash (Join-Path $from "Albetros.$role.exe.config") '4CF8ADD051822226E6750F3630BBAA48403530E97F6D79728CA47DEB0B2F2B2C'
        $cfg=Get-Content -LiteralPath (Join-Path $from "config_$($env:COMPUTERNAME).cfg") -TotalCount 20
        foreach($line in @("String:Database.Name = $schema","String:Database.User = $user",'String:Database.Host = 127.0.0.1')){
            if(@($cfg|Where-Object {$_ -ceq $line}).Count -ne 1){Fail 'DB_SCOPE_CONFIG_MISMATCH'}
        }
        $null=New-Item -ItemType Directory -Force -Path $to
        foreach($f in Get-ChildItem -LiteralPath $from -Recurse -File){
            $rel=$f.FullName.Substring($from.Length+1)
            if($rel -in @('MySqlHandler.dll','Albetros.Game.exe','Albetros.Login.exe')){continue}
            if($rel -notmatch '^(?:[^\\]+\.(?:dll|exe|cfg|xml|config)|(?:Map|Misc|Native5987Maps|NPCs)\\.+)$'){continue}
            if($f.Attributes -band [IO.FileAttributes]::ReparsePoint){Fail 'STAGE_REPARSE_POINT'}
            $dest=Join-Path $to $rel
            if(!(Test-Path -LiteralPath $dest)){
                $null=New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dest)
                Copy-Item -LiteralPath $f.FullName -Destination $dest
            }
            if((Hash $dest) -ne (Hash $f.FullName)){Fail 'RUNTIME_STAGE_HASH_MISMATCH'}
        }
        Write-Text (Join-Path $to 'cp03-db-scope.cfg') $scope
    }
    $state.Step='HandlerBuild'
    $handlerSource=Join-Path $legacy 'Source\ManagedMySqlHandler.cs'
    $connectorSource=Join-Path $legacy 'Source\ConnectorProvider.cs'
    Assert-Hash $handlerSource '233385CE99B9B6BF6DF2D410C87D69DCD6690E35C78915BE36D2108A14DF3587'
    Assert-Hash $connectorSource '87D8A66C2AD579E6A0ABB71469C769A044449A454153470866A879A86B78185C'
    $connector=[IO.File]::ReadAllText($connectorSource)
    $old='if(a.Host!="127.0.0.1"||a.Database!="albetros_recovery_task02_20261129"||a.User!="albetros_recovery_local"||string.IsNullOrEmpty(a.Password))'
    $connector=Replace-One $connector $old 'Cp03DbScope.Require(a); // CP03 config-pinned scope'
    $connector=Replace-One $connector 'throw new InvalidOperationException("Unqualified recovery DB scope.");' ''
    $newConnector=Join-Path $src 'ConnectorProvider.cs'
    Write-Text $newConnector $connector
    $guard=Join-Path $PSScriptRoot 'Cp03DbScope.cs'
    $refs=@()
    $manifest=Get-Content -LiteralPath (Join-Path $legacy 'Inputs.json') -Raw|ConvertFrom-Json
    foreach($row in $manifest.inputs|Where-Object {$_.path -like '*\Refs\*.dll'}){
        Assert-Hash $row.path $row.sha256
        $refs+=('/reference:'+$row.path)
    }
    if($refs.Count -ne 5){Fail 'HANDLER_REFERENCE_COUNT_MISMATCH'}
    $handler=Join-Path $build 'MySqlHandler.dll'
    Compile (@('/noconfig','/nostdlib+','/target:library','/platform:anycpu','/deterministic+','/optimize+',('/out:'+$handler))+$refs+@($handlerSource,$newConnector,$guard)) 'HANDLER_BUILD_FAILED'
    $state.HandlerSHA256=Hash $handler
    foreach($role in @('Game','Login')){
        $dest=Join-Path (Join-Path $runtime $role) 'MySqlHandler.dll'
        Copy-Item -LiteralPath $handler -Destination $dest -Force
        Assert-Hash $dest $state.HandlerSHA256
    }
    $state.Step='GuardFixture'
    $fixture=Join-Path $work 'ScopeFixture'
    $null=New-Item -ItemType Directory -Force -Path $fixture
    $test=@'
using System;
using System.IO;
using MySqlHandler;
class ScopeFixture {
    static string p=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"cp03-db-scope.cfg");
    static string cfg="schema=ce_cp03_fixture_test\nuser=ce_cp03_fixture\n deny=5310,albetros_recovery_task02_20261129".Replace("\n deny","\ndeny");
    static MySqlArgument Arg(string h,string d,string u,string s){return new MySqlArgument{Host=h,Database=d,User=u,Password=s};}
    static void Deny(MySqlArgument a,string expected){
        try{Connections.Open(a);}catch(InvalidOperationException e){if(e.Message==expected)return;throw;}
        throw new Exception("Expected rejection");
    }
    static int Main(){
        const string h="127.0.0.1",d="ce_cp03_fixture_test",u="ce_cp03_fixture",s="fixture-only";
        if(File.Exists(p))File.Delete(p);
        Deny(Arg(h,d,u,s),"DB_SCOPE_CONFIG_MISSING");
        File.WriteAllText(p,cfg);
        Deny(Arg("192.0.2.1",d,u,s),"DB_SCOPE_HOST_REJECTED");
        Deny(Arg(h,d,"root",s),"DB_SCOPE_USER_REJECTED");
        Deny(Arg(h,d,u,""),"DB_SCOPE_SECRET_MISSING");
        Deny(Arg(h,"5310",u,s),"DB_SCOPE_SCHEMA_DENIED");
        Deny(Arg(h,"albetros_recovery_task02_20261129",u,s),"DB_SCOPE_SCHEMA_DENIED");
        Deny(Arg(h,"ce_cp03_other_test",u,s),"DB_SCOPE_SCHEMA_MISMATCH");
        Deny(Arg(h,d,"ce_cp03_other",s),"DB_SCOPE_USER_MISMATCH");
        File.WriteAllText(p,cfg.Replace("schema="+d,"schema=5310"));
        Deny(Arg(h,"5310",u,s),"DB_SCOPE_NAMESPACE_REJECTED");
        File.WriteAllText(p,"schema="+d);
        Deny(Arg(h,d,u,s),"DB_SCOPE_CONFIG_INVALID");
        File.WriteAllText(p,cfg);
        Connections.Open(Arg(h,d,u,s)); // constructs connector only, no network I/O
        Console.WriteLine("SCOPE_FIXTURE_PASS 11");return 0;
    }
}
'@
    $fixtureSource=Join-Path $src 'ScopeFixture.cs';Write-Text $fixtureSource $test
    $fixtureExe=Join-Path $fixture 'ScopeFixture.exe'
    Compile (@('/noconfig','/nostdlib+','/target:exe',('/out:'+$fixtureExe),('/reference:'+$handler))+$refs+@($fixtureSource)) 'SCOPE_FIXTURE_BUILD_FAILED'
    foreach($dll in Get-ChildItem -LiteralPath (Join-Path $runtime 'Game') -File -Filter '*.dll'){
        Copy-Item -LiteralPath $dll.FullName -Destination (Join-Path $fixture $dll.Name) -Force
    }
    Copy-Item -LiteralPath (Join-Path $runtime 'Game\Albetros.Game.exe.config') -Destination ($fixtureExe+'.config') -Force
    $fixtureResult=& $fixtureExe 2>&1
    if($LASTEXITCODE -ne 0 -or ($fixtureResult -join ' ') -notmatch 'SCOPE_FIXTURE_PASS 11'){Fail 'SCOPE_FIXTURE_FAILED'}
    $state.ScopeFixture='PASS:11'
    $state.Step='WorldOverlayBuild'
    $world=& (Join-Path $PSScriptRoot 'Build-Cp03WorldOverlay.ps1') -Session $session -Runtime $runtime -Build $build -Compiler $csc -Handler $handler
    $state['GameSHA256']=$world.GameSHA256
    $state['LoginSHA256']=$world.LoginSHA256
    $state['SpellFixture']=$world.SpellFixture
    $state.Step='LauncherBuild'
    $names=@('Launcher.cs','IntegratedAlbetrosLifecycle.cs','OriginalBaseline.cs','NewGenerationProfile.cs','NewGenerationInstallation.cs','OriginalRepair.cs','BoundPort.cs','PrivateEndpoint.cs','BlockedInstallationPins.cs','Program.Native5987.cs')
    foreach($name in $names){Copy-Item -LiteralPath (Join-Path $original $name) -Destination (Join-Path $src $name) -Force}
    $p=Join-Path $src 'Program.Native5987.cs';$t=[IO.File]::ReadAllText($p)
    $t=$t.Replace('albetros_recovery_task02_20261129',$schema).Replace('albetros_recovery_local',$user)
    $t=Replace-One $t 'const string Runtime=@"D:\CQ GPT\Albetros1.1 source";' ('const string Runtime=@"'+$runtime+'";')
    $t=Replace-One $t 'Path.Combine(Runtime,"Albetros."+role,@"bin\Debug")' 'Path.Combine(Runtime,role)'
    $t=Replace-One $t '633A3C821F418DEC30E17C889818185D4E233C91A634ACAA4C76AA34AE0D868A' (Hash (Join-Path $runtime "Game\config_$($env:COMPUTERNAME).cfg"))
    $t=Replace-One $t '205CEBAB875D712661D34B21041A90B183A2FD87BC64E796EE3CB612524222A6' (Hash (Join-Path $runtime "Game\$($env:COMPUTERNAME).cfg.xml"))
    if([regex]::Matches($t,'4D483035F7816D052B780C31537F2CBF327F3941AC86410C7FE7399BDD63F167').Count -ne 2){Fail 'HANDLER_PIN_COUNT_MISMATCH'}
    $t=$t.Replace('4D483035F7816D052B780C31537F2CBF327F3941AC86410C7FE7399BDD63F167',$state.HandlerSHA256)
    if([regex]::Matches($t,'6510F9CF4A73A64B85A505B60210EC8B600B6E360D92740080EF6025993FF9DA').Count -ne 2){Fail 'GAME_PIN_COUNT_MISMATCH'}
    $t=$t.Replace('6510F9CF4A73A64B85A505B60210EC8B600B6E360D92740080EF6025993FF9DA',$world.GameSHA256)
    $t=Replace-One $t '3C1AB5D6192FC49971BBB206D68A32CCB528C18EC1D6D5A13751870BE9293DA2' $world.LoginSHA256
    $scopeHash=Hash (Join-Path $runtime 'Game\cp03-db-scope.cfg')
    Assert-Hash (Join-Path $runtime 'Login\cp03-db-scope.cfg') $scopeHash
    $t=Replace-One $t 'RequireHash(Path.Combine(dir,"config_"+Environment.MachineName+".cfg"),ConfigHash);' ('RequireHash(Path.Combine(dir,"cp03-db-scope.cfg"),"'+$scopeHash+'"); RequireHash(Path.Combine(dir,"config_"+Environment.MachineName+".cfg"),ConfigHash);')
    $t=Replace-One $t 'throw new InvalidOperationException("Target ports busy. Stop the previous launcher locally with Enter; no processes terminated.");' 'throw new InvalidOperationException("PORT_IN_USE");'
    $t=Replace-One $t 'if(!File.Exists(p)||FileHash(p)!=expected)throw new InvalidOperationException("Missing or unexpected file: "+p);' 'if(!File.Exists(p))throw new InvalidOperationException(p.EndsWith(".dll",StringComparison.OrdinalIgnoreCase)?"DEPENDENCY_MISSING":p.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?"SERVER_EXE_MISSING":"CONFIG_MISSING"); if(FileHash(p)!=expected)throw new InvalidOperationException("RUNTIME_PIN_MISMATCH");'
    $t=Replace-One $t 'Log(role+": "+e.Data.Replace(conn,"[redacted]").Replace(password,"[redacted]"));' 'Log(role+": "+Cp03ChildLine(role,e.Data));'
    $t=Replace-One $t 'for(int i=0;i<120;i++){if(p.HasExited)throw new InvalidOperationException("Server exited before readiness");if(OwnedPorts(p,ports))return;Thread.Sleep(250);}throw new InvalidOperationException("Server listener readiness timeout");' 'for(int i=0;i<120;i++){if(System.Threading.Volatile.Read(ref Cp03ChildFailure)!=null)throw new InvalidOperationException(System.Threading.Volatile.Read(ref Cp03ChildFailure));if(p.HasExited)throw new InvalidOperationException(ports[0]==5816?"GAME_EXITED":"LOGIN_EXITED");if(OwnedPorts(p,ports)&&(ports[0]!=5816||System.Threading.Volatile.Read(ref Cp03WorldReady)==1))return;Thread.Sleep(250);}throw new InvalidOperationException("START_TIMEOUT");'
    Write-Text $p $t
    $p=Join-Path $src 'IntegratedAlbetrosLifecycle.cs';$t=[IO.File]::ReadAllText($p)
    $t=Replace-One $t 'BindAddress=PrivateEndpoint.Resolve("169.254.68.168");' 'Cp03ChildFailure=null; System.Threading.Interlocked.Exchange(ref Cp03WorldReady,0); Cp03Phase("PREFLIGHT"); BindAddress=PrivateEndpoint.Resolve("169.254.68.168");'
    $t=Replace-One $t 'VerifyDatabase(password); VerifyFiles(); FreePorts();' 'Cp03Phase("DATABASE"); VerifyDatabase(password); VerifyFiles(); FreePorts();'
    $t=Replace-One $t 'var game=Launch("Game",password); AwaitPorts(game,5816);' 'Cp03Phase("GAME_START"); var game=Launch("Game",password); AwaitPorts(game,5816);'
    $t=Replace-One $t 'var login=Launch("Login",password); AwaitPorts(login,9959,9960);' 'Cp03Phase("LOGIN_START"); var login=Launch("Login",password); AwaitPorts(login,9959,9960);'
    Write-Text $p $t
    $p=Join-Path $src 'Launcher.cs';$t=[IO.File]::ReadAllText($p)
    $marker='using(var guard=new FileStream(Path.Combine(Root,"launcher.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){'
    $t=Replace-One $t $marker ($marker+[Environment]::NewLine+'            if(args.Length==1&&args[0]=="--cp03-start-stop")return Program.Cp03Smoke();')
    Write-Text $p $t
    $smoke=@'
using System;
using System.Text.RegularExpressions;
using MySql.Data.MySqlClient;
partial class Program {
    static string Cp03ChildFailure; static int Cp03WorldReady;
    static string Cp03CurrentPhase="PREFLIGHT";
    static void Cp03Phase(string phase){Cp03CurrentPhase=phase;Log("CP03_PHASE "+phase);}
    static string Cp03ChildLine(string role,string line){
        var m=Regex.Match(line,@"\bDB_SCOPE_[A-Z_]+\b");
        string error=null;
        if(m.Success)error=m.Value;
        else if(Regex.IsMatch(line,@"\ACP03_GAME_EXCEPTION_[A-Z0-9_]+\z"))error=line;
        else if(Regex.IsMatch(line,@"\ACP03_GAME_STAGE [A-Z_]+\z")){
            if(line=="CP03_GAME_STAGE WORLD_READY")System.Threading.Interlocked.Exchange(ref Cp03WorldReady,1);
            return line;
        }
        else if(line.Contains("FileNotFoundException")||line.Contains("FileLoadException")||line.Contains("BadImageFormatException"))error="DEPENDENCY_MISSING";
        else if(line.Contains("MySqlException"))error="MYSQL_CHILD_ERROR";
        else if(line.StartsWith("System.")&&line.Contains("Exception:"))error=role=="Game"?"GAME_START_EXCEPTION":"LOGIN_START_EXCEPTION";
        if(error!=null){System.Threading.Interlocked.CompareExchange(ref Cp03ChildFailure,error,null);return error;}
        if(line.Contains("Loaded config:"))return "CONFIG_LOADED";
        if(line.StartsWith("NATIVE_MAP_SYNC"))return "NATIVE_MAP_SYNC";
        if(line=="GRACEFUL_STOP_PASS")return line;
        m=Regex.Match(line,@"^SMap missing: ([0-9]+)$");
        if(m.Success)return "SMAP_MISSING_"+m.Groups[1].Value;
        return "SERVER_OUTPUT_REDACTED";
    }
    static string Cp03Reason(Exception e){
        if(e is MySqlException)return "MYSQL_ERROR_"+((MySqlException)e).Number;
        if(Cp03ChildFailure!=null)return Cp03ChildFailure;
        if(Regex.IsMatch(e.Message??"", @"\A(?:PORT_IN_USE|DEPENDENCY_MISSING|CONFIG_MISSING|SERVER_EXE_MISSING|RUNTIME_PIN_MISMATCH|GAME_EXITED|LOGIN_EXITED|START_TIMEOUT|DB_SCOPE_[A-Z_]+)\z"))return e.Message;
        if(e is System.IO.IOException)return "IO_FAILURE";
        if(e.Message.Contains("schema mismatch"))return "DB_SCHEMA_MISMATCH";
        if(e.Message.Contains("grants"))return "DB_GRANTS_MISMATCH";
        if(e.Message.Contains("TLS"))return "DB_TLS_FAILED";
        if(e.Message.Contains("database identity"))return "DB_IDENTITY_MISMATCH";
        if(e.Message.Contains("effective config"))return "CONFIG_MISMATCH";
        return Cp03CurrentPhase+"_PRECONDITION_FAILED";
    }
    internal static int Cp03Smoke(){
        string pass=Environment.GetEnvironmentVariable("CE_CP03_SMOKE_PASSWORD");
        Environment.SetEnvironmentVariable("CE_CP03_SMOKE_PASSWORD",null);
        if(String.IsNullOrEmpty(pass)){Log("CP03_START_FAIL PREFLIGHT CREDENTIAL_REQUIRED");return 2;}
        bool started=false,stopped=false;Cp03ChildFailure=null;
        try{
            StartServerPair(pass,"Champions_EU","520");
            started=IntegratedReady();
            if(started)Log("CP03_START_READY");
            else Log("CP03_START_FAIL "+Cp03CurrentPhase+" OWNED_PORTS_NOT_READY");
        }catch(Exception e){Log("CP03_START_FAIL "+Cp03CurrentPhase+" "+Cp03Reason(e));}
        finally{
            pass=null;
            try{if(HasIntegratedChildren){Cp03Phase("STOP");stopped=StopServerPair();if(!stopped)Log("CP03_STOP_FAIL STOP_UNCONFIRMED");}}
            catch(Exception){Log("CP03_STOP_FAIL STOP_EXCEPTION");}
        }
        if(started&&stopped&&!HasIntegratedChildren&&!Port(5816)&&!Port(9959)&&!Port(9960)){Log("CP03_START_STOP_PASS");return 0;}
        Log("CP03_START_STOP_UNVERIFIED");return 1;
    }
}
'@
    $extra=Join-Path $src 'Cp03Smoke.cs';Write-Text $extra $smoke
    $exe=Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'
    $rsp=@(foreach($line in Get-Content -LiteralPath (Join-Path $original 'Build\Launcher.rsp') -TotalCount 50){
        if($line.StartsWith('/out:')){'/out:"'+$exe+'"'}
        elseif($line.StartsWith('"'+$original+'\')){$line.Replace($original+'\',$src+'\')}
        else{$line}
    })+@('"'+$extra+'"')
    $rspPath=Join-Path $work 'Launcher-v2.rsp';Write-Text $rspPath (($rsp -join [Environment]::NewLine)+[Environment]::NewLine)
    Compile @("@$rspPath") 'LAUNCHER_BUILD_FAILED'
    foreach($dll in Get-ChildItem -LiteralPath (Join-Path $runtime 'Game') -File -Filter '*.dll'){
        if($dll.Name -eq 'MySqlHandler.dll'){continue}
        Copy-Item -LiteralPath $dll.FullName -Destination (Join-Path $build $dll.Name) -Force
        Assert-Hash (Join-Path $build $dll.Name) (Hash $dll.FullName)
    }
    Copy-Item -LiteralPath (Join-Path $runtime 'Game\Albetros.Game.exe.config') -Destination ($exe+'.config') -Force
    $state.LauncherSHA256=Hash $exe;$state.Build='PASS'
    $state.Step='Credentials'
    if(!$Interactive){$state.Status='BLOCKED';$state.Reason='ISOLATED_CREDENTIAL_REQUIRED';Save-Result;exit 2}
    if(!(Test-Path -LiteralPath $mysql)){Fail 'MYSQL_CLIENT_MISSING'}
    $secret=Read-Host 'Existing ce_cp03_local password (local only)' -AsSecureString
    try{$runtimePassword=[Net.NetworkCredential]::new('',$secret).Password}finally{$secret.Dispose()}
    if(!$runtimePassword){Fail 'ISOLATED_CREDENTIAL_REQUIRED'}
    $state.Step='SchemaValidation'
    $actual=Invoke-ReadOnlySql $runtimePassword "SELECT CONCAT('I:',CURRENT_USER()); SELECT CONCAT('D:',DATABASE()); SELECT CONCAT('R:',CURRENT_ROLE()); SELECT CONCAT('T:',TABLE_NAME) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_type='BASE TABLE'; SELECT CONCAT('P:',ROUTINE_NAME) FROM information_schema.routines WHERE routine_schema=DATABASE() AND routine_type='PROCEDURE';"
    $expected=@("I:$user@127.0.0.1","D:$schema",'R:NONE')+$tables+$routines
    if(@(Compare-Object ($expected|Sort-Object) (($actual -split '\r?\n')|Sort-Object) -CaseSensitive).Count){Fail 'DB_SCHEMA_OR_IDENTITY_MISMATCH'}
    $state.Schema='PASS:42 tables/19 procedures; import skipped'
    $state.Step='Lifecycle'
    Ports-Free
    $before=if(Test-Path -LiteralPath $log){@(Get-Content -LiteralPath $log).Count}else{0}
    $info=New-Object Diagnostics.ProcessStartInfo;$info.FileName=$exe;$info.Arguments='--cp03-start-stop';$info.WorkingDirectory=$build;$info.UseShellExecute=$false
    $info.EnvironmentVariables['CE_CP03_SMOKE_PASSWORD']=$runtimePassword
    $p=New-Object Diagnostics.Process;$p.StartInfo=$info
    try{
        if(!$p.Start()){Fail 'LAUNCHER_START_FAILED'}
        $startedLauncher=$true;$info.EnvironmentVariables.Remove('CE_CP03_SMOKE_PASSWORD')
        if(!$p.WaitForExit(240000)){Fail 'LAUNCHER_TIMEOUT_NO_FORCED_STOP'}
        if(!(Test-Path -LiteralPath $log)){Fail 'LAUNCHER_LOG_MISSING'}
        $lines=@(Get-Content -LiteralPath $log|Select-Object -Skip $before)
        if(@($lines -match 'CP03_START_READY').Count -and @($lines -match 'STARTUP_PASS').Count){$state.Start='PASS'}
        if(@($lines -match 'GAME_GRACEFUL_STOP_CONFIRMED').Count -and @($lines -match 'CP03_START_STOP_PASS').Count){$state.Stop='PASS'}
        $first=@($lines|Where-Object {$_ -match 'CP03_START_FAIL [A-Z_]+ [A-Z0-9_]+'}|Select-Object -First 1)
        if($first.Count -and $first[0] -match 'CP03_START_FAIL ([A-Z_]+) ([A-Z0-9_]+)'){$state.Step=$Matches[1];$state.Start='FAIL';Fail $Matches[2]}
        if($p.ExitCode -ne 0 -or $state.Start -ne 'PASS' -or $state.Stop -ne 'PASS'){$state.Step='STOP';$state.Stop='UNVERIFIED';Fail 'STOP_OR_LIFECYCLE_UNCONFIRMED'}
        Ports-Free
    }finally{$p.Dispose()}
    $state.Status='PASS';$state.Step='Complete';Save-Result
}catch{
    $state.Status=if($state.Step -in @('Credentials','SchemaValidation')){'BLOCKED'}else{'UNVERIFIED'}
    $message=$_.Exception.Message
    $state.Reason=if($message -match '\A[A-Z][A-Z0-9_]+\z'){$message}else{$state.Step.ToUpperInvariant()+'_FAILED'}
    Save-Result;exit 1
}finally{$runtimePassword=$null}
