using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Albetros.Core.Enum;

namespace Albetros.Game
{
    public partial class Structures
    {
        public class StatusMore : IStatus
        {
            private Entity _owner;
            private StatusType _status;
            private int _data;
            private int _secs;
            private Timer _timer;
            private int _times;

            private readonly StatusTickDelegate _tickDelegate;
            private readonly StatusExpiredDelegate _expiredDelegate;

            public StatusMore(Entity entity, StatusType status, int power, int secs, int times)
                : this(entity, status, power, secs, times, null, null)
            {
            }

            public StatusMore(Entity entity, StatusType status, int power, int secs, int times, StatusTickDelegate onTick)
                : this(entity, status, power, secs, times, onTick, null)
            {
            }

            public StatusMore(Entity entity, StatusType status, int power, int secs, int times, StatusExpiredDelegate onExpired)
                : this(entity, status, power, secs, times, null, onExpired)
            {
            }

            public StatusMore(Entity entity, StatusType status, int power, int secs, int times, StatusTickDelegate onTick, StatusExpiredDelegate onExpired)
            {
                _owner = entity;
                _status = status;
                _data = power;
                _secs = secs * 1000;
                _times = times - 1;
                _tickDelegate = onTick;
                _expiredDelegate = onExpired;

                _timer = new Timer(ProcessTimer, null, _secs, _secs);
                Kernel.WriteLine("Creating status at {0}", DateTime.Now);
            }

            public void Dispose()
            {
                if (_owner != null)
                {
                    _owner.RemoveStatus(_status);
                }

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
            }

            public StatusType Id { get { return _status; } }

            public bool IsValid { get { return _timer != null && _times > 0; } }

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
                info.Times = _times;

                return IsValid;
            }

            public void ProcessTimer(object state)
            {
                if (!IsValid)
                {
                    if (_tickDelegate != null)
                    {
                        _tickDelegate(this);
                    }

                    Entity.DetachStatus(_owner, _status);
                    return;
                }

                _times--;
                if (_tickDelegate != null)
                {
                    _tickDelegate(this);
                }
            }

            public bool ChangeData(int power, int secs, int times)
            {
                if (!(secs > 0 && times > 0))
                    return false;

                _data = power;
                _secs = secs;
                _timer.Change(secs, secs);
                _times = times;
                return true;
            }

            public bool IncTime(int millis, int limit)
            {
                return false;
            }

            public bool ToFlash()
            {
                throw new NotImplementedException();
            }
        }
    }
}
