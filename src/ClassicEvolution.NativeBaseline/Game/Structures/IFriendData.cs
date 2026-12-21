namespace Albetros.Game
{
    public partial class Structures
    {
        public interface IFriendData
        {
            uint Id { get; }
            uint UserId { get; }
            uint FriendId { get; }
            string FriendName { get; }

            void Delete();
        }
    }
}
