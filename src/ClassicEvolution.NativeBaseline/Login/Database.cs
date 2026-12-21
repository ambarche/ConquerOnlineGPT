using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MySqlHandler;
namespace Albetros.Login
{
    public class Database
    {       
        public static void PullPlayerLogin(Player user)
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("Accounts").Where("Username", user.Username);
            MySqlReader reader = new MySqlReader(command);
            while (reader.Read())
            {
                user.Password = reader.ReadString("Password");
                user.Permission = reader.ReadByte("Permission");
                user.UID = reader.ReadUInt32("UID");
            }
        }
        public static void AllowLogin(Player user)
        {

            MySqlCommand command = new MySqlCommand(MySqlCommandType.UPDATE);
            command.Update("Accounts").Set("Hash", user.Hash).Set("Timestamp", Core.Common.UnixTimestamp).Where("UID", user.UID).Execute();
            // devnull: might i suggest you use a unix timestamp for the timestamp here
        }
    }
}
