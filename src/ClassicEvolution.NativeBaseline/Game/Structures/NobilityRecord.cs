using Albetros.Core.Database;
using Albetros.Core.Database.Domain;

namespace Albetros.Game
{
    public partial class Structures
    {
        public class NobilityRecord
        {
            private DbNobilityRecord _data;

            public uint Id { get { return _data.Id; } set { _data.Id = value; } }
            public uint RankType { get { return _data.RankType; } set { _data.RankType = value; } }
            public long Value { get { return _data.Value; } set { _data.Value = value; } }
            public uint ObjectId { get { return _data.ObjectId; } set { _data.ObjectId = value; } }
            public string ObjectName { get { return _data.ObjectName; } set { _data.ObjectName = value; } }
            public uint UserId { get { return _data.UserId; } set { _data.UserId = value; } }
            public string UserName { get { return _data.UserName; } set { _data.UserName = value; } }

            public static bool Create(DbNobilityRecord data, out NobilityRecord record)
            {
                record = new NobilityRecord();
                if (data == null) return false;

                record._data = data;
                return true;
            }

            public static bool CreateNew(Player user, out NobilityRecord record)
            {
                record = new NobilityRecord();
                if (user.NobilityDonation == 0) return false;

                var data = new DbNobilityRecord();
                data.Id = 0;
                data.RankType = 0;
                data.Value = user.NobilityDonation;
                data.ObjectId = 0;
                data.ObjectName = string.Empty;
                data.UserId = user.UID;
                data.UserName = user.Name;

                record._data = data;
                record.Save();

                return true;
            }

            public bool Save()
            {
                if (_data == null) return false;

                ServerDatabase.Context.NobilityRecords.AddOrUpdate(_data);
                return true;
            }
        }
    }
}
