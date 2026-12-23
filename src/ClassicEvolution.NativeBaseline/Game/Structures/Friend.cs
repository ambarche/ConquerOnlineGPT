using Albetros.Core.Database;
using Albetros.Core.Database.Domain;

namespace Albetros.Game
{
    public partial class Structures
    {
        public class Friend : IFriendData
        {
            private readonly DbFriend _data;

            public Friend(DbFriend data)
            {
                if (data == null) return;

                _data = data;
            }

            public uint Id { get { return _data.Id; } }

            public uint UserId { get { return _data.UserId; } }

            public uint FriendId { get { return _data.FriendId; } }

            public string FriendName { get { return _data.FriendName; } internal set { _data.FriendName = value; } }

            public void Delete()
            {
                ServerDatabase.Context.Friends.Remove(_data);
            }
        }
    }
}
