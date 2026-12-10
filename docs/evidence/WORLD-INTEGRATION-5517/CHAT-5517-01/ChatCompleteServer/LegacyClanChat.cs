using System;
using System.Collections.Generic;

using System.Threading;
using MySql.Data.MySqlClient;

namespace Albetros.Game
{
    // The existing 5517 Family mapping stores the character identity in
    // cq_family_attr.id, never a client-supplied clan ID. Albetros uses characters.UID.
    internal static class LegacyClanChat
    {
        private static readonly SemaphoreSlim slots = new SemaphoreSlim(4, 4);
        private const int MaxRecipients = 256; // Technical bound, not a clan size rule.
        internal const string MembershipSql =
            "SELECT t.id FROM cq_family_attr AS s " +
            "JOIN cq_family AS f ON f.id=s.family_id AND f.del_flag=0 " +
            "JOIN cq_family_attr AS t ON t.family_id=f.id " +
            "JOIN characters AS c ON c.UID=t.id " +
            "WHERE s.id=@uid AND s.family_id<>0 AND s.`rank` IN (10,11,100) " +
            "AND t.`rank` IN (10,11,100) ORDER BY t.id LIMIT 257";

        // Use the existing ChatLogging table for Service support requests. A failed
        // write is not reported as saved. No chat text is written to diagnostic logs.
        private static readonly SemaphoreSlim auditSlots = new SemaphoreSlim(4, 4);
        internal static bool StoreService(string connectionString, string sender, string words)
        {
            if (String.IsNullOrEmpty(sender) || sender.Length > 15 ||
                String.IsNullOrWhiteSpace(words) || words.Length > 180 || !auditSlots.Wait(0)) return false;
            try
            {
                var cs = new MySqlConnectionStringBuilder(connectionString) { ConnectionTimeout = 3 };
                using (var connection = new MySqlConnection(cs.ConnectionString))
                {
                    connection.Open();
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.CommandTimeout = 3;
                        cmd.CommandText = "INSERT INTO chatlogging (Sender,Receiver,Msg,ChatType,Time) VALUES (@sender,@receiver,@message,@type,@time)";
                        cmd.Parameters.AddWithValue("@sender", sender);
                        cmd.Parameters.AddWithValue("@receiver", "SERVICE");
                        cmd.Parameters.AddWithValue("@message", words);
                        cmd.Parameters.AddWithValue("@type", 2014);
                        cmd.Parameters.AddWithValue("@time", DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
                        return cmd.ExecuteNonQuery() == 1;
                    }
                }
            }
            catch (MySqlException) { return false; }
            finally { auditSlots.Release(); }
        }

        internal static uint[] Lookup(string connectionString, uint sender)
        {
            if (sender == 0) return new uint[0];
            if (!slots.Wait(0)) return null;
            try
            {
                var cs = new MySqlConnectionStringBuilder(connectionString) { ConnectionTimeout = 3 };
                using (var connection = new MySqlConnection(cs.ConnectionString))
                {
                    connection.Open();
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.CommandTimeout = 3;
                        cmd.CommandText = MembershipSql;
                        cmd.Parameters.AddWithValue("@uid", sender);
                        var members = new List<uint>();
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                if (members.Count >= MaxRecipients) return null;
                                members.Add(Convert.ToUInt32(reader.GetValue(0)));
                            }
                        }
                        if (!members.Contains(sender)) return new uint[0];
                        return members.ToArray();
                    }
                }
            }
            catch (MySqlException) { return null; }
            finally { slots.Release(); }
        }
    }
}
