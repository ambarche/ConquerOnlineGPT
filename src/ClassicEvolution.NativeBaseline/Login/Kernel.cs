using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Albetros.Core.Database;
using MySqlHandler;
using Albetros.Core;

namespace Albetros.Login
{
    public unsafe static class Kernel
    {
        public const string ProgramTitle = "[Albetros] LoginServer:";
        public static Configuration Config;
        static void Main(string[] args)
        {
            Console.Title = ProgramTitle;
            LoadConfig();
            ServerDatabase.ConnectToSql(); // creates the ConquerDataContext
            var sqlSystem = new MySqlArgument
                                {
                                    Host = Config["Database.Host"],
                                    User = Config["Database.User"],
                                    Password = Environment.GetEnvironmentVariable("ALBETROS_LOCAL_DB_PASSWORD"),
                                    Database = Config["Database.Name"]
                                };
            MySqlHandler.Connections.Open(sqlSystem);
            MySqlHandler.MySqlCommandHandler.TurnOn();
            Console.WriteLine(ProgramTitle + " Started accepting connections.");
            Console.WriteLine(ProgramTitle + " Forwarding to Game IP on " + Config["Game.IP"]);

           // var daq = new GenericActionList<ActionQueueType>();
           // Console.WriteLine("delayed 0ms!");
           // daq.AddAction(ActionQueueType.None, () => Console.WriteLine("delayed 1000ms!"), 1000, 1000);

            LoginServer loginListener1 = new LoginServer(9959);
            loginListener1.Start();
            LoginServer loginListener2 = new LoginServer(9960);
            loginListener2.Start();
            LoginServer.StartPasswordChanges();
            // The original client knows only the login address in its Server.dat. The launcher
            // passes that address when it is set up on this PC, so no redirection is needed.
            var clientAddress = Environment.GetEnvironmentVariable("ALBETROS_CLIENT_LOGIN_IP");
            if (!String.IsNullOrEmpty(clientAddress))
            {
                new LoginServer(9959, clientAddress).Start();
                new LoginServer(9960, clientAddress).Start();
                Console.WriteLine(ProgramTitle + " Client login address " + clientAddress);
            }
            while (true)
                Console.ReadLine();
        }

        static void LoadConfig()
        {
            var configFile = "config_" + Environment.MachineName + ".cfg";
            if (!File.Exists(configFile))
            {
                // load default config now
                configFile = Common.DEFAULT_CONFIG;

            }
            Config = Configuration.Load(configFile);
            Console.WriteLine(ProgramTitle + " Loaded config: {0}", configFile);
        }

        public static byte[] ReadByteArray(byte[] source, int start, int count)
        {
            byte[] array = new byte[count];
            Buffer.BlockCopy(source, start, array, 0, count);
            return array;
        }
    }
}
