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
 const string Db="albetros_recovery_task02_20261129", User="albetros_recovery_local";
 const string Runtime=@"D:\CQ GPT\Albetros1.1 source";
 const string Stage=@"D:\CQ GPT\Albetros1.1 source\OriginalLocalBuild-20261129\Task12-SessionPersistence\Build";
 static string BindAddress="127.0.0.1";
 static bool PrivateMode;
 static readonly string BaseDir=AppDomain.CurrentDomain.BaseDirectory;
 static readonly object Gate=new object();
 static readonly List<Process> Children=new List<Process>();
 static string ReadSecret(){var b=new StringBuilder();while(true){var k=Console.ReadKey(true);if(k.Key==ConsoleKey.Enter){Console.WriteLine();return b.ToString();}if(k.Key==ConsoleKey.Backspace){if(b.Length>0)b.Length--;continue;}if(!char.IsControl(k.KeyChar))b.Append(k.KeyChar);}}
 static string Conn(string user,string password){return new MySqlConnectionStringBuilder{Server="127.0.0.1",Port=3306,UserID=user,Password=password,Database=Db,SslMode=MySqlSslMode.Required,Pooling=false,ConnectionTimeout=5}.ConnectionString;}
 static object Query(MySqlConnection c,string sql){using(var q=new MySqlCommand(sql,c))return q.ExecuteScalar();}
 static void Log(string line){lock(Gate){Console.WriteLine(line);File.AppendAllText(Path.Combine(BaseDir,"launch-status.log"),DateTime.UtcNow.ToString("o")+" "+line+Environment.NewLine);}}
 static bool Port(int port){return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==port);}
 static string FileHash(string path){using(var sha=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
 static string RuntimeDir(string role){return Path.Combine(Runtime,"Albetros."+role,@"bin\Debug");}
 static string PrivateExe(string role){return Path.Combine(RuntimeDir(role),"Albetros."+role+".exe");}
 static void VerifyPrivateFiles(){
   foreach(string role in new[]{"Game","Login"}){
     var original=Path.Combine(RuntimeDir(role),"Albetros."+role+".exe");
     var staged=Path.Combine(Stage,"Albetros."+role+".exe");
     var pinned=role=="Game"?"7B9FB43DAF87353B4FD27B0717160DC8456BCEF992A817C2E128549979975DBF":"69063359F4512DCF37028C663F27570D8DBBAD16A6847EA4AD0D0C4C4889305B";
     if(!File.Exists(original)||!File.Exists(original+".config")||!File.Exists(Path.Combine(RuntimeDir(role),Environment.MachineName+".cfg.xml"))||!File.Exists(staged)||FileHash(staged)!=pinned)
       throw new InvalidOperationException("Private runtime prerequisites failed: "+role);
     if(FileHash(Path.Combine(RuntimeDir(role),"Albetros.Core.dll"))!="039CE0925E2B49C3B93003420F7D78B460356E24379025A3C2618662CA2B5394")throw new InvalidOperationException("P0 Core hash mismatch: "+role);
     var target=PrivateExe(role);
     if(File.Exists(target)&&FileHash(target)!=pinned)throw new InvalidOperationException("Existing private runtime differs: "+role);
     if(File.Exists(target+".config")&&FileHash(target+".config")!=FileHash(original+".config"))throw new InvalidOperationException("Existing private configuration differs: "+role);
   }
 }
 static void PreparePrivateFiles(){
   VerifyPrivateFiles();
   foreach(string role in new[]{"Game","Login"}){
     var original=Path.Combine(RuntimeDir(role),"Albetros."+role+".exe");
     var target=PrivateExe(role);
     if(!File.Exists(target))File.Copy(Path.Combine(Stage,"Albetros."+role+".exe"),target,false);
     if(!File.Exists(target+".config"))File.Copy(original+".config",target+".config",false);
   }
   VerifyPrivateFiles();
 }
 static void VerifyEffectiveConfig(string role){
   var dir=RuntimeDir(role);
   var cfg=Path.Combine(dir,"config_"+Environment.MachineName+".cfg");
   if(!File.Exists(cfg))cfg=Path.Combine(dir,"config_default.cfg");
   var expected=new Dictionary<string,string>(StringComparer.Ordinal){
     {"Database.Host","127.0.0.1"},{"Database.User",User},{"Database.Name",Db},{"Game.IP",BindAddress}};
   var seen=new HashSet<string>(StringComparer.Ordinal);
   foreach(var line in File.ReadLines(cfg)){
     if(line.Length==0||line.StartsWith("//",StringComparison.Ordinal))continue;
     int delimiter=line.IndexOf(" = ",StringComparison.Ordinal);
     if(delimiter<0)continue;
     var prefix=line.Substring(0,delimiter).Split(':');
     if(prefix.Length<2)throw new InvalidOperationException("Malformed effective configuration: "+role);
     string value;
     if(!expected.TryGetValue(prefix[1],out value))continue;
     if(prefix.Length!=2||!String.Equals(prefix[0],"String",StringComparison.OrdinalIgnoreCase)||
        !seen.Add(prefix[1])||!String.Equals(line.Substring(delimiter+3).Trim(),value,StringComparison.Ordinal))
       throw new InvalidOperationException("Effective configuration mismatch: "+role+" "+prefix[1]);
   }
   if(seen.Count!=expected.Count)throw new InvalidOperationException("Incomplete effective configuration: "+role);
 }
 static Process Launch(string role,string password){var dir=Path.Combine(Runtime,"Albetros."+role,@"bin\Debug");var exe=PrivateMode?PrivateExe(role):Path.Combine(dir,"Albetros."+role+".exe");if(!File.Exists(exe)||!File.Exists(Path.Combine(dir,Environment.MachineName+".cfg.xml"))||!File.Exists(exe+".config"))throw new Exception("Missing runtime configuration: "+role);
 VerifyEffectiveConfig(role);
 var info=new ProcessStartInfo(exe){WorkingDirectory=dir,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};
 if(PrivateMode)info.EnvironmentVariables["ALBETROS_PRIVATE_BIND_IP"]=BindAddress;else info.EnvironmentVariables.Remove("ALBETROS_PRIVATE_BIND_IP");
 info.EnvironmentVariables["ALBETROS_LOCAL_DB_PASSWORD"]=password;info.EnvironmentVariables["ALBETROS_LOCAL_DB_CONNECTION"]=Conn(User,password);
 var proc=new Process{StartInfo=info};DataReceivedEventHandler handler=(sender,e)=>{if(e.Data!=null)Log(role+": "+e.Data.Replace(password,"[redacted]"));};proc.OutputDataReceived+=handler;proc.ErrorDataReceived+=handler;
 if(!proc.Start())throw new Exception(role+" could not start");Children.Add(proc);proc.BeginOutputReadLine();proc.BeginErrorReadLine();Log(role+" PID "+proc.Id);return proc;}
 static string DatabaseCheckStage="initial";
 static object CheckQuery(MySqlConnection c,string stage,string sql){DatabaseCheckStage=stage;return Query(c,sql);}
 static string SafeSqlState(string state){return state!=null&&System.Text.RegularExpressions.Regex.IsMatch(state,@"\A[A-Z0-9]{5}\z")?state:"UNKNOWN";}
 static string ValidateRecoveryDatabase(string verifiedRoot,bool includeRoutineProbe){
 DatabaseCheckStage="root.credentials";
 // Retain the original root authorization and read-only schema checks.
 var root=verifiedRoot;
 if(root==null){Console.Write("Enter MySQL root password locally: ");root=ReadSecret();}
 DatabaseCheckStage="root.open";
 using(var c=new MySqlConnection(Conn("root",root))){c.Open();
 if(Convert.ToInt32(CheckQuery(c,"root.tables","SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE()"))!=42||Convert.ToInt32(CheckQuery(c,"root.routines","SELECT COUNT(*) FROM information_schema.routines WHERE routine_schema=DATABASE()"))!=19)throw new Exception("Database validation mismatch");
 if(Convert.ToInt32(CheckQuery(c,"root.account","SELECT COUNT(*) FROM mysql.user WHERE User='albetros_recovery_local' AND Host='127.0.0.1' AND account_locked='N' AND password_expired='N' AND plugin='caching_sha2_password' AND ssl_type='ANY'"))!=1)
   throw new InvalidOperationException("Existing recovery account prerequisites failed.");
 // Dedicated recovery account uses schema grants only; reject additional direct object grants.
 if(Convert.ToInt32(CheckQuery(c,"root.table_grants","SELECT COUNT(*) FROM mysql.tables_priv WHERE User='albetros_recovery_local' AND Host='127.0.0.1'"))!=0 ||
    Convert.ToInt32(CheckQuery(c,"root.column_grants","SELECT COUNT(*) FROM mysql.columns_priv WHERE User='albetros_recovery_local' AND Host='127.0.0.1'"))!=0 ||
    Convert.ToInt32(CheckQuery(c,"root.routine_grants","SELECT COUNT(*) FROM mysql.procs_priv WHERE User='albetros_recovery_local' AND Host='127.0.0.1'"))!=0)
   throw new InvalidOperationException("Unexpected direct recovery object grants.");
 }
 root=null;
 DatabaseCheckStage="recovery.credentials";
 Console.Write("Use existing dedicated recovery account without changing credentials? Type YES: ");
 if(Console.ReadLine()!="YES")return null;
 Console.Write("Enter existing recovery password locally: ");
 var password=ReadSecret();
 if(String.IsNullOrEmpty(password))throw new InvalidOperationException("Existing credential required.");
 DatabaseCheckStage="recovery.open";
 using(var c=new MySqlConnection(Conn(User,password))){
   c.Open();
   if(!String.Equals(Convert.ToString(CheckQuery(c,"recovery.identity","SELECT CURRENT_USER()")),User+"@127.0.0.1",StringComparison.Ordinal)||
      !String.Equals(Convert.ToString(CheckQuery(c,"recovery.schema","SELECT DATABASE()")),Db,StringComparison.Ordinal)||
      !String.Equals(Convert.ToString(CheckQuery(c,"recovery.role","SELECT CURRENT_ROLE()")),"NONE",StringComparison.Ordinal))
     throw new InvalidOperationException("Unexpected recovery session scope.");
   if(Convert.ToInt32(CheckQuery(c,"recovery.required_grants","SELECT COUNT(DISTINCT PRIVILEGE_TYPE) FROM information_schema.SCHEMA_PRIVILEGES WHERE GRANTEE=CONCAT(QUOTE('albetros_recovery_local'),'@',QUOTE('127.0.0.1')) AND TABLE_SCHEMA=DATABASE() AND PRIVILEGE_TYPE IN ('SELECT','INSERT','UPDATE','DELETE','EXECUTE') AND IS_GRANTABLE='NO'"))!=5 ||
      Convert.ToInt32(CheckQuery(c,"recovery.extra_schema_grants","SELECT COUNT(*) FROM information_schema.SCHEMA_PRIVILEGES WHERE GRANTEE=CONCAT(QUOTE('albetros_recovery_local'),'@',QUOTE('127.0.0.1')) AND (TABLE_SCHEMA<>DATABASE() OR PRIVILEGE_TYPE NOT IN ('SELECT','INSERT','UPDATE','DELETE','EXECUTE') OR IS_GRANTABLE='YES')"))!=0 ||
      Convert.ToInt32(CheckQuery(c,"recovery.global_grants","SELECT COUNT(*) FROM information_schema.USER_PRIVILEGES WHERE GRANTEE=CONCAT(QUOTE('albetros_recovery_local'),'@',QUOTE('127.0.0.1')) AND (PRIVILEGE_TYPE<>'USAGE' OR IS_GRANTABLE='YES')"))!=0)
     throw new InvalidOperationException("Unexpected visible recovery grants.");
   DatabaseCheckStage="recovery.tls";
   using(var q=new MySqlCommand("SHOW SESSION STATUS LIKE 'Ssl_cipher'",c))using(var r=q.ExecuteReader()){if(!r.Read()||String.IsNullOrEmpty(r.GetString(1)))throw new Exception("TLS not negotiated");}
   CheckQuery(c,"recovery.accounts_read","SELECT COUNT(*) FROM accounts");
   if(includeRoutineProbe) CheckQuery(c,"recovery.routine","CALL GetNobilityPageMax()");
 }
 return password;
 }
 static int CheckManagedHandler(){
   try{
     Console.WriteLine("Read-only managed handler check; no Game/Login startup or database changes.");
     Console.Write("Use existing dedicated recovery account? Type YES: ");
     if(Console.ReadLine()!="YES"){Console.WriteLine("HANDLER_CHECK_CANCELLED");return 1;}
     DatabaseCheckStage="handler.credentials";
     Console.Write("Enter existing recovery password locally: ");
     var password=ReadSecret();
     if(String.IsNullOrEmpty(password))throw new InvalidOperationException("Existing credential required.");
     DatabaseCheckStage="handler.configure";
     MySqlHandler.Connections.Open(new MySqlHandler.MySqlArgument{Host="127.0.0.1",Database=Db,User=User,Password=password});
     DatabaseCheckStage="handler.patch_notes.read";
     var reader=new MySqlHandler.MySqlReader(new MySqlHandler.MySqlCommand(MySqlHandler.MySqlCommandType.SELECT).Select("patch_notes"));
     int count=0;
     while(reader.Read()){reader.ReadUInt32("id");reader.ReadUInt16("version");count++;}
     Console.WriteLine("HANDLER_CHECK_PASS patch_notes_rows="+count+" (read-only; no server startup)");return 0;
   }catch(MySqlException e){Console.Error.WriteLine("HANDLER_CHECK_FAIL stage="+DatabaseCheckStage+" number="+e.Number+" sqlstate="+SafeSqlState(e.SqlState));return 1;}
   catch(Exception e){Console.Error.WriteLine("HANDLER_CHECK_FAIL stage="+DatabaseCheckStage+" type="+e.GetType().Name);return 1;}
 }
 static int Main(string[] args){
   // This branch is offline only: no database, process creation, or runtime promotion.
   if(args.Length==1&&args[0]=="--crypto262-check"){
     try{
       var review=Path.Combine(Runtime,@"OriginalLocalBuild-20261129\ConfigurationContractReview-20261202");
       int count=OfflineCandidateManifest.VerifyCrypto262(
         Path.Combine(review,"candidate-set.crypto262.review.json"),
         Path.Combine(review,"CandidateArtifacts-Crypto262-ReviewOnly"));
       Console.WriteLine("CRYPTO262_LAUNCHER_CHECK_PASS artifacts="+count+" runtimeAllowed=false");
       return 0;
     }catch(Exception e){
       Console.Error.WriteLine("CRYPTO262_LAUNCHER_CHECK_FAIL type="+e.GetType().Name);
       return 1;
     }
   }
   return ReviewMain(args);
 }
 static int ReviewMain(string[] args){ 
   try{
     if(args.Length==1&&args[0]=="--handler-check")return CheckManagedHandler();
     if(args.Length==1&&args[0]=="--db-check"){
       try{
         if(ValidateRecoveryDatabase(null,false)==null){Console.WriteLine("DB_CHECK_CANCELLED");return 1;}
         Console.WriteLine("DB_CHECK_PASS (connection and scoped read-only checks; no server startup)");return 0;
       }catch(MySqlException e){Console.Error.WriteLine("DB_CHECK_FAIL stage="+DatabaseCheckStage+" type=MySqlException number="+e.Number+" sqlstate="+SafeSqlState(e.SqlState));return 1;}
       catch(Exception e){Console.Error.WriteLine("DB_CHECK_FAIL stage="+DatabaseCheckStage+" type="+e.GetType().Name);return 1;}
     }
     if(args.Length==2&&(args[0]=="--private-check"||args[0]=="--private")){
       PrivateMode=true;BindAddress=PrivateEndpoint.Resolve(args[1]);
       if(BindAddress=="127.0.0.1")throw new InvalidOperationException("Private mode requires an assigned isolated endpoint.");
       VerifyPrivateFiles();
       VerifyEffectiveConfig("Game");VerifyEffectiveConfig("Login");
       if(args[0]=="--private-check"){Console.WriteLine("PRIVATE_CHECK PASS "+BindAddress+" (files, adapter and effective configuration only; no database or service changes)");return 0;}
     }else throw new InvalidOperationException("Use --handler-check, --db-check or --private/--private-check with the assigned private IP.");
     if(new[]{9959,9960,5816}.Any(Port))throw new InvalidOperationException("A target port is already occupied. Existing services untouched.");
     Console.WriteLine("REVIEW_ONLY: runtime authorization and containment not established."); return 1;
   }catch(Exception e){Console.WriteLine("PREFLIGHT_FAIL "+e.Message);return 1;}
   // No reachable runtime startup entry point in this review version.
 }
 static bool Run(string verifiedRoot=null){Console.Title="Albetros - Start Login and Game";try{
 if(new[]{9959,9960,5816}.Any(Port))throw new Exception("A target port is already occupied. Existing services untouched.");
 VerifyEffectiveConfig("Game");VerifyEffectiveConfig("Login");
 Console.WriteLine("Local Albetros startup. Existing database and probe account remain unchanged.");
 var password=ValidateRecoveryDatabase(verifiedRoot,true);
 if(password==null)return false;
 Log("RUNTIME_DATABASE_PASS");var game=Launch("Game",password);Thread.Sleep(2500);var login=Launch("Login",password);Thread.Sleep(2500);
 Log("Game alive="+!game.HasExited+" port5816="+Port(5816));Log("Login alive="+!login.HasExited+" port9959="+Port(9959)+" port9960="+Port(9960));
 if(game.HasExited||login.HasExited||!BoundPort(5816)||!BoundPort(9959)||!BoundPort(9960))throw new InvalidOperationException("Runtime startup did not reach all required endpoints"); Log("Startup attempt complete. Ports alone are not gameplay acceptance.");Console.WriteLine("Press Enter to stop only these launched processes.");Console.ReadLine();return true;
 }catch(Exception e){Log("STARTUP_FAIL "+e.GetType().Name);Console.WriteLine("Startup stopped. Press Enter.");Console.ReadLine();return false;}
 finally{foreach(var child in Children){try{if(!child.HasExited){child.Kill();child.WaitForExit(5000);}}catch{}}Log("Launcher finished; database preserved.");}}
}
