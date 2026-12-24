using System;
using System.Windows.Interop;

namespace FixCursor
{
    internal sealed class HotkeyHost : IDisposable
    {
        private const int HotkeyId = 0x4643; // "FC"
        public static readonly uint ShowMeMessageId = NativeMethods.RegisterWindowMessage("FixCursor_ShowMainWindow_v1");

        private HwndSource _source;
        private bool _registered;

        public event Action HotkeyPressed;
        public event Action ShowRequested;

        public bool IsRegistered
        {
            get { return _registered; }
        }

        public HotkeyHost()
        {
            HwndSourceParameters p = new HwndSourceParameters("FixCursor_HotkeyHost");
            p.Width = 0;
            p.Height = 0;
            p.PositionX = -32000;
            p.PositionY = -32000;
            p.WindowStyle = 0;
            _source = new HwndSource(p);
            _source.AddHook(WndProc);
        }

        public bool Register(uint modifiers, uint vk)
        {
            Unregister();
            if (_source == null || _source.Handle == IntPtr.Zero) return false;

            uint effectiveMods = modifiers | NativeMethods.MOD_NOREPEAT;
            _registered = NativeMethods.RegisterHotKey(_source.Handle, HotkeyId, effectiveMods, vk);
            return _registered;
        }

        public void Unregister()
        {
            if (_registered && _source != null && _source.Handle != IntPtr.Zero)
            {
                NativeMethods.UnregisterHotKey(_source.Handle, HotkeyId);
            }
            _registered = false;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
            {
                handled = true;
                Action handler = HotkeyPressed;
                if (handler != null) handler();
            }
            else if (ShowMeMessageId != 0 && (uint)msg == ShowMeMessageId)
            {
                handled = true;
                Action handler = ShowRequested;
                if (handler != null) handler();
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            Unregister();
            if (_source != null)
            {
                _source.RemoveHook(WndProc);
                _source.Dispose();
                _source = null;
            }
        }
    }
}
