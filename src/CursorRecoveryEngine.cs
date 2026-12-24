using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace FixCursor
{
    internal sealed class CursorStatusInfo
    {
        public int X { get; set; }
        public int Y { get; set; }
        public bool IsShowing { get; set; }
        public bool IsSuppressed { get; set; }
    }

    internal sealed class RecoveryResult
    {
        public int FinalX { get; set; }
        public int FinalY { get; set; }
        public string Reason { get; set; }
        public DateTime Timestamp { get; set; }
        public bool MovedToCenter { get; set; }
        public bool DeepResetApplied { get; set; }
    }

    internal static class CursorRecoveryEngine
    {
        private static readonly object RecoveryLock = new object();
        private static bool _isRecovering;

        public static CursorStatusInfo GetCursorStatus()
        {
            CursorStatusInfo info = new CursorStatusInfo();
            NativeMethods.CURSORINFO ci = new NativeMethods.CURSORINFO();
            ci.cbSize = Marshal.SizeOf(typeof(NativeMethods.CURSORINFO));
            if (NativeMethods.GetCursorInfo(ref ci))
            {
                info.X = ci.ptScreenPos.X;
                info.Y = ci.ptScreenPos.Y;
                info.IsShowing = (ci.flags & NativeMethods.CURSOR_SHOWING) != 0;
                info.IsSuppressed = (ci.flags & NativeMethods.CURSOR_SUPPRESSED) != 0;
            }
            else
            {
                NativeMethods.POINT pt;
                if (NativeMethods.GetCursorPos(out pt))
                {
                    info.X = pt.X;
                    info.Y = pt.Y;
                }
                info.IsShowing = true;
            }
            return info;
        }

        public static bool IsForegroundFullscreen()
        {
            try
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                if (fg == NativeMethods.GetDesktopWindow() || fg == NativeMethods.GetShellWindow()) return false;

                uint fgPid;
                NativeMethods.GetWindowThreadProcessId(fg, out fgPid);
                if (fgPid == (uint)Process.GetCurrentProcess().Id) return false;

                StringBuilder cls = new StringBuilder(128);
                NativeMethods.GetClassName(fg, cls, cls.Capacity);
                string className = cls.ToString();
                if (className == "Progman" || className == "WorkerW" || className == "Shell_TrayWnd" || className == "Shell_SecondaryTrayWnd")
                {
                    return false;
                }

                NativeMethods.RECT winRect;
                if (!NativeMethods.GetWindowRect(fg, out winRect)) return false;

                IntPtr hMon = NativeMethods.MonitorFromWindow(fg, NativeMethods.MONITOR_DEFAULTTONEAREST);
                if (hMon == IntPtr.Zero) return false;

                NativeMethods.MONITORINFO mi = new NativeMethods.MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFO));
                if (!NativeMethods.GetMonitorInfo(hMon, ref mi)) return false;

                int tol = 2;
                bool coversMonitor =
                    winRect.Left <= mi.rcMonitor.Left + tol &&
                    winRect.Top <= mi.rcMonitor.Top + tol &&
                    winRect.Right >= mi.rcMonitor.Right - tol &&
                    winRect.Bottom >= mi.rcMonitor.Bottom - tol;

                return coversMonitor;
            }
            catch
            {
                return false;
            }
        }

        public static RecoveryResult Recover(AppSettings settings, string reason, Action<int, int> onShowPing)
        {
            lock (RecoveryLock)
            {
                if (_isRecovering) return null;
                _isRecovering = true;
            }

            try
            {
                // 1. Release cursor clipping and mouse capture
                NativeMethods.ReleaseCapture();
                NativeMethods.ClipCursor(IntPtr.Zero);

                // 2. Reload system cursor scheme bitmaps
                NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETCURSORS, 0, IntPtr.Zero, 0);

                // 3. Optional Deep Hardware Cursor Reset (toggles mouse trails briefly to reset GPU/DWM hardware cursor plane)
                bool deepApplied = false;
                if (settings.DeepHardwareReset)
                {
                    uint originalTrails = 0;
                    bool gotOriginal = NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETMOUSETRAILS, 0, ref originalTrails, 0);
                    if (gotOriginal)
                    {
                        try
                        {
                            if (originalTrails <= 1)
                            {
                                NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETMOUSETRAILS, 2, IntPtr.Zero, 0);
                                Thread.Sleep(35);
                                deepApplied = true;
                            }
                        }
                        finally
                        {
                            NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETMOUSETRAILS, originalTrails, IntPtr.Zero, 0);
                        }
                    }
                }

                // Ensure this thread's cursor display counter >= 0
                for (int i = 0; i < 10; i++)
                {
                    if (NativeMethods.ShowCursor(true) >= 0) break;
                }

                // 4. Move to primary monitor center (if enabled) + wake HID/rendering with micro-nudge
                int targetX;
                int targetY;
                if (settings.CenterOnPrimaryMonitor)
                {
                    System.Drawing.Rectangle primary = Screen.PrimaryScreen.Bounds;
                    targetX = primary.Left + (primary.Width / 2);
                    targetY = primary.Top + (primary.Height / 2);
                    NativeMethods.SetCursorPos(targetX, targetY);
                }
                else
                {
                    NativeMethods.POINT pt;
                    if (NativeMethods.GetCursorPos(out pt))
                    {
                        targetX = pt.X;
                        targetY = pt.Y;
                    }
                    else
                    {
                        System.Drawing.Rectangle primary = Screen.PrimaryScreen.Bounds;
                        targetX = primary.Left + (primary.Width / 2);
                        targetY = primary.Top + (primary.Height / 2);
                        NativeMethods.SetCursorPos(targetX, targetY);
                    }
                }

                // Micro mouse movement via SendInput to wake hardware cursor and clear pointer-vanish state
                SendRelativeMouseMove(2, 2);
                Thread.Sleep(15);
                SendRelativeMouseMove(-2, -2);

                // Set standard arrow cursor on current thread
                IntPtr hArrow = NativeMethods.LoadCursor(IntPtr.Zero, new IntPtr(NativeMethods.IDC_ARROW));
                if (hArrow != IntPtr.Zero)
                {
                    NativeMethods.SetCursor(hArrow);
                }

                // 5. Brief invisible topmost wake window under cursor so Windows processes WM_SETCURSOR cleanly
                FlashCursorWakeWindow(targetX, targetY);

                // Re-read final coordinates
                NativeMethods.POINT finalPt;
                if (NativeMethods.GetCursorPos(out finalPt))
                {
                    targetX = finalPt.X;
                    targetY = finalPt.Y;
                }

                // 6. Visual ping overlay
                if (settings.ShowPingOverlay && onShowPing != null)
                {
                    onShowPing(targetX, targetY);
                }

                return new RecoveryResult
                {
                    FinalX = targetX,
                    FinalY = targetY,
                    Reason = reason,
                    Timestamp = DateTime.Now,
                    MovedToCenter = settings.CenterOnPrimaryMonitor,
                    DeepResetApplied = deepApplied
                };
            }
            finally
            {
                lock (RecoveryLock)
                {
                    _isRecovering = false;
                }
            }
        }

        private static void SendRelativeMouseMove(int dx, int dy)
        {
            NativeMethods.INPUT[] inputs = new NativeMethods.INPUT[1];
            inputs[0].type = NativeMethods.INPUT_MOUSE;
            inputs[0].U.mi.dx = dx;
            inputs[0].U.mi.dy = dy;
            inputs[0].U.mi.dwFlags = NativeMethods.MOUSEEVENTF_MOVE;
            NativeMethods.SendInput(1, inputs, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
        }

        private static void FlashCursorWakeWindow(int physX, int physY)
        {
            try
            {
                double scaleX, scaleY;
                NativeMethods.GetMonitorDpiScale(physX, physY, out scaleX, out scaleY);

                double size = 64.0;
                double left = (physX / scaleX) - (size / 2.0);
                double top = (physY / scaleY) - (size / 2.0);

                Window wake = new Window();
                wake.WindowStyle = WindowStyle.None;
                wake.AllowsTransparency = true;
                // Non-zero alpha ensures Win32 hit-tests the window and fires WM_SETCURSOR
                wake.Background = new SolidColorBrush(Color.FromArgb(2, 0, 0, 0));
                wake.Width = size;
                wake.Height = size;
                wake.Left = left;
                wake.Top = top;
                wake.Topmost = true;
                wake.ShowInTaskbar = false;
                wake.ShowActivated = false;
                wake.ResizeMode = ResizeMode.NoResize;
                wake.Cursor = System.Windows.Input.Cursors.Arrow;
                wake.SourceInitialized += delegate
                {
                    IntPtr hwnd = new WindowInteropHelper(wake).Handle;
                    int ex = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
                    NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE,
                        ex | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE);

                    int physSize = (int)Math.Round(size * scaleX);
                    NativeMethods.SetWindowPos(
                        hwnd,
                        NativeMethods.HWND_TOPMOST,
                        physX - (physSize / 2),
                        physY - (physSize / 2),
                        physSize,
                        physSize,
                        NativeMethods.SWP_NOACTIVATE);
                };

                wake.Show();

                DispatcherTimer closeTimer = new DispatcherTimer();
                closeTimer.Interval = TimeSpan.FromMilliseconds(55);
                closeTimer.Tick += delegate
                {
                    closeTimer.Stop();
                    try { wake.Close(); } catch { }
                };
                closeTimer.Start();
            }
            catch
            {
                // Ignore if called in a headless context
            }
        }
    }
}
