using System;
using System.Threading;
using Albetros.Core.Database.Domain;
using Albetros.Core.Database.Repositories;
using Albetros.Core.Enum;
using MySql.Data.MySqlClient;

internal static class TransactionalHandoffRegression
{
    const string Schema="ce_handoff_regression_20261209";
    const string User="ce_handoff_regression";
    static int passed;
    static void Check(bool ok,string label) {
        if(!ok) throw new InvalidOperationException(label);
        Console.WriteLine("PASS "+label); passed++;
    }
    static object Scalar(MySqlConnection c,string sql) {
        using(var q=new MySqlCommand(sql,c)){q.CommandTimeout=10;return q.ExecuteScalar();}
    }
    static string Secret(){
        var b=new System.Text.StringBuilder();
        while(true){var k=Console.ReadKey(true);if(k.Key==ConsoleKey.Enter){Console.WriteLine();return b.ToString();}
            if(k.Key==ConsoleKey.Backspace){if(b.Length>0)b.Length--;}else if(!Char.IsControl(k.KeyChar))b.Append(k.KeyChar);}
    }
    static int Main(){
        string username="r"+Guid.NewGuid().ToString("N").Substring(0,15);
        string password=Guid.NewGuid().ToString("N").Substring(0,16);
        uint uid=0; bool workersCompleted=true;
        try{
            Console.Write("Dedicated test DB password: ");
            var cs=new MySqlConnectionStringBuilder{Server="127.0.0.1",Port=3306,Database=Schema,
                UserID=User,Password=Secret(),SslMode=MySqlSslMode.Required,Pooling=false,
                ConnectionTimeout=5,DefaultCommandTimeout=10}.ConnectionString;
            using(var c=new MySqlConnection(cs)){
                c.Open();
                Check(Convert.ToString(Scalar(c,"SELECT DATABASE()"))==Schema &&
                    Convert.ToString(Scalar(c,"SELECT CURRENT_USER()"))==User+"@127.0.0.1" &&
                    Convert.ToString(Scalar(c,"SELECT CURRENT_ROLE()"))=="NONE","isolated database identity");
                using(var q=new MySqlCommand("SHOW SESSION STATUS LIKE 'Ssl_cipher'",c))
                using(var rd=q.ExecuteReader()){Check(rd.Read()&&!String.IsNullOrEmpty(rd.GetString(1)),"TLS");}
                Check(Convert.ToInt32(Scalar(c,"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE()"))==1 &&
                    Convert.ToInt32(Scalar(c,"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=DATABASE() AND table_name='accounts' AND engine='InnoDB'"))==1,"isolated InnoDB table");
                Check(Convert.ToInt32(Scalar(c,"SELECT COUNT(*) FROM accounts"))==0,"empty test database");
                Environment.SetEnvironmentVariable("ALBETROS_LOCAL_DB_CONNECTION",cs);
                try{
                    Check(NHibernateHelper.BuildSessionFactory(),"repository session factory");
                    using(var q=new MySqlCommand("INSERT INTO accounts (username,password,Permission,Hash,Timestamp) VALUES (@u,@p,@perm,0,0)",c)){
                        q.Parameters.AddWithValue("@u",username);q.Parameters.AddWithValue("@p",password);
                        q.Parameters.AddWithValue("@perm",(int)PlayerPermission.Player);
                        if(q.ExecuteNonQuery()!=1)throw new InvalidOperationException("seed insert");
                        uid=checked((uint)q.LastInsertedId);
                    }
                    var repo=new AccountRepository();
                    var account=repo.GetByName(username);
                    Check(account!=null&&account.UID==uid,"repository reads synthetic account");
                    uint token; Check(repo.TryIssueHandoff(account,out token)&&token!=0,"issue committed token");
                    var issued=repo.GetByName(username);
                    Check(issued.Hash==token&&issued.Timestamp!=0,"stored issue");
                    var wins=new bool[2];var errors=new Exception[2];var permissions=new PlayerPermission[2];
                    using(var gate=new ManualResetEvent(false)){
                        var threads=new Thread[2];
                        for(int i=0;i<2;i++){int slot=i;threads[i]=new Thread(()=>{
                            try{gate.WaitOne();wins[slot]=new AccountRepository().TryConsumeHandoff(uid,token,out permissions[slot]);}
                            catch(Exception ex){errors[slot]=ex;}
                        });threads[i].IsBackground=true;threads[i].Start();}
                        workersCompleted=false; gate.Set();
                        foreach(var t in threads)if(!t.Join(15000))throw new TimeoutException("consumer did not complete; synthetic row retained"); workersCompleted=true;
                    }
                    Check(errors[0]==null&&errors[1]==null&&wins[0]!=wins[1],"exactly one concurrent consumer");
                    Check(permissions[wins[0]?0:1]==PlayerPermission.Player&&permissions[wins[0]?1:0]==PlayerPermission.Error,"consumer permissions");
                    var consumed=repo.GetByName(username);
                    Check(consumed.Hash==0&&consumed.Timestamp==0,"committed token cleared");
                    PlayerPermission permission;
                    Check(!repo.TryConsumeHandoff(uid,token,out permission)&&permission==PlayerPermission.Error,"replay denied");
                    uint next; Check(repo.TryIssueHandoff(consumed,out next)&&next!=0,"fresh issue");
                    // Token generator does not promise uniqueness across consumed tokens.
                    // A collision must be reported rather than silently accepted as a test pass.
                    Check(next!=token,"fresh token differs in this run");
                    Check(!repo.TryConsumeHandoff(uid,token,out permission),"old token denied after fresh issue");
                    Check(repo.TryConsumeHandoff(uid,next,out permission)&&permission==PlayerPermission.Player,"fresh token consumed");
                    var final=repo.GetByName(username);
                    Check(final.Hash==0&&final.Timestamp==0,"final persisted state");
                    var wrong=repo.GetByName(username);wrong.Password="not-the-password";
                    uint rejected;Check(!repo.TryIssueHandoff(wrong,out rejected)&&rejected==0,"credential mismatch rollback");
                    final=repo.GetByName(username);
                    Check(final.Hash==0&&final.Timestamp==0,"rejected issue left state unchanged");
                }finally{
                    if(uid!=0 && workersCompleted){
                        using(var q=new MySqlCommand("DELETE FROM accounts WHERE UID=@id AND username=@u",c)){
                            q.Parameters.AddWithValue("@id",uid);q.Parameters.AddWithValue("@u",username);
                            if(q.ExecuteNonQuery()!=1)throw new InvalidOperationException("synthetic row cleanup failed");
                        }
                    }
                    if(!workersCompleted)Console.Error.WriteLine("Synthetic row retained because worker completion is unconfirmed."); Environment.SetEnvironmentVariable("ALBETROS_LOCAL_DB_CONNECTION",null);
                }
                Check(Convert.ToInt32(Scalar(c,"SELECT COUNT(*) FROM accounts"))==0,"synthetic row removed");
            }
            Console.WriteLine("TRANSACTIONAL_HANDOFF_PASS "+passed);return 0;
        }catch(Exception ex){Console.Error.WriteLine("TRANSACTIONAL_HANDOFF_FAIL "+ex.GetType().Name);return 1;}
    }
}