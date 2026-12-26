using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Linq;
using MySql.Data.MySqlClient;

partial class Program {
 const string Db="ce_cp03_native5987_test", User="ce_cp03_local";
 static readonly string Runtime=AppDomain.CurrentDomain.BaseDirectory;
 static readonly string ConfigHash=RuntimePins.SharedConfig;
 static readonly string XmlHash=RuntimePins.SharedConfigXml;
 static string BindAddress="127.0.0.1", Realm, ChallengeSize;
 static readonly object Gate=new object();
 static readonly List<Process> Children=new List<Process>();
 internal static readonly string LogFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"launch-native5987.log");
 static string ReadSecret(){var b=new StringBuilder();while(true){var k=Console.ReadKey(true);if(k.Key==ConsoleKey.Enter){Console.WriteLine();return b.ToString();}if(k.Key==ConsoleKey.Backspace){if(b.Length>0)b.Length--;continue;}if(!char.IsControl(k.KeyChar))b.Append(k.KeyChar);}}
 static string RandomHex(){var b=new byte[24];using(var r=RandomNumberGenerator.Create())r.GetBytes(b);return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
 static string Conn(string user,string pass){return new MySqlConnectionStringBuilder{Server="127.0.0.1",Port=3306,UserID=user,Password=pass,Database=Db,SslMode=MySqlSslMode.Required,Pooling=false,ConnectionTimeout=5}.ConnectionString;}
 static object Query(MySqlConnection c,string sql){using(var q=new MySqlCommand(sql,c)){q.CommandTimeout=10;return q.ExecuteScalar();}}
 static int Count(MySqlConnection c,string sql){return Convert.ToInt32(Query(c,sql));}
 internal static void Log(string line){lock(Gate){Console.WriteLine(line);File.AppendAllText(LogFile,DateTime.UtcNow.ToString("o")+" "+line+Environment.NewLine);}}
 static bool Port(int p){return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==p);}
 static void FreePorts(){if(new[]{9959,9960,5816}.Any(Port))throw new InvalidOperationException("Target ports busy: a server already runs on this PC. Stop it in the window that started it. Nothing was ended.");}
 static string FileHash(string p){using(var sha=SHA256.Create())using(var f=File.OpenRead(p))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
 static string Dir(string role){return Runtime;}
 static void RequireHash(string p,string expected){if(!File.Exists(p)||FileHash(p)!=expected)throw new InvalidOperationException("Missing or unexpected file: "+p);}
 static void VerifyFiles(){
  RequireHash(Path.Combine(Dir("Game"),"Albetros.Game.exe"),RuntimePins.GameExe);
  RequireHash(Path.Combine(Dir("Game"),"Albetros.Core.dll"),RuntimePins.AlbetrosCoredll);
  RequireHash(Path.Combine(Dir("Game"),"Albetros.Encryption.dll"),RuntimePins.AlbetrosEncryptiondll);
  RequireHash(Path.Combine(Dir("Login"),"Albetros.Login.exe"),RuntimePins.LoginExe);
  RequireHash(Path.Combine(Dir("Login"),"Albetros.Game.exe"),RuntimePins.GameExe);
  RequireHash(Path.Combine(Dir("Login"),"Albetros.Core.dll"),RuntimePins.AlbetrosCoredll);
  RequireHash(Path.Combine(Dir("Login"),"Albetros.Encryption.dll"),RuntimePins.AlbetrosEncryptiondll);
  RequireHash(Path.Combine(Dir("Game"),"MySqlHandler.dll"),RuntimePins.MySqlHandlerdll);
  RequireHash(Path.Combine(Dir("Game"),"DMapLoader.dll"),RuntimePins.DMapLoaderdll);
  RequireHash(Path.Combine(Dir("Login"),"MySqlHandler.dll"),RuntimePins.MySqlHandlerdll);
  RequireHash(Path.Combine(Dir("Login"),"DMapLoader.dll"),RuntimePins.DMapLoaderdll);
  foreach(var role in new[]{"Game","Login"}){
   var dir=Dir(role);var exe=Path.Combine(dir,"Albetros."+role+".exe");
    if(role=="Game")RequireHash(Path.Combine(dir,"BouncyCastle.Cryptography.dll"),"D9A58C84BAA55A12684CD2381BCA03C8F2A9CBAE21A6BF1E9EBD65F495629721");
   RequireHash(Path.Combine(dir,"config_"+Environment.MachineName+".cfg"),ConfigHash);
   RequireHash(Path.Combine(dir,Environment.MachineName+".cfg.xml"),XmlHash);
   RequireHash(exe+".config",role=="Game"?RuntimePins.GameExeConfig:RuntimePins.LoginExeConfig);
   var cfg=File.ReadAllLines(Path.Combine(dir,"config_"+Environment.MachineName+".cfg"));
   foreach(var line in new[]{"String:Database.Host = 127.0.0.1","String:Database.User = "+User,"String:Database.Name = "+Db,"String:Game.IP = "+(BotTest?RealmAddress:BindAddress)})
    if(cfg.Count(x=>x.Trim()==line)!=1)throw new InvalidOperationException("Unexpected effective config: "+role);
  }
 }
 static void Tls(MySqlConnection c){using(var q=new MySqlCommand("SHOW SESSION STATUS LIKE 'Ssl_cipher'",c))using(var r=q.ExecuteReader()){if(!r.Read()||String.IsNullOrEmpty(r.GetString(1)))throw new InvalidOperationException("TLS not negotiated");}}
 // The 42 tables of the original, GroundItemEscrow once the owner has run Add-GroundItems.cmd, the three of the clans after Add-ClanTables.cmd, and DetainedItem after Add-DetainedItems.cmd.
 static bool KnownTables(MySqlConnection c){
  return Count(c,"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND LOWER(table_name) NOT IN ('grounditemescrow','clan','clanmember','clanrelation','detaineditem')")==42;
 }
 static void VerifyDatabase(string password){
  using(var c=new MySqlConnection(Conn(User,password))){c.Open();Tls(c);
   if(Convert.ToString(Query(c,"SELECT DATABASE()"))!=Db||Convert.ToString(Query(c,"SELECT CURRENT_USER()"))!=User+"@127.0.0.1"||Convert.ToString(Query(c,"SELECT CURRENT_ROLE()"))!="NONE")throw new InvalidOperationException("Unexpected database identity or active role");
   if(!KnownTables(c)||Count(c,"SELECT COUNT(*) FROM information_schema.routines WHERE routine_schema=DATABASE()")!=19)throw new InvalidOperationException("Database schema mismatch");
   const string grantee="GRANTEE=CONCAT(QUOTE('ce_cp03_local'),'@',QUOTE('127.0.0.1'))";
   if(Count(c,"SELECT COUNT(DISTINCT PRIVILEGE_TYPE) FROM information_schema.SCHEMA_PRIVILEGES WHERE "+grantee+" AND TABLE_SCHEMA=DATABASE() AND PRIVILEGE_TYPE IN ('SELECT','INSERT','UPDATE','DELETE','EXECUTE') AND IS_GRANTABLE='NO'")!=5 ||
      Count(c,"SELECT COUNT(*) FROM information_schema.SCHEMA_PRIVILEGES WHERE "+grantee+" AND (TABLE_SCHEMA<>DATABASE() OR PRIVILEGE_TYPE NOT IN ('SELECT','INSERT','UPDATE','DELETE','EXECUTE') OR IS_GRANTABLE='YES')")!=0 ||
      Count(c,"SELECT COUNT(*) FROM information_schema.USER_PRIVILEGES WHERE "+grantee+" AND (PRIVILEGE_TYPE<>'USAGE' OR IS_GRANTABLE='YES')")!=0)throw new InvalidOperationException("Unexpected visible recovery grants");
   Query(c,"SELECT COUNT(*) FROM accounts");Query(c,"CALL GetNobilityPageMax()");
  }
 }
 static string GetPassword(){
  Console.Write("Type EXISTING to use current runtime password, ROTATE to request local reset, or Enter to cancel: ");
  var mode=Console.ReadLine();
  if(mode=="EXISTING"){Console.Write("Enter existing runtime MySQL password: ");var p=ReadSecret();if(String.IsNullOrEmpty(p))throw new InvalidOperationException("Password required");return p;}
  if(mode!="ROTATE")return null;
  FreePorts();VerifyFiles();
  Console.Write("Enter MySQL root password locally: ");var root=ReadSecret();
  using(var c=new MySqlConnection(Conn("root",root))){c.Open();Tls(c);
   if(!KnownTables(c)||Count(c,"SELECT COUNT(*) FROM information_schema.routines WHERE routine_schema=DATABASE()")!=19)throw new InvalidOperationException("Database schema mismatch");
   if(Count(c,"SELECT COUNT(*) FROM mysql.user WHERE User='ce_cp03_local' AND Host='127.0.0.1' AND account_locked='N' AND password_expired='N' AND plugin='caching_sha2_password' AND ssl_type='ANY'")!=1)throw new InvalidOperationException("Dedicated runtime account prerequisites not met");
   const string g="GRANTEE=CONCAT(QUOTE('ce_cp03_local'),'@',QUOTE('127.0.0.1'))";
   if(Count(c,"SELECT COUNT(DISTINCT PRIVILEGE_TYPE) FROM information_schema.SCHEMA_PRIVILEGES WHERE "+g+" AND TABLE_SCHEMA=DATABASE() AND PRIVILEGE_TYPE IN ('SELECT','INSERT','UPDATE','DELETE','EXECUTE') AND IS_GRANTABLE='NO'")!=5 ||
      Count(c,"SELECT COUNT(*) FROM information_schema.SCHEMA_PRIVILEGES WHERE "+g+" AND (TABLE_SCHEMA<>DATABASE() OR PRIVILEGE_TYPE NOT IN ('SELECT','INSERT','UPDATE','DELETE','EXECUTE') OR IS_GRANTABLE='YES')")!=0 ||
      Count(c,"SELECT COUNT(*) FROM information_schema.USER_PRIVILEGES WHERE "+g+" AND (PRIVILEGE_TYPE<>'USAGE' OR IS_GRANTABLE='YES')")!=0 ||
      Count(c,"SELECT COUNT(*) FROM mysql.tables_priv WHERE User='ce_cp03_local' AND Host='127.0.0.1'")!=0 ||
      Count(c,"SELECT COUNT(*) FROM mysql.columns_priv WHERE User='ce_cp03_local' AND Host='127.0.0.1'")!=0 ||
      Count(c,"SELECT COUNT(*) FROM mysql.procs_priv WHERE User='ce_cp03_local' AND Host='127.0.0.1'")!=0)throw new InvalidOperationException("Unexpected runtime account grants");
   Console.Write("Change ONLY the dedicated runtime account password? Type YES locally: ");if(Console.ReadLine()!="YES")return null;
   FreePorts();var p=RandomHex();
   using(var q=new MySqlCommand("ALTER USER 'ce_cp03_local'@'127.0.0.1' IDENTIFIED WITH caching_sha2_password BY '"+p+"' REQUIRE SSL",c))q.ExecuteNonQuery();
   Log("DEDICATED_RUNTIME_PASSWORD_ROTATED_LOCAL_CONFIRMATION");return p;
  }
 }
 static Process GameChild;
 static int GameStopConfirmed, WorldReady; static string GameFailure;
 internal static string StopDiagnostic(Exception error,[System.Runtime.CompilerServices.CallerMemberName] string method=""){
  string reason="method="+method;
  for(var e=error;e!=null;e=e.InnerException){
   reason+=(e==error?" type=":" inner=")+e.GetType().Name;
   var sql=e as MySql.Data.MySqlClient.MySqlException;
   if(sql!=null)reason+=" mysql="+sql.Number;
  }
  return reason;
 }
 internal static volatile string StopFailure;
 static bool GracefulStop(Process game){
  StopFailure=null;
  if(game==null)return true;
  if(!game.HasExited){
   game.StandardInput.WriteLine("/shutdown");game.StandardInput.Flush();
   var wait=Stopwatch.StartNew();
   while(!game.WaitForExit(100)){
    if(StopFailure!=null)return false;
    if(wait.ElapsedMilliseconds>=120000){StopFailure="Game did not respond within two minutes.";Log("GRACEFUL_STOP_TIMEOUT");return false;}
   }
  }
  game.WaitForExit();
  if(game.ExitCode!=0||Volatile.Read(ref GameStopConfirmed)!=1){Log("GRACEFUL_STOP_UNCONFIRMED");return false;}
  Log("GAME_GRACEFUL_STOP_CONFIRMED");return true;
 }
 static Process Launch(string role,string password){
  var dir=Dir(role);var exe=Path.Combine(dir,"Albetros."+role+".exe");
  var info=new ProcessStartInfo(exe){WorkingDirectory=dir,UseShellExecute=false,RedirectStandardInput=role=="Game",RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};
  info.EnvironmentVariables["ALBETROS_PRIVATE_BIND_IP"]=BindAddress;
  info.EnvironmentVariables["ALBETROS_LOCAL_DB_PASSWORD"]=password;
  var conn=Conn(User,password);info.EnvironmentVariables["ALBETROS_LOCAL_DB_CONNECTION"]=conn;
  foreach(var k in new[]{"ALBETROS_NATIVE5987_ENABLED","ALBETROS_NATIVE5987_REALM","ALBETROS_NATIVE5987_CHALLENGE_SIZE"})info.EnvironmentVariables.Remove(k);
  info.EnvironmentVariables.Remove("ALBETROS_GAME_NATIVE5987");
  info.EnvironmentVariables.Remove("ALBETROS_CLIENT_LOGIN_IP");
  info.EnvironmentVariables.Remove("ALBETROS_BOT_TEST");
  if(BotTest)info.EnvironmentVariables["ALBETROS_BOT_TEST"]=BindAddress; // the only address of both servers
  if(role=="Login"&&Realm!=null&&!BotTest&&PrivateEndpoint.IsAddressOfThisPc(OriginalClientPin.EndpointAddress))info.EnvironmentVariables["ALBETROS_CLIENT_LOGIN_IP"]=OriginalClientPin.EndpointAddress;
  if(role=="Game"&&Realm!=null)info.EnvironmentVariables["ALBETROS_GAME_NATIVE5987"]="1";
  if(role=="Login"&&Realm!=null){info.EnvironmentVariables["ALBETROS_NATIVE5987_ENABLED"]="1";info.EnvironmentVariables["ALBETROS_NATIVE5987_REALM"]=Realm;info.EnvironmentVariables["ALBETROS_NATIVE5987_CHALLENGE_SIZE"]=ChallengeSize;}
  var p=new Process{StartInfo=info};
  DataReceivedEventHandler h=(sender,e)=>{if(e.Data!=null){if(role=="Game"&&e.Data.StartsWith("GRACEFUL_STOP_FAILED ",StringComparison.Ordinal))StopFailure=e.Data;if(role=="Game"&&e.Data=="GRACEFUL_STOP_PASS")Interlocked.Exchange(ref GameStopConfirmed,1);if(role=="Game"&&e.Data=="CP03_GAME_STAGE WORLD_READY")Interlocked.Exchange(ref WorldReady,1);if(role=="Game"&&e.Data.StartsWith("CP03_GAME_EXCEPTION_",StringComparison.Ordinal))Interlocked.CompareExchange(ref GameFailure,e.Data,null);try{Log(role+": "+e.Data.Replace(conn,"[redacted]").Replace(password,"[redacted]"));}catch(IOException){}}};
  if(role=="Game" && BotTest) p.OutputDataReceived+=CaptureLoginCheck;
  p.OutputDataReceived+=h;p.ErrorDataReceived+=h;
  if(!p.Start())throw new InvalidOperationException("Failed to start "+role);
  Children.Add(p);if(role=="Game")GameChild=p;p.BeginOutputReadLine();p.BeginErrorReadLine();Log(role+" PID "+p.Id);return p;
 }
 static void AwaitPorts(Process p,params int[] ports){for(int i=0;i<240;i++){if(Volatile.Read(ref GameFailure)!=null)throw new InvalidOperationException(GameFailure);if(p.HasExited)throw new InvalidOperationException("Server exited before readiness");if(OwnedPorts(p,ports)&&(ports[0]!=5816||Volatile.Read(ref WorldReady)==1))return;Thread.Sleep(250);}throw new InvalidOperationException("Server listener readiness timeout");}
 // A local, same-Windows-user, same-session signal; no TCP administrative endpoint.
 static string LocalStopEventName(){
  return @"Local\ClassicEvolution.Native5987.Stop."+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
 }
 static EventWaitHandle CreateLocalStopEvent(string name){
  var sid=System.Security.Principal.WindowsIdentity.GetCurrent().User;
  var acl=new System.Security.AccessControl.EventWaitHandleSecurity();
  acl.SetAccessRuleProtection(true,false);
  acl.AddAccessRule(new System.Security.AccessControl.EventWaitHandleAccessRule(sid,
   System.Security.AccessControl.EventWaitHandleRights.FullControl,System.Security.AccessControl.AccessControlType.Allow));
  bool created;
  var e=new EventWaitHandle(false,EventResetMode.AutoReset,name,out created,acl);
  if(!created){e.Dispose();throw new InvalidOperationException("Local stop event already exists");}
  return e;
 }
 static bool SignalLocalStop(string name){
  try{
   using(var e=EventWaitHandle.OpenExisting(name,System.Security.AccessControl.EventWaitHandleRights.Modify)){
    return e.Set();
   }
  }catch(WaitHandleCannotBeOpenedException){return false;}
 }
 static bool IsStopCommand(string command){
  if(command==null)return false;
  command=command.Trim().ToLowerInvariant();
  return command==""||command=="stop"||command=="shutdown"||command=="/shutdown"||command=="/exit"||command=="/quit"||command=="/close";
 }
 static int Main(string[] args){
  try{
   if(args.Length==1&&args[0]=="--stop-local"){
    if(!SignalLocalStop(LocalStopEventName())){Console.WriteLine("LOCAL_STOP_NOT_RUNNING");return 1;}
    Console.WriteLine("LOCAL_STOP_REQUESTED; check launcher log for GAME_GRACEFUL_STOP_CONFIRMED.");return 0;
   }
   if((args.Length!=2&&args.Length!=5)||(args[0]!="--private"&&args[0]!="--private-check"))throw new InvalidOperationException("Use --private[-check] IP [--native5987 REALM 520|653]");
   BindAddress=PrivateEndpoint.Resolve(args[1]);
   if(BindAddress=="127.0.0.1")throw new InvalidOperationException("Isolated private adapter required");
   if(args.Length==5){if(args[2]!="--native5987"||args[3].Length<1||args[3].Length>16||args[3].Any(ch=>ch<33||ch>126)||(args[4]!="520"&&args[4]!="653"))throw new InvalidOperationException("Invalid explicit native test settings");Realm=args[3];ChallengeSize=args[4];}
   VerifyFiles();
   if(args[0]=="--private-check"){Console.WriteLine("PRIVATE_CHECK PASS; pinned binaries, machine configs, private adapter. No database or process changes.");Console.WriteLine("PORTS_BUSY="+new[]{9959,9960,5816}.Any(Port));return 0;}
   FreePorts();
   if(Realm!=null){Console.WriteLine("Experimental Native5987; compatibility UNVERIFIED: realm="+Realm+" challenge="+ChallengeSize);Console.Write("Type TEST to confirm isolated native test: ");if(Console.ReadLine()!="TEST")return 1;}
   var pass=GetPassword();if(pass==null)return 1;
   VerifyDatabase(pass);VerifyFiles();FreePorts();Log("RUNTIME_DATABASE_PASS");
   var game=Launch("Game",pass);AwaitPorts(game,5816);
   var login=Launch("Login",pass);AwaitPorts(login,9959,9960);
   pass=null;
   Log("STARTUP_PASS Game 5816; Login 9959/9960. Gameplay not verified.");
   using(var stop=CreateLocalStopEvent(LocalStopEventName())){
    Log("LOCAL_STOP_READY; run Stop-Native5987.cmd in a separate console");
    var input=new Thread(()=>{
     try{
      while(true){
       var command=Console.ReadLine();
       if(command==null)return;
       if(IsStopCommand(command)){stop.Set();return;}
       Console.WriteLine("Use stop or Enter, or Stop-Native5987.cmd.");
      }
     }catch(IOException){}catch(ObjectDisposedException){}
    });input.IsBackground=true;input.Start();
    while(true){
     if(game.HasExited){game.WaitForExit();Log("GAME_EXITED_WITHOUT_LOCAL_STOP");return 1;}
     if(!stop.WaitOne(500))continue;
     Log("LOCAL_STOP_RECEIVED");
     try{if(GracefulStop(game))return 0;if(game.HasExited)return 1;}
     catch(Exception error){Log("GRACEFUL_STOP_REQUEST_FAIL "+Program.StopDiagnostic(error));if(game.HasExited)return 1;}
     Console.WriteLine("Save not confirmed. Retry Stop-Native5987.cmd.");
    }
   }
  }catch(MySqlException e){Console.Error.WriteLine("MYSQL_FAIL number="+e.Number+" sqlstate="+(e.SqlState??"UNKNOWN"));return 1;}
  catch(Exception e){Console.Error.WriteLine("STARTUP_FAIL "+StopDiagnostic(e));return 1;}
  finally{foreach(var p in Children.AsEnumerable().Reverse()){try{if(!p.HasExited){if(Object.ReferenceEquals(p,GameChild)){Log("GAME_LEFT_RUNNING; no forced termination");}else{p.Kill();p.WaitForExit(5000);}}}catch(Exception){Console.Error.WriteLine("Child stop failed; inspect PID "+p.Id);}finally{p.Dispose();}}}
 }
}
