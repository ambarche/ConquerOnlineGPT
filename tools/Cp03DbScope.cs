using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// The isolated launcher pins this file's configuration before starting either child.
namespace MySqlHandler
{
    internal static class Cp03DbScope
    {
        private static bool Is(string a,string b) { return String.Equals(a,b,StringComparison.Ordinal); }
        internal static void Require(MySqlArgument a)
        {
            if(!Is(a.Host,"127.0.0.1")) throw new InvalidOperationException("DB_SCOPE_HOST_REJECTED");
            if(String.IsNullOrEmpty(a.User)||String.Equals(a.User,"root",StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("DB_SCOPE_USER_REJECTED");
            if(String.IsNullOrEmpty(a.Password)) throw new InvalidOperationException("DB_SCOPE_SECRET_MISSING");
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"cp03-db-scope.cfg");
            if(!File.Exists(path)) throw new InvalidOperationException("DB_SCOPE_CONFIG_MISSING");
            var settings=new Dictionary<string,string>(StringComparer.Ordinal);
            try {
                foreach(string line in File.ReadAllLines(path)) {
                    int split=line.IndexOf('=');
                    if(split<=0 || split==line.Length-1) throw new InvalidOperationException();
                    settings.Add(line.Substring(0,split),line.Substring(split+1));
                }
                if(settings.Count!=3 || !settings.ContainsKey("schema") || !settings.ContainsKey("user") || !settings.ContainsKey("deny"))
                    throw new InvalidOperationException();
            } catch(Exception) { throw new InvalidOperationException("DB_SCOPE_CONFIG_INVALID"); }
            string schema=settings["schema"], user=settings["user"];
            // A dedicated namespace is an independent restriction, not just config equality.
            if(!Regex.IsMatch(schema,@"\Ace_cp03_[a-z0-9_]+_test\z") ||
               !Regex.IsMatch(user,@"\Ace_cp03_[a-z0-9_]+\z"))
                throw new InvalidOperationException("DB_SCOPE_NAMESPACE_REJECTED");
            var denied=new HashSet<string>(settings["deny"].Split(','),StringComparer.OrdinalIgnoreCase);
            if(!denied.Contains("5310") || !denied.Contains("albetros_recovery_task02_20261129"))
                throw new InvalidOperationException("DB_SCOPE_CONFIG_INVALID");
            if(denied.Contains(schema)||denied.Contains(a.Database))
                throw new InvalidOperationException("DB_SCOPE_SCHEMA_DENIED");
            if(!Is(a.Database,schema)) throw new InvalidOperationException("DB_SCOPE_SCHEMA_MISMATCH");
            if(!Is(a.User,user)) throw new InvalidOperationException("DB_SCOPE_USER_MISMATCH");
        }
    }
}
