using System;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WpfApp = System.Windows.Application;

namespace FixCursor
{
    internal static class Program
    {
        private const string MutexName = @"Local\FixCursor_SingleInstance_Mutex_v1";

        private static AppSettings _settings;
        private static HotkeyHost _hotkeyHost;
        private static CursorMonitorService _monitorService;
        private static NotifyIcon _trayIcon;
        private static ToolStripMenuItem _trayRecoverItem;
        private static ToolStripMenuItem _trayStartupItem;
        private static MainWindow _mainWindow;
        private static Icon _sharedAppIcon;

        [STAThread]
        public static int Main(string[] args)
        {
            bool startMinimized = false;
            bool recoverNowOnly = false;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string arg = args[i];
                    if (string.Equals(arg, "--tray", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase))
                    {
                        startMinimized = true;
                    }
                    else if (string.Equals(arg, "--recover-now", StringComparison.OrdinalIgnoreCase))
                    {
                        recoverNowOnly = true;
                    }
                    else if (string.Equals(arg, "--lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    {
                        Strings.SetLanguageOverride(args[++i]);
                    }
                    else if (arg.StartsWith("--lang=", StringComparison.OrdinalIgnoreCase))
                    {
                        Strings.SetLanguageOverride(arg.Substring(7));
                    }
                }
            }

            if (recoverNowOnly)
            {
                return RunOneShotRecovery();
            }

#if STORE_BUILD
            if (!startMinimized && AppSettings.IsLaunchedByStartupTask())
            {
                startMinimized = true;
            }
#endif

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Existing instance already running -> bring its window to front
                    if (HotkeyHost.ShowMeMessageId != 0)
                    {
                        NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, HotkeyHost.ShowMeMessageId, IntPtr.Zero, IntPtr.Zero);
                    }
                    return 0;
                }

                return RunApp(startMinimized);
            }
        }

        private static int RunOneShotRecovery()
        {
            AppSettings settings = AppSettings.Load();
            WpfApp app = new WpfApp();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
            {
                try
                {
                    string logPath = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "FixCursor",
                        "error.log");
                    string dir = System.IO.Path.GetDirectoryName(logPath);
                    if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                    System.IO.File.AppendAllText(logPath, DateTime.Now.ToString("s") + " " + e.Exception.ToString() + Environment.NewLine);
                }
                catch { }
            };

            app.Startup += delegate
            {
                CursorRecoveryEngine.Recover(settings, Strings.T("즉시 복구 실행", "One-shot recovery"), delegate(int x, int y)
                {
                    PingOverlayWindow.ShowAt(x, y);
                });
                settings.TotalRecoveries++;
                settings.Save();

                DispatcherTimer exitTimer = new DispatcherTimer();
                exitTimer.Interval = TimeSpan.FromMilliseconds(settings.ShowPingOverlay ? 1120 : 120);
                exitTimer.Tick += delegate
                {
                    exitTimer.Stop();
                    app.Shutdown(0);
                };
                exitTimer.Start();
            };

            return app.Run();
        }

        private static int RunApp(bool startMinimized)
        {
            System.Windows.Forms.Application.EnableVisualStyles();

            WpfApp app = new WpfApp();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
            {
                try
                {
                    string logPath = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "FixCursor",
                        "error.log");
                    string dir = System.IO.Path.GetDirectoryName(logPath);
                    if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                    System.IO.File.AppendAllText(logPath, DateTime.Now.ToString("s") + " " + e.Exception.ToString() + Environment.NewLine);
                }
                catch { }
            };

            app.Startup += delegate
            {
                _settings = AppSettings.Load();
                _sharedAppIcon = LoadExecutableIcon();
                ImageSource wpfIcon = CreateWpfIcon(_sharedAppIcon);

                _hotkeyHost = new HotkeyHost();
                bool hotkeyOk = _hotkeyHost.Register(_settings.HotkeyModifiers, _settings.HotkeyVk);
                _hotkeyHost.HotkeyPressed += delegate
                {
                    ExecuteRecovery(Strings.T("전역 단축키", "Global hotkey"));
                };
                _hotkeyHost.ShowRequested += delegate
                {
                    ShowMainWindow();
                };

                _monitorService = new CursorMonitorService(_settings, delegate(string reason)
                {
                    ExecuteRecovery(reason);
                });

                SetupTrayIcon();

                _mainWindow = new MainWindow(
                    _settings,
                    wpfIcon,
                    hotkeyOk,
                    ExecuteRecovery,
                    ShowPingAtCurrentCursor,
                    ChangeHotkey,
                    OnSettingsChanged,
                    OnMinimizedToTray,
                    ExitApplication);

                if (!startMinimized)
                {
                    ShowMainWindow();
                }
            };

            app.Exit += delegate
            {
                Cleanup();
            };

            return app.Run();
        }

        private static RecoveryResult ExecuteRecovery(string reason)
        {
            if (_monitorService != null)
            {
                _monitorService.NotifyManualRecovery();
            }

            RecoveryResult res = CursorRecoveryEngine.Recover(_settings, reason, delegate(int x, int y)
            {
                PingOverlayWindow.ShowAt(x, y);
            });

            if (res != null)
            {
                _settings.TotalRecoveries++;
                _settings.Save();
                if (_mainWindow != null)
                {
                    _mainWindow.ShowRecoveryResult(res);
                }
            }
            return res;
        }

        private static void ShowPingAtCurrentCursor()
        {
            CursorStatusInfo status = CursorRecoveryEngine.GetCursorStatus();
            PingOverlayWindow.ShowAt(status.X, status.Y);
        }

        private static bool ChangeHotkey(uint mods, uint vk)
        {
            bool ok = _hotkeyHost.Register(mods, vk);
            if (ok)
            {
                UpdateTrayLabels(mods, vk);
            }
            return ok;
        }

        private static void OnSettingsChanged()
        {
            if (_monitorService != null)
            {
                _monitorService.RefreshTimerState();
            }
            if (_trayStartupItem != null)
            {
                _trayStartupItem.Checked = AppSettings.IsRunAtStartupEnabled();
            }
        }

        private static void OnMinimizedToTray()
        {
            if (_settings != null && _settings.ShowTrayMinimizeHint && _trayIcon != null)
            {
                _settings.ShowTrayMinimizeHint = false;
                _settings.Save();
                string hk = AppSettings.FormatHotkey(_settings.HotkeyModifiers, _settings.HotkeyVk);
                _trayIcon.ShowBalloonTip(
                    2600,
                    Strings.T("FixCursor가 트레이에서 대기 중입니다", "FixCursor is running in the tray"),
                    string.Format(
                        Strings.T("커서가 사라지면 {0} 을 누르거나 마우스를 빠르게 흔들어 주세요.", "Press {0} or shake your mouse quickly if your cursor disappears."),
                        hk),
                    ToolTipIcon.Info);
            }
        }

        private static void SetupTrayIcon()
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            _trayRecoverItem = new ToolStripMenuItem();
            _trayRecoverItem.Font = new Font(_trayRecoverItem.Font, System.Drawing.FontStyle.Bold);
            _trayRecoverItem.Click += delegate { ExecuteRecovery(Strings.T("트레이 메뉴", "Tray menu")); };
            menu.Items.Add(_trayRecoverItem);

            ToolStripMenuItem pingItem = new ToolStripMenuItem(Strings.T("커서 위치 표시", "Show Cursor Ping"));
            pingItem.Click += delegate { ShowPingAtCurrentCursor(); };
            menu.Items.Add(pingItem);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem openItem = new ToolStripMenuItem(Strings.T("설정 창 열기", "Open Settings"));
            openItem.Click += delegate { ShowMainWindow(); };
            menu.Items.Add(openItem);

            _trayStartupItem = new ToolStripMenuItem(Strings.T("Windows 시작 시 자동 실행", "Start with Windows"));
            _trayStartupItem.CheckOnClick = false;
            _trayStartupItem.Checked = AppSettings.IsRunAtStartupEnabled();
            _trayStartupItem.Click += delegate
            {
                bool next = !AppSettings.IsRunAtStartupEnabled();
                AppSettings.SetRunAtStartup(next);
                _trayStartupItem.Checked = AppSettings.IsRunAtStartupEnabled();
                if (_mainWindow != null) _mainWindow.SyncStartupToggle();
            };
            menu.Items.Add(_trayStartupItem);

            menu.Items.Add(new ToolStripSeparator());

#if STORE_BUILD
            ToolStripMenuItem guideItem = new ToolStripMenuItem(Strings.T("사용 안내 · 문의 (블로그)", "User Guide & Support (Blog)"));
            guideItem.Click += delegate { AppLinks.OpenUrl(AppLinks.StoreGuideFromTrayUrl); };
            menu.Items.Add(guideItem);

            ToolStripMenuItem blogItem = new ToolStripMenuItem(Strings.T("개발자 블로그 (App Craft)", "Developer Blog (App Craft)"));
            blogItem.Click += delegate { AppLinks.OpenUrl(AppLinks.StoreBlogFromTrayUrl); };
            menu.Items.Add(blogItem);

            ToolStripMenuItem shareItem = new ToolStripMenuItem(Strings.T("안내 링크 복사", "Copy Guide Link"));
            shareItem.Click += delegate
            {
                if (AppLinks.CopyShareMessage() && _trayIcon != null)
                {
                    _trayIcon.ShowBalloonTip(
                        2200,
                        Strings.T("안내 링크가 복사되었습니다", "Guide link copied"),
                        Strings.T("메신저나 문서에 붙여넣어 FixCursor 안내 주소를 공유할 수 있습니다.", "Paste it anywhere to share the FixCursor guide link."),
                        ToolTipIcon.Info);
                }
            };
            menu.Items.Add(shareItem);
#else
            ToolStripMenuItem updateItem = new ToolStripMenuItem(Strings.T("최신 버전 확인 · 다운로드 (블로그)", "Check Updates & Download (Blog)"));
            updateItem.Click += delegate { AppLinks.OpenUrl(AppLinks.BlogUpdateFromTrayUrl); };
            menu.Items.Add(updateItem);

            ToolStripMenuItem blogItem = new ToolStripMenuItem(Strings.T("다른 무료 앱 보기 (App Craft 블로그)", "More Free Apps (App Craft Blog)"));
            blogItem.Click += delegate { AppLinks.OpenUrl(AppLinks.BlogFromTrayUrl); };
            menu.Items.Add(blogItem);

            ToolStripMenuItem ksecItem = new ToolStripMenuItem(Strings.T("함께 쓰기: K-SecRemover (보안 프로그램 정리)", "Also try: K-SecRemover"));
            ksecItem.Click += delegate { AppLinks.OpenUrl(AppLinks.KSecRemoverFromTrayUrl); };
            menu.Items.Add(ksecItem);

            ToolStripMenuItem shareItem = new ToolStripMenuItem(Strings.T("블로그 추천 링크 복사", "Copy Share Link"));
            shareItem.Click += delegate
            {
                if (AppLinks.CopyShareMessage() && _trayIcon != null)
                {
                    _trayIcon.ShowBalloonTip(
                        2200,
                        Strings.T("추천 링크가 복사되었습니다", "Share link copied"),
                        Strings.T("메신저나 문서에 붙여넣어 블로그 다운로드 주소를 공유할 수 있습니다.", "Paste it anywhere to share the FixCursor download link."),
                        ToolTipIcon.Info);
                }
            };
            menu.Items.Add(shareItem);
#endif

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exitItem = new ToolStripMenuItem(Strings.T("종료", "Exit"));
            exitItem.Click += delegate { ExitApplication(); };
            menu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _sharedAppIcon ?? SystemIcons.Application;
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.Visible = true;
            _trayIcon.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    ShowMainWindow();
                }
            };
            _trayIcon.DoubleClick += delegate { ShowMainWindow(); };

            UpdateTrayLabels(_settings.HotkeyModifiers, _settings.HotkeyVk);
        }

        private static void UpdateTrayLabels(uint mods, uint vk)
        {
            string hk = AppSettings.FormatHotkey(mods, vk);
            if (_trayRecoverItem != null)
            {
                _trayRecoverItem.Text = string.Format(Strings.T("지금 커서 복구 ({0})", "Recover Cursor Now ({0})"), hk);
            }
            if (_trayIcon != null)
            {
                string tip = string.Format(Strings.T("FixCursor - 마우스 커서 복구 ({0})", "FixCursor - Cursor Recovery ({0})"), hk);
                if (tip.Length > 63) tip = tip.Substring(0, 63);
                _trayIcon.Text = tip;
            }
        }

        private static void ShowMainWindow()
        {
            if (_mainWindow == null) return;
            if (!_mainWindow.IsVisible)
            {
                _mainWindow.Show();
            }
            if (_mainWindow.WindowState == WindowState.Minimized)
            {
                _mainWindow.WindowState = WindowState.Normal;
            }
            _mainWindow.Activate();
            _mainWindow.Topmost = true;
            _mainWindow.Topmost = false;
            _mainWindow.Focus();
        }

        private static void ExitApplication()
        {
            if (_mainWindow != null)
            {
                _mainWindow.AllowRealClose();
                try { _mainWindow.Close(); } catch { }
            }
            WpfApp.Current.Shutdown(0);
        }

        private static void Cleanup()
        {
            if (_monitorService != null)
            {
                _monitorService.Stop();
                _monitorService = null;
            }
            if (_hotkeyHost != null)
            {
                _hotkeyHost.Dispose();
                _hotkeyHost = null;
            }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_sharedAppIcon != null)
            {
                _sharedAppIcon.Dispose();
                _sharedAppIcon = null;
            }
        }

        private static Icon LoadExecutableIcon()
        {
            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                return Icon.ExtractAssociatedIcon(exePath);
            }
            catch
            {
                return SystemIcons.Application;
            }
        }

        private static ImageSource CreateWpfIcon(Icon icon)
        {
            if (icon == null) return null;
            try
            {
                return Imaging.CreateBitmapSourceFromHIcon(
                    icon.Handle,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
            }
            catch
            {
                return null;
            }
        }
    }
}
