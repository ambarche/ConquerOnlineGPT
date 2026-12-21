using System;
using Albetros.Core.Enum;

namespace Albetros.Game
{
    public partial class Structures
    {
        public delegate void StatusTickDelegate(IStatus sender);
        public delegate void StatusExpiredDelegate(IStatus sender);

        public interface IStatus : IDisposable
        {
            StatusType Id { get; }
            bool IsValid { get; }
            int Power { get; }
            bool GetInfo(out StatusInfo info);
            void ProcessTimer(object state);
            bool ChangeData(int power, int secs, int times = 0);
            bool IncTime(int millis, int limit);
            bool ToFlash();
        }
    }
}
