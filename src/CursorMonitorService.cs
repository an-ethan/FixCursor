using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace FixCursor
{
    internal sealed class CursorMonitorService
    {
        private readonly AppSettings _settings;
        private readonly Action<string> _triggerRecovery;
        private readonly DispatcherTimer _timer;

        // Shake detection state
        private int _lastX;
        private int _lastY;
        private bool _hasLastPoint;
        private int _lastDirX;
        private int _accumulatedDx;
        private readonly Queue<DateTime> _reversalTimes = new Queue<DateTime>();

        // Hidden-cursor auto-recovery state
        private DateTime _hiddenStartTime = DateTime.MinValue;
        private double _hiddenTravelDistance;
        private DateTime _lastAutoRecoveryTime = DateTime.MinValue;

        public CursorMonitorService(AppSettings settings, Action<string> triggerRecovery)
        {
            _settings = settings;
            _triggerRecovery = triggerRecovery;
            _timer = new DispatcherTimer();
            _timer.Tick += OnTick;
            RefreshTimerState();
        }

        public void RefreshTimerState()
        {
            if (!_settings.ShakeToRecover && !_settings.AutoRecoverWhenHidden)
            {
                _timer.Stop();
                ResetTracking();
                return;
            }

            _timer.Interval = _settings.ShakeToRecover
                ? TimeSpan.FromMilliseconds(35)
                : TimeSpan.FromMilliseconds(250);

            if (!_timer.IsEnabled)
            {
                ResetTracking();
                _timer.Start();
            }
        }

        public void NotifyManualRecovery()
        {
            _lastAutoRecoveryTime = DateTime.UtcNow;
            ResetTracking();
        }

        public void Stop()
        {
            _timer.Stop();
        }

        private void ResetTracking()
        {
            _hasLastPoint = false;
            _lastDirX = 0;
            _accumulatedDx = 0;
            _reversalTimes.Clear();
            _hiddenStartTime = DateTime.MinValue;
            _hiddenTravelDistance = 0;
        }

        private void OnTick(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            CursorStatusInfo status = CursorRecoveryEngine.GetCursorStatus();

            if (!_hasLastPoint)
            {
                _lastX = status.X;
                _lastY = status.Y;
                _hasLastPoint = true;
                return;
            }

            int dx = status.X - _lastX;
            int dy = status.Y - _lastY;
            _lastX = status.X;
            _lastY = status.Y;

            // 1. Shake-to-recover check
            if (_settings.ShakeToRecover)
            {
                if (CheckShake(dx, dy, now))
                {
                    if ((now - _lastAutoRecoveryTime).TotalSeconds >= 2.5)
                    {
                        if (!_settings.IgnoreFullscreenApps || !CursorRecoveryEngine.IsForegroundFullscreen())
                        {
                            _lastAutoRecoveryTime = now;
                            ResetTracking();
                            _triggerRecovery(Strings.T("마우스 흔들기 감지", "Mouse shake"));
                            return;
                        }
                    }
                }
            }

            // 2. Hidden cursor auto-recovery check
            if (_settings.AutoRecoverWhenHidden)
            {
                bool isHidden = !status.IsShowing && !status.IsSuppressed;
                if (isHidden)
                {
                    double stepDist = Math.Sqrt((double)dx * dx + (double)dy * dy);
                    if (stepDist > 2.0)
                    {
                        if (_hiddenStartTime == DateTime.MinValue)
                        {
                            _hiddenStartTime = now;
                            _hiddenTravelDistance = 0;
                        }
                        _hiddenTravelDistance += stepDist;

                        bool cooldownPassed = (now - _lastAutoRecoveryTime).TotalSeconds >= 5.0;
                        if (cooldownPassed &&
                            (now - _hiddenStartTime).TotalMilliseconds >= 1100 &&
                            _hiddenTravelDistance >= 140.0)
                        {
                            if (!_settings.IgnoreFullscreenApps || !CursorRecoveryEngine.IsForegroundFullscreen())
                            {
                                _lastAutoRecoveryTime = now;
                                ResetTracking();
                                _triggerRecovery(Strings.T("숨겨진 커서 자동 감지", "Hidden cursor detected"));
                                return;
                            }
                        }
                    }
                }
                else
                {
                    _hiddenStartTime = DateTime.MinValue;
                    _hiddenTravelDistance = 0;
                }
            }
        }

        private bool CheckShake(int dx, int dy, DateTime now)
        {
            // Prune reversals older than 650ms
            while (_reversalTimes.Count > 0 && (now - _reversalTimes.Peek()).TotalMilliseconds > 650)
            {
                _reversalTimes.Dequeue();
            }

            if (dx == 0) return false;

            int dir = dx > 0 ? 1 : -1;
            if (_lastDirX == 0)
            {
                _lastDirX = dir;
                _accumulatedDx = dx;
                return false;
            }

            if (dir == _lastDirX)
            {
                _accumulatedDx += dx;
            }
            else
            {
                // Direction reversed: count only deliberate swings (>= 55px in prior direction)
                if (Math.Abs(_accumulatedDx) >= 55)
                {
                    _reversalTimes.Enqueue(now);
                }
                _lastDirX = dir;
                _accumulatedDx = dx;
            }

            return _reversalTimes.Count >= 4;
        }
    }
}
