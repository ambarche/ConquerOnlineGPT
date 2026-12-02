using System;
namespace Albetros.Core.Database.Repositories
{
    internal static class RecoveryDbScope
    {
        internal const string Host = "127.0.0.1";
        internal const string Schema = "albetros_recovery_task02_20261129";
        internal const string User = "albetros_recovery_local";
        internal const uint Port = 3306;
        internal static void Require(string host, string schema, string user, uint port,
            bool tlsRequired, string suppliedSecret, string handlerSecret)
        {
            if (!String.Equals(host, Host, StringComparison.Ordinal) ||
                !String.Equals(schema, Schema, StringComparison.Ordinal) ||
                !String.Equals(user, User, StringComparison.Ordinal) ||
                port != Port || !tlsRequired ||
                String.IsNullOrEmpty(handlerSecret) ||
                !String.Equals(suppliedSecret, handlerSecret, StringComparison.Ordinal))
                throw new InvalidOperationException("Unqualified recovery ORM database scope.");
        }
    }
}