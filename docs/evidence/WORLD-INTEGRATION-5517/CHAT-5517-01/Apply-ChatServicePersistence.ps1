$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$stage=Join-Path $b 'ChatCompleteServer'
$utf8=[Text.UTF8Encoding]::new($false)
function Edit($p,$old,$new){
$t=[IO.File]::ReadAllText($p).Replace("`r`n","`n")
if(([regex]::Matches($t,[regex]::Escape($old))).Count -ne 1){throw "Anchor mismatch $p"}
[IO.File]::WriteAllText($p,$t.Replace($old,$new),$utf8)
}
$p=Join-Path $stage 'LegacyClanChat.cs'
Edit $p '        internal static uint[] Lookup(string connectionString, uint sender)' @'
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
'@
$p=Join-Path $stage 'PacketHandler.cs'
Edit $p '            ReplyLegacyChat(delivered == 0 ? "No GM is online." : "Your message was sent to an online GM.");' @'
            bool saved = LegacyClanChat.StoreService(MySqlHandler.Connections.ConnectionString, user.Name, message.Words);
            ReplyLegacyChat(delivered > 0 ? "Your message was sent to an online GM." :
                saved ? "No GM is online. Your service message has been recorded." :
                "No GM is online. Your service message could not be recorded.");
            Console.WriteLine("CCE_SERVICE audit={0}", saved ? "saved" : "failed");
'@
'CHAT_SERVICE_PERSISTENCE_APPLIED'
