// Test-only credential boundary. The live Albetros account format is unchanged.
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using MySql.Data.MySqlClient;

internal static class Cp03LocalGameCredential
{
    internal const string Schema="ce_cp03_native5987_test", DbUser="ce_cp03_local", Account="cp03test";
    // Deliberately not an ASCII password: v3 native and legacy ASCII auth reject it.
    internal const string Marker="\u00e9CP03LOCAL";
    internal const string MarkerSql="CONVERT(0xE9435030334C4F43414C USING latin1)";
    internal const string FileName="cp03-test-account.dpapi";
    internal static bool Valid(string value)
    {
        return value!=null && Regex.IsMatch(value,@"\A[A-Za-z0-9]{12,16}\z");
    }
    internal static bool IsMarker(string value) { return String.Equals(value,Marker,StringComparison.Ordinal); }
    internal static bool IsTestAccount(string name) { return String.Equals(name,Account,StringComparison.OrdinalIgnoreCase); }
    internal static bool ScopeMatches(string conn)
    {
        try {
            if(String.IsNullOrEmpty(conn))return false;
            var c=new MySqlConnectionStringBuilder(conn);
            return c.Server=="127.0.0.1" && c.Port==3306 && c.Database==Schema && c.UserID==DbUser && !String.IsNullOrEmpty(c.Password) && c.SslMode==MySqlSslMode.Required;
        } catch { return false; }
    }
    internal static bool ScopeFileMatches(string directory)
    {
        try {
            var lines=File.ReadAllLines(Path.Combine(directory,"cp03-db-scope.cfg"));
            if(lines.Length!=3 || lines[0]!="schema="+Schema || lines[1]!="user="+DbUser || !lines[2].StartsWith("deny=",StringComparison.Ordinal))return false;
            var deny=lines[2].Substring(5).Split(',');
            return Array.IndexOf(deny,"5310")>=0 && Array.IndexOf(deny,"albetros_recovery_task02_20261129")>=0 && Array.IndexOf(deny,Schema)<0;
        }catch{return false;}
    }
    static byte[] Entropy(uint uid)
    {
        return Encoding.ASCII.GetBytes("ClassicEvolution|CP03|"+Schema+"|"+Account+"|"+uid.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
    internal static void WriteNew(string path,uint uid,string password)
    {
        if(uid==0 || !Valid(password))throw new InvalidOperationException("LOCAL_GAME_CREDENTIAL_INVALID");
        byte[] clear=Encoding.ASCII.GetBytes(password), wrapped=null;
        try {
            wrapped=ProtectedData.Protect(clear,Entropy(uid),DataProtectionScope.CurrentUser);
            using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            { f.Write(wrapped,0,wrapped.Length);f.Flush(true); }
        }finally{Array.Clear(clear,0,clear.Length);if(wrapped!=null)Array.Clear(wrapped,0,wrapped.Length);}
    }
    internal static string Read(string path,uint uid)
    {
        byte[] wrapped=null,clear=null;
        try{
            if(uid==0)return null;
            var f=new FileInfo(path);
            if(!f.Exists || f.Length<1 || f.Length>4096 || (f.Attributes&FileAttributes.ReparsePoint)!=0)return null;
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(stream.Length<1||stream.Length>4096)return null;
                wrapped=new byte[(int)stream.Length];int offset=0,n;
                while(offset<wrapped.Length && (n=stream.Read(wrapped,offset,wrapped.Length-offset))>0)offset+=n;
                if(offset!=wrapped.Length)return null;
            }
            clear=ProtectedData.Unprotect(wrapped,Entropy(uid),DataProtectionScope.CurrentUser);
            string result=Encoding.ASCII.GetString(clear);
            return Valid(result)?result:null;
        }catch{return null;}
        finally{if(clear!=null)Array.Clear(clear,0,clear.Length);if(wrapped!=null)Array.Clear(wrapped,0,wrapped.Length);}
    }
    // Called by the isolated v4 Login only, before and after native SRP6 proof.
    // No alternate proof path; missing local credential rejects the account.
    internal static string ResolveNative(string name,string dbPassword,uint uid,uint permission,string directory,string connection)
    {
        if(!IsTestAccount(name))return IsMarker(dbPassword)?null:dbPassword;
        if(name!=Account || permission!=1 || !IsMarker(dbPassword) || !ScopeMatches(connection) || !ScopeFileMatches(directory))return null;
        return Read(Path.Combine(directory,FileName),uid);
    }
}
