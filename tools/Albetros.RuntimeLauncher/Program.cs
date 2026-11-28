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

class Program {
 const string Db="albetros_validation_20261127", User="albetros_runtime_local";
 const string Runtime=@"D:\CQ GPT\Albetros-Validation\Runtime-Local";
 const string Stage=@"D:\CQ GPT\Albetros-Validation\PrivateEndpoint-Stage";
 static string BindAddress="127.0.0.1";
 static bool PrivateMode;
 static readonly string BaseDir=AppDomain.CurrentDomain.BaseDirectory;
 static readonly object Gate=new object();
 static readonly List<Process> Children=new List<Process>();
 static string ReadSecret(){var b=new StringBuilder();while(true){var k=Console.ReadKey(true);if(k.Key==ConsoleKey.Enter){Console.WriteLine();return b.ToString();}if(k.Key==ConsoleKey.Backspace){if(b.Length>0)b.Length--;continue;}if(!char.IsControl(k.KeyChar))b.Append(k.KeyChar);}}
 static string RandomHex(){var b=new byte[24];using(var r=RandomNumberGenerator.Create())r.GetBytes(b);return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
 static string Conn(string user,string password){return new MySqlConnectionStringBuilder{Server="127.0.0.1",Port=3306,UserID=user,Password=password,Database=Db,SslMode=MySqlSslMode.Required,Pooling=false,ConnectionTimeout=5}.ConnectionString;}
 static object Query(MySqlConnection c,string sql){using(var q=new MySqlCommand(sql,c))return q.ExecuteScalar();}
 static void Exec(MySqlConnection c,string sql){using(var q=new MySqlCommand(sql,c))q.ExecuteNonQuery();}
 static void Log(string line){lock(Gate){Console.WriteLine(line);File.AppendAllText(Path.Combine(BaseDir,"launch-status.log"),DateTime.UtcNow.ToString("o")+" "+line+Environment.NewLine);}}
 static bool Port(int port){return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==port);}
 static string FileHash(string path){using(var sha=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
 static string RuntimeDir(string role){return Path.Combine(Runtime,"Albetros."+role,@"bin\Debug");}
 static string PrivateExe(string role){return Path.Combine(RuntimeDir(role),"Albetros."+role+".Private.exe");}
 static void VerifyPrivateFiles(){
   foreach(string role in new[]{"Game","Login"}){
     var original=Path.Combine(RuntimeDir(role),"Albetros."+role+".exe");
     var staged=Path.Combine(Stage,"Albetros."+role+".exe");
     var pinned=role=="Game"?"9DE9620C287E0C2743482932C9CB7E5B2D03AA33F0132D57E4224E28DE9A7936":"9E604011523D1F3C9A6BAFF6FBBCB2A3EE0EF4BFB09179BCB0FA6995F6DACC35";
     if(!File.Exists(original)||!File.Exists(original+".config")||!File.Exists(Path.Combine(RuntimeDir(role),Environment.MachineName+".cfg.xml"))||!File.Exists(staged)||FileHash(staged)!=pinned)
       throw new InvalidOperationException("Private runtime prerequisites failed: "+role);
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
 static Process Launch(string role,string password){var dir=Path.Combine(Runtime,"Albetros."+role,@"bin\Debug");var exe=PrivateMode?PrivateExe(role):Path.Combine(dir,"Albetros."+role+".exe");if(!File.Exists(exe)||!File.Exists(Path.Combine(dir,Environment.MachineName+".cfg.xml"))||!File.Exists(exe+".config"))throw new Exception("Missing runtime configuration: "+role);
 var cfg=Path.Combine(dir,"config_default.cfg");File.WriteAllLines(cfg,new[]{"String:Database.Host = 127.0.0.1","String:Database.User = "+User,"String:Database.Pass = local-environment","String:Database.Name = "+Db,"String:Game.IP = "+BindAddress},new UTF8Encoding(false));
 var info=new ProcessStartInfo(exe){WorkingDirectory=dir,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};
 if(PrivateMode)info.EnvironmentVariables["ALBETROS_PRIVATE_BIND_IP"]=BindAddress;else info.EnvironmentVariables.Remove("ALBETROS_PRIVATE_BIND_IP");
 info.EnvironmentVariables["ALBETROS_LOCAL_DB_PASSWORD"]=password;info.EnvironmentVariables["ALBETROS_LOCAL_DB_CONNECTION"]=Conn(User,password);
 var proc=new Process{StartInfo=info};DataReceivedEventHandler handler=(sender,e)=>{if(e.Data!=null)Log(role+": "+e.Data.Replace(password,"[redacted]"));};proc.OutputDataReceived+=handler;proc.ErrorDataReceived+=handler;
 if(!proc.Start())throw new Exception(role+" could not start");Children.Add(proc);proc.BeginOutputReadLine();proc.BeginErrorReadLine();Log(role+" PID "+proc.Id);return proc;}
 static int Main(string[] args){
   try{
     if(args.Length==2&&(args[0]=="--private-check"||args[0]=="--private")){
       PrivateMode=true;BindAddress=PrivateEndpoint.Resolve(args[1]);
       if(BindAddress=="127.0.0.1")throw new InvalidOperationException("Private mode requires an assigned isolated endpoint.");
       VerifyPrivateFiles();
       if(args[0]=="--private-check"){Console.WriteLine("PRIVATE_CHECK PASS "+BindAddress+" (files and adapter only; no service changes)");return 0;}
     }else if(args.Length!=0)throw new InvalidOperationException("Unsupported arguments.");
     if(new[]{9959,9960,5816}.Any(Port))throw new InvalidOperationException("A target port is already occupied. Existing services untouched.");
     if(PrivateMode)PreparePrivateFiles();
   }catch(Exception e){Console.WriteLine("PREFLIGHT_FAIL "+e.Message);return 1;}
   Run();
   return 0;
 }
 static void Run(){Console.Title="Albetros - Start Login and Game";try{
 if(new[]{9959,9960,5816}.Any(Port))throw new Exception("A target port is already occupied. Existing services untouched.");
 Console.WriteLine("Local Albetros startup. Existing database and probe account remain unchanged.");
 Console.Write("Enter MySQL root password locally: ");var root=ReadSecret();var password=RandomHex();
 using(var c=new MySqlConnection(Conn("root",root))){c.Open();
 if(Convert.ToInt32(Query(c,"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE()"))!=42||Convert.ToInt32(Query(c,"SELECT COUNT(*) FROM information_schema.routines WHERE routine_schema=DATABASE()"))!=19)throw new Exception("Database validation mismatch");
 var exists=Convert.ToInt32(Query(c,"SELECT COUNT(*) FROM mysql.user WHERE User='albetros_runtime_local' AND Host='127.0.0.1'"));
 if(exists!=0){Console.Write("Existing dedicated runtime account found. Rotate ONLY its password for this launch? Type YES: ");if(Console.ReadLine()!="YES")return;
 Exec(c,"ALTER USER 'albetros_runtime_local'@'127.0.0.1' IDENTIFIED WITH caching_sha2_password BY '"+password+"' REQUIRE SSL");
 }else{Exec(c,"CREATE USER 'albetros_runtime_local'@'127.0.0.1' IDENTIFIED WITH caching_sha2_password BY '"+password+"' REQUIRE SSL");
 Exec(c,"GRANT SELECT, INSERT, UPDATE, DELETE, EXECUTE ON "+Db+".* TO 'albetros_runtime_local'@'127.0.0.1'");}
 }root=null;
 using(var c=new MySqlConnection(Conn(User,password))){c.Open();Query(c,"SELECT COUNT(*) FROM accounts");Query(c,"CALL GetNobilityPageMax()");using(var q=new MySqlCommand("SHOW SESSION STATUS LIKE 'Ssl_cipher'",c))using(var r=q.ExecuteReader()){if(!r.Read()||String.IsNullOrEmpty(r.GetString(1)))throw new Exception("TLS not negotiated");}}
 Log("RUNTIME_DATABASE_PASS");var game=Launch("Game",password);Thread.Sleep(2500);var login=Launch("Login",password);Thread.Sleep(2500);
 Log("Game alive="+!game.HasExited+" port5816="+Port(5816));Log("Login alive="+!login.HasExited+" port9959="+Port(9959)+" port9960="+Port(9960));
 Log("Startup attempt complete. Ports alone are not gameplay acceptance.");Console.WriteLine("Press Enter to stop only these launched processes.");Console.ReadLine();
 }catch(Exception e){Log("STARTUP_FAIL "+e.GetType().Name);Console.WriteLine("Startup stopped. Press Enter.");Console.ReadLine();}
 finally{foreach(var child in Children){try{if(!child.HasExited){child.Kill();child.WaitForExit(5000);}}catch{}}Log("Launcher finished; database preserved.");}}
}
