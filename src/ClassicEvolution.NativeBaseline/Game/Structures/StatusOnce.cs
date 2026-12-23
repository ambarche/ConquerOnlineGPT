using System;
using System.Threading;
using Albetros.Core.Enum;

namespace Albetros.Game
{
    public partial class Structures
    {
        public class StatusOnce : IStatus
        {
            private Entity _owner;
            private StatusType _status;
            private int _data;
            private int _secs;
            private int _until; // tick at which it ends
            internal int SecondsLeft { get { return IsValid ? Math.Max(0, (unchecked(_until - Environment.TickCount) + 999) / 1000) : 0; } }
            private Timer _timer;

            //private StatusTickDelegate _tickDelegate;
            private readonly StatusExpiredDelegate _expiredDelegate;

            public StatusOnce(Entity entity, StatusType status, int power, int secs)
                : this(entity, status, power, secs, null)
            {
            }

            public StatusOnce(Entity entity, StatusType status, int power, int secs, StatusExpiredDelegate onExpired)
            {
                _owner = entity;
                _status = status;
                _data = power;
                _secs = secs * 1000;
                _expiredDelegate = onExpired;

                _until = unchecked(Environment.TickCount + _secs);
                _timer = new Timer(ProcessTimer, null, _secs, Timeout.Infinite);
            }

            public void Dispose()
            {
                if (_owner != null) _owner.RemoveStatus(_status);

                if (_timer != null)
                {
                    _timer.Change(Timeout.Infinite, Timeout.Infinite);
                    _timer.Dispose();
                    _timer = null;
                }

                if (_expiredDelegate != null)
                {
                    _expiredDelegate(this);
                }

                if (_owner != null)
                {
                    Kernel.WriteLine("{0} disposed status {1}", _owner.UID, _status);
                }
            }

            public StatusType Id { get { return _status; } }

            public bool IsValid { get { return _timer != null; } }

            public int Power
            {
                get
                {
                    // TODO: team stuff
                    return _data;
                }
            }

            public bool GetInfo(out StatusInfo info)
            {
                info = new StatusInfo();
                info.Status = _status;
                info.Power = _data;
                info.Secs = _secs;
                info.Times = 0;
                return IsValid;
            }

            public void ProcessTimer(object state)
            {
                if (!IsValid) return;

                Entity.DetachStatus(_owner, _status);
            }

            public bool ChangeData(int power, int secs, int times)
            {
                if (!(secs > 0 && times == 0 && _timer != null))
                    return false;

                _data = power;
                _secs = secs * 1000;
                _until = unchecked(Environment.TickCount + _secs);
                _timer.Change(_secs, Timeout.Infinite);
                Kernel.WriteLine("{0} changed status {1}", _owner.UID, _status);

                return true;
            }

            public bool IncTime(int millis, int limit)
            {
                var interval = Math.Min(millis + _secs, limit);
                _secs = interval;
                _timer.Change(Timeout.Infinite, _secs);
                return true;
            }

            public bool ToFlash()
            {
                throw new NotImplementedException();
            }
        }
    }
}
