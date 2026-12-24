using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FixCursor
{
    internal sealed class PingOverlayWindow : Window
    {
        private static PingOverlayWindow _activePing;

        private readonly int _physX;
        private readonly int _physY;
        private readonly double _logicalSize = 180.0;

        public static void ShowAt(int physX, int physY)
        {
            try
            {
                if (_activePing != null)
                {
                    try { _activePing.Close(); } catch { }
                    _activePing = null;
                }

                PingOverlayWindow win = new PingOverlayWindow(physX, physY);
                _activePing = win;
                win.Show();
            }
            catch
            {
                // Non-critical visual effect
            }
        }

        private PingOverlayWindow(int physX, int physY)
        {
            _physX = physX;
            _physY = physY;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Width = _logicalSize;
            Height = _logicalSize;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            IsHitTestVisible = false;

            double scaleX, scaleY;
            NativeMethods.GetMonitorDpiScale(physX, physY, out scaleX, out scaleY);
            Left = (physX / scaleX) - (_logicalSize / 2.0);
            Top = (physY / scaleY) - (_logicalSize / 2.0);

            Grid root = new Grid();
            root.Width = _logicalSize;
            root.Height = _logicalSize;
            root.IsHitTestVisible = false;

            // Outer cyan sonar ring
            Ellipse ring1 = CreateRing(Color.FromRgb(6, 182, 212), 4.0);
            // Second indigo sonar ring
            Ellipse ring2 = CreateRing(Color.FromRgb(37, 99, 235), 3.5);
            // Inner crisp highlight halo
            Ellipse centerGlow = new Ellipse();
            centerGlow.Width = 26;
            centerGlow.Height = 26;
            centerGlow.Stroke = new SolidColorBrush(Color.FromRgb(37, 99, 235));
            centerGlow.StrokeThickness = 2.5;
            centerGlow.Fill = new SolidColorBrush(Color.FromArgb(70, 56, 189, 248));
            centerGlow.HorizontalAlignment = HorizontalAlignment.Center;
            centerGlow.VerticalAlignment = VerticalAlignment.Center;
            centerGlow.RenderTransformOrigin = new Point(0.5, 0.5);
            centerGlow.RenderTransform = new ScaleTransform(1.0, 1.0);

            root.Children.Add(ring1);
            root.Children.Add(ring2);
            root.Children.Add(centerGlow);
            Content = root;

            SourceInitialized += OnSourceInitialized;
            Loaded += delegate
            {
                StartRingAnimation(ring1, 0, 820, 0.22, 1.0);
                StartRingAnimation(ring2, 150, 820, 0.18, 0.88);
                StartCenterAnimation(centerGlow);

                DispatcherTimer closeTimer = new DispatcherTimer();
                closeTimer.Interval = TimeSpan.FromMilliseconds(1020);
                closeTimer.Tick += delegate
                {
                    closeTimer.Stop();
                    if (_activePing == this) _activePing = null;
                    try { Close(); } catch { }
                };
                closeTimer.Start();
            };
        }

        private Ellipse CreateRing(Color strokeColor, double thickness)
        {
            Ellipse e = new Ellipse();
            e.Width = _logicalSize - 12;
            e.Height = _logicalSize - 12;
            e.Stroke = new SolidColorBrush(strokeColor);
            e.StrokeThickness = thickness;
            e.Fill = Brushes.Transparent;
            e.HorizontalAlignment = HorizontalAlignment.Center;
            e.VerticalAlignment = VerticalAlignment.Center;
            e.RenderTransformOrigin = new Point(0.5, 0.5);
            e.RenderTransform = new ScaleTransform(0.2, 0.2);
            e.Opacity = 0.0;
            return e;
        }

        private void StartRingAnimation(Ellipse ring, int delayMs, int durationMs, double fromScale, double toScale)
        {
            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            TimeSpan begin = TimeSpan.FromMilliseconds(delayMs);
            Duration dur = new Duration(TimeSpan.FromMilliseconds(durationMs));

            DoubleAnimation sx = new DoubleAnimation(fromScale, toScale, dur);
            sx.BeginTime = begin;
            sx.EasingFunction = ease;

            DoubleAnimation sy = new DoubleAnimation(fromScale, toScale, dur);
            sy.BeginTime = begin;
            sy.EasingFunction = ease;

            DoubleAnimation op = new DoubleAnimation(0.95, 0.0, dur);
            op.BeginTime = begin;
            op.EasingFunction = ease;

            ScaleTransform st = (ScaleTransform)ring.RenderTransform;
            st.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
            ring.BeginAnimation(UIElement.OpacityProperty, op);
        }

        private void StartCenterAnimation(Ellipse dot)
        {
            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            Duration dur = new Duration(TimeSpan.FromMilliseconds(750));

            DoubleAnimation sx = new DoubleAnimation(1.35, 0.5, dur);
            sx.EasingFunction = ease;
            DoubleAnimation sy = new DoubleAnimation(1.35, 0.5, dur);
            sy.EasingFunction = ease;
            DoubleAnimation op = new DoubleAnimation(0.95, 0.0, dur);
            op.BeginTime = TimeSpan.FromMilliseconds(180);
            op.EasingFunction = ease;

            ScaleTransform st = (ScaleTransform)dot.RenderTransform;
            st.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
            dot.BeginAnimation(UIElement.OpacityProperty, op);
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            NativeMethods.SetWindowLong(
                hwnd,
                NativeMethods.GWL_EXSTYLE,
                exStyle | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE);

            double scaleX, scaleY;
            NativeMethods.GetMonitorDpiScale(_physX, _physY, out scaleX, out scaleY);
            int physW = (int)Math.Round(_logicalSize * scaleX);
            int physH = (int)Math.Round(_logicalSize * scaleY);
            int physLeft = _physX - (physW / 2);
            int physTop = _physY - (physH / 2);

            NativeMethods.SetWindowPos(
                hwnd,
                NativeMethods.HWND_TOPMOST,
                physLeft,
                physTop,
                physW,
                physH,
                NativeMethods.SWP_NOACTIVATE);
        }
    }
}
