using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FixCursor
{
    internal sealed class MainWindow : Window
    {
        private readonly AppSettings _settings;
        private readonly Func<string, RecoveryResult> _onRecoverRequested;
        private readonly Action _onPingOnlyRequested;
        private readonly Func<uint, uint, bool> _onHotkeyChanged;
        private readonly Action _onSettingsChanged;
        private readonly Action _onMinimizeToTray;
        private readonly Action _onExitRequested;

        private readonly DispatcherTimer _statusTimer;
        private bool _isCapturingHotkey;
        private bool _allowRealClose;
        private bool _isSyncingUi;

        // Dynamic UI references
        private Ellipse _statusDot;
        private TextBlock _statusText;

        private TextBlock _primaryHotkeyHint;
        private Ellipse _liveCursorDot;
        private TextBlock _liveCursorStateText;
        private TextBlock _liveCursorCoordText;

        private Border _feedbackBanner;
        private TextBlock _feedbackText;
        private Border _milestoneBanner;

        private Border _hotkeyBox;
        private StackPanel _keycapsPanel;
        private Button _changeHotkeyBtn;
        private Button _resetHotkeyBtn;
        private TextBlock _hotkeyNoteText;

        private CheckBox _chkCenter;
        private CheckBox _chkPing;
        private CheckBox _chkDeep;
        private CheckBox _chkShake;
        private CheckBox _chkAutoHidden;
        private CheckBox _chkIgnoreFullscreen;
        private CheckBox _chkStartup;

        // Calm Windows 11 native utility palette
        private static readonly FontFamily UiFont = new FontFamily("Malgun Gothic, Segoe UI");
        private static readonly Brush PageBg = new SolidColorBrush(Color.FromRgb(243, 243, 243));
        private static readonly Brush SurfaceBg = Brushes.White;
        private static readonly Brush FooterBg = new SolidColorBrush(Color.FromRgb(238, 238, 238));
        private static readonly Brush InsetBg = new SolidColorBrush(Color.FromRgb(248, 248, 248));
        private static readonly Brush BorderLight = new SolidColorBrush(Color.FromRgb(224, 224, 224));
        private static readonly Brush BorderDivider = new SolidColorBrush(Color.FromRgb(236, 236, 236));
        private static readonly Brush BorderInput = new SolidColorBrush(Color.FromRgb(204, 204, 204));

        private static readonly Brush TextPrimary = new SolidColorBrush(Color.FromRgb(26, 26, 26));
        private static readonly Brush TextSecondary = new SolidColorBrush(Color.FromRgb(96, 96, 96));
        private static readonly Brush TextMuted = new SolidColorBrush(Color.FromRgb(112, 112, 112));
        private static readonly Brush AccentBlue = new SolidColorBrush(Color.FromRgb(0, 103, 192));
        private static readonly Brush AccentLink = new SolidColorBrush(Color.FromRgb(0, 90, 158));
        private static readonly Brush StatusGreen = new SolidColorBrush(Color.FromRgb(15, 123, 15));
        private static readonly Brush StatusAmber = new SolidColorBrush(Color.FromRgb(157, 93, 0));

        public MainWindow(
            AppSettings settings,
            ImageSource windowIcon,
            bool initialHotkeyRegistered,
            Func<string, RecoveryResult> onRecoverRequested,
            Action onPingOnlyRequested,
            Func<uint, uint, bool> onHotkeyChanged,
            Action onSettingsChanged,
            Action onMinimizeToTray,
            Action onExitRequested)
        {
            _settings = settings;
            _onRecoverRequested = onRecoverRequested;
            _onPingOnlyRequested = onPingOnlyRequested;
            _onHotkeyChanged = onHotkeyChanged;
            _onSettingsChanged = onSettingsChanged;
            _onMinimizeToTray = onMinimizeToTray;
            _onExitRequested = onExitRequested;

            Title = Strings.T("FixCursor - 마우스 커서 살리기", "FixCursor - Mouse Cursor Recovery");
            Width = 448;
            SizeToContent = SizeToContent.Height;
            MaxHeight = Math.Max(540, SystemParameters.WorkArea.Height - 24);
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = PageBg;
            FontFamily = Strings.IsKorean ? UiFont : new FontFamily("Segoe UI, Malgun Gothic");
            Focusable = true;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            if (windowIcon != null)
            {
                Icon = windowIcon;
            }

            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                NativeMethods.TrySetRoundedCorners(hwnd);
            };

            PreviewKeyDown += OnWindowPreviewKeyDown;
            Closing += OnWindowClosing;
            IsVisibleChanged += OnWindowVisibleChanged;

            BuildUi();
            SyncFromSettings();
            UpdateHotkeyStatus(initialHotkeyRegistered);

            _statusTimer = new DispatcherTimer();
            _statusTimer.Interval = TimeSpan.FromMilliseconds(250);
            _statusTimer.Tick += delegate { UpdateLiveCursorIndicator(); };
        }

        public void AllowRealClose()
        {
            _allowRealClose = true;
        }

        public void SyncStartupToggle()
        {
            if (_chkStartup != null)
            {
                _isSyncingUi = true;
                try
                {
                    bool enabled = AppSettings.IsRunAtStartupEnabled();
                    if (_chkStartup.IsChecked != enabled)
                    {
                        _chkStartup.IsChecked = enabled;
                    }
                }
                finally
                {
                    _isSyncingUi = false;
                }
            }
        }

        public void ShowRecoveryResult(RecoveryResult result)
        {
            if (result == null) return;
            string timeStr = result.Timestamp.ToString("HH:mm:ss");
            string centerNote = result.MovedToCenter
                ? Strings.T("화면 중앙 이동", "Centered")
                : Strings.T("현재 위치 유지", "Position kept");
            _feedbackText.Text = string.Format(
                Strings.T("복구 완료 ({0}, {1}, {2}) · 누적 {3}회", "Recovered ({0}, {1}, {2}) · Total {3}"),
                result.Reason,
                centerNote,
                timeStr,
                _settings.TotalRecoveries);
            _feedbackBanner.Background = new SolidColorBrush(Color.FromRgb(235, 247, 237));
            _feedbackBanner.BorderBrush = new SolidColorBrush(Color.FromRgb(183, 223, 189));
            _feedbackText.Foreground = new SolidColorBrush(Color.FromRgb(20, 89, 32));
            _feedbackBanner.Visibility = Visibility.Visible;
            UpdateMilestoneBannerVisibility();
            UpdateLiveCursorIndicator();
        }

        private void ShowInfoNotice(string message)
        {
            _feedbackText.Text = message;
            _feedbackBanner.Background = new SolidColorBrush(Color.FromRgb(237, 244, 252));
            _feedbackBanner.BorderBrush = new SolidColorBrush(Color.FromRgb(183, 213, 242));
            _feedbackText.Foreground = new SolidColorBrush(Color.FromRgb(25, 68, 112));
            _feedbackBanner.Visibility = Visibility.Visible;
        }

        private void UpdateMilestoneBannerVisibility()
        {
            if (_milestoneBanner == null) return;
            bool shouldShow = !_settings.PromoDismissed && _settings.TotalRecoveries >= 3;
            _milestoneBanner.Visibility = shouldShow ? Visibility.Visible : Visibility.Collapsed;
        }

        public void UpdateHotkeyStatus(bool registered)
        {
            if (registered)
            {
                _statusDot.Fill = StatusGreen;
                _statusText.Foreground = TextSecondary;
                _statusText.Text = Strings.T("대기 중", "Ready");
            }
            else
            {
                _statusDot.Fill = StatusAmber;
                _statusText.Foreground = StatusAmber;
                _statusText.Text = Strings.T("단축키 충돌", "Hotkey conflict");
            }
        }

        private void OnWindowVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible)
            {
                SyncStartupToggle();
                UpdateLiveCursorIndicator();
                _statusTimer.Start();
            }
            else
            {
                StopHotkeyCapture(false);
                _statusTimer.Stop();
            }
        }

        private void OnWindowClosing(object sender, CancelEventArgs e)
        {
            if (!_allowRealClose)
            {
                e.Cancel = true;
                StopHotkeyCapture(false);
                Hide();
                if (_onMinimizeToTray != null) _onMinimizeToTray();
            }
        }

        private void BuildUi()
        {
            ControlTemplate checkboxTemplate = CreateNativeCheckBoxTemplate();

            StackPanel shell = new StackPanel();

            // 1. Compact Native Header Strip
            Border headerBar = new Border
            {
                Background = SurfaceBg,
                BorderBrush = BorderLight,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(16, 12, 16, 12)
            };

            Grid header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            UIElement logo = CreateAppIcon();
            Grid.SetColumn(logo, 0);
            header.Children.Add(logo);

            StackPanel titleStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(11, 0, 8, 0)
            };

            StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock
            {
                Text = "FixCursor",
                FontSize = 15.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextPrimary,
                VerticalAlignment = VerticalAlignment.Bottom
            });
            titleRow.Children.Add(new TextBlock
            {
                Text = AppLinks.AppVersion,
                FontSize = 11,
                Foreground = TextMuted,
                Margin = new Thickness(6, 0, 0, 1.5),
                VerticalAlignment = VerticalAlignment.Bottom
            });

            TextBlock subtitleText = new TextBlock
            {
                Text = Strings.T("마우스 커서 복구 유틸리티", "Mouse Cursor Recovery Utility"),
                FontSize = 11.5,
                Foreground = TextSecondary,
                Margin = new Thickness(0, 1, 0, 0)
            };

            titleStack.Children.Add(titleRow);
            titleStack.Children.Add(subtitleText);
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);

            StackPanel statusRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            _statusDot = new Ellipse
            {
                Width = 7,
                Height = 7,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            _statusText = new TextBlock
            {
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            statusRow.Children.Add(_statusDot);
            statusRow.Children.Add(_statusText);
            Grid.SetColumn(statusRow, 2);
            header.Children.Add(statusRow);

            headerBar.Child = header;
            shell.Children.Add(headerBar);

            // 2. Main Body Area
            StackPanel body = new StackPanel
            {
                Margin = new Thickness(16, 14, 16, 14)
            };

            // Primary action row
            Grid actionRow = new Grid();
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Button recoverBtn = CreatePrimaryButton();
            Grid.SetColumn(recoverBtn, 0);
            recoverBtn.Click += delegate
            {
                if (_onRecoverRequested != null)
                {
                    _onRecoverRequested(Strings.T("복구 버튼", "Recover button"));
                }
            };
            actionRow.Children.Add(recoverBtn);

            Button pingBtn = CreateSecondaryButton(Strings.T("위치 표시", "Show Ping"), 36);
            pingBtn.MinWidth = 82;
            pingBtn.Padding = new Thickness(12, 0, 12, 0);
            pingBtn.ToolTip = Strings.T("현재 커서 위치에 원형 파동을 표시해 눈으로 찾게 합니다.", "Displays a brief ripple around the current cursor position.");
            Grid.SetColumn(pingBtn, 2);
            pingBtn.Click += delegate
            {
                if (_onPingOnlyRequested != null) _onPingOnlyRequested();
            };
            actionRow.Children.Add(pingBtn);
            body.Children.Add(actionRow);

            // Live cursor status strip
            Border liveBar = new Border
            {
                Background = SurfaceBg,
                BorderBrush = BorderLight,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 8, 0, 0)
            };
            Grid liveGrid = new Grid();
            liveGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            liveGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel liveLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _liveCursorDot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = StatusGreen,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0)
            };
            _liveCursorStateText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            liveLeft.Children.Add(_liveCursorDot);
            liveLeft.Children.Add(_liveCursorStateText);
            Grid.SetColumn(liveLeft, 0);
            liveGrid.Children.Add(liveLeft);

            _liveCursorCoordText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_liveCursorCoordText, 1);
            liveGrid.Children.Add(_liveCursorCoordText);

            liveBar.Child = liveGrid;
            body.Children.Add(liveBar);

            // Feedback banner (collapsed by default)
            _feedbackBanner = new Border
            {
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 7, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _feedbackText = new TextBlock
            {
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap
            };
            _feedbackBanner.Child = _feedbackText;
            body.Children.Add(_feedbackBanner);

            // Quiet milestone notice (after 3+ recoveries, dismissible)
            _milestoneBanner = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(237, 244, 252)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(183, 213, 242)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 7, 0, 0),
                Visibility = Visibility.Collapsed
            };
            Grid msGrid = new Grid();
            msGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            msGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            msGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock msText = new TextBlock
            {
#if STORE_BUILD
                Text = Strings.T("복구가 도움이 되셨다면 개발자 블로그에서 사용 팁도 확인해 보세요.", "Helpful so far? Visit the developer blog for tips and updates."),
#else
                Text = Strings.T("복구가 도움이 되셨다면 다른 무료 도구도 확인해 보세요.", "Helpful so far? Check out more free tools on our blog."),
#endif
                FontSize = 11.2,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 58, 95)),
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(msText, 0);
            msGrid.Children.Add(msText);

            TextBlock msLink = CreateInlineLink(Strings.T("블로그 열기", "Open Blog"), delegate { AppLinks.OpenUrl(AppLinks.BlogFromMilestoneUrl); });
            msLink.FontSize = 11.2;
            msLink.Margin = new Thickness(10, 0, 0, 0);
            msLink.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(msLink, 1);
            msGrid.Children.Add(msLink);

            TextBlock msClose = new TextBlock
            {
                Text = Strings.T("닫기", "Dismiss"),
                FontSize = 11.2,
                Foreground = TextMuted,
                Cursor = Cursors.Hand,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = Strings.T("다시 표시하지 않음", "Don't show again")
            };
            msClose.MouseLeftButtonUp += delegate
            {
                _settings.PromoDismissed = true;
                _settings.Save();
                _milestoneBanner.Visibility = Visibility.Collapsed;
            };
            Grid.SetColumn(msClose, 2);
            msGrid.Children.Add(msClose);

            _milestoneBanner.Child = msGrid;
            body.Children.Add(_milestoneBanner);

            // 3. Hotkey Section
            body.Children.Add(CreateSectionHeader(Strings.T("단축키", "Global Hotkey"), 13));

            Border hotkeyPanel = CreatePanel(new Thickness(10, 9, 10, 9));
            StackPanel hkStack = new StackPanel();

            Grid hkRow = new Grid();
            hkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _hotkeyBox = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(250, 250, 250)),
                BorderBrush = BorderInput,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(8, 0, 8, 0),
                Height = 30,
                Cursor = Cursors.Hand,
                ToolTip = Strings.T("클릭한 뒤 원하는 키 조합을 누르면 변경됩니다.", "Click and press your preferred key combination.")
            };
            _hotkeyBox.MouseLeftButtonUp += delegate { StartHotkeyCapture(); };

            _keycapsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            _hotkeyBox.Child = _keycapsPanel;
            Grid.SetColumn(_hotkeyBox, 0);
            hkRow.Children.Add(_hotkeyBox);

            _changeHotkeyBtn = CreateSecondaryButton(Strings.T("변경", "Change"), 30);
            _changeHotkeyBtn.MinWidth = 54;
            _changeHotkeyBtn.Margin = new Thickness(6, 0, 0, 0);
            _changeHotkeyBtn.Padding = new Thickness(10, 0, 10, 0);
            _changeHotkeyBtn.Click += delegate
            {
                if (_isCapturingHotkey) StopHotkeyCapture(true);
                else StartHotkeyCapture();
            };
            Grid.SetColumn(_changeHotkeyBtn, 1);
            hkRow.Children.Add(_changeHotkeyBtn);

            _resetHotkeyBtn = CreateSecondaryButton(Strings.T("기본값", "Reset"), 30);
            _resetHotkeyBtn.MinWidth = 58;
            _resetHotkeyBtn.Margin = new Thickness(5, 0, 0, 0);
            _resetHotkeyBtn.Padding = new Thickness(9, 0, 9, 0);
            _resetHotkeyBtn.ToolTip = Strings.T("Ctrl + Alt + M 으로 초기화합니다.", "Reset to Ctrl + Alt + M.");
            _resetHotkeyBtn.Click += delegate
            {
                StopHotkeyCapture(false);
                ApplyNewHotkey(NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, 0x4D);
            };
            Grid.SetColumn(_resetHotkeyBtn, 2);
            hkRow.Children.Add(_resetHotkeyBtn);

            hkStack.Children.Add(hkRow);

            _hotkeyNoteText = new TextBlock
            {
                FontSize = 11,
                Foreground = TextSecondary,
                Margin = new Thickness(1, 6, 0, 0),
                Visibility = Visibility.Collapsed,
                TextWrapping = TextWrapping.Wrap
            };
            hkStack.Children.Add(_hotkeyNoteText);

            hotkeyPanel.Child = hkStack;
            body.Children.Add(hotkeyPanel);

            // 4. Settings Section (clean native checkboxes, tooltips for detail)
            body.Children.Add(CreateSectionHeader(Strings.T("설정", "Settings"), 13));

            Border optionsPanel = CreatePanel(new Thickness(12, 10, 12, 10));
            StackPanel optStack = new StackPanel();

            _chkCenter = AddCheckBox(optStack, checkboxTemplate,
                Strings.T("주 모니터 중앙으로 이동", "Center cursor on primary monitor"),
                Strings.T("복구 시 커서를 주 모니터 중앙으로 이동시킵니다.", "Moves the cursor to the center of your primary monitor on recovery."),
                new Thickness(0, 0, 0, 7));
            _chkPing = AddCheckBox(optStack, checkboxTemplate,
                Strings.T("복구 시 커서 위치 표시 (원형 파동)", "Show ripple ping on recovery"),
                Strings.T("복구 직후 커서 주변에 짧은 원형 파동을 띄워 위치를 알려줍니다.", "Displays a short ripple ring around the cursor after recovery."),
                new Thickness(0, 0, 0, 7));
            _chkDeep = AddCheckBox(optStack, checkboxTemplate,
                Strings.T("강력 복구 (하드웨어 커서 재초기화)", "Deep recovery (reset hardware cursor)"),
                Strings.T("그래픽 드라이버 오류로 투명해진 커서 레이어를 다시 초기화합니다.", "Resets the GPU/DWM hardware cursor plane when drivers turn the cursor invisible."),
                new Thickness(0));

            optStack.Children.Add(CreateDivider());

            _chkShake = AddCheckBox(optStack, checkboxTemplate,
                Strings.T("마우스를 빠르게 흔들면 자동 복구", "Shake mouse quickly to recover"),
                Strings.T("단축키가 기억나지 않을 때 마우스를 좌우로 빠르게 흔들어 복구합니다.", "Quickly shake the mouse left and right to trigger cursor recovery."),
                new Thickness(0, 0, 0, 7));
            _chkAutoHidden = AddCheckBox(optStack, checkboxTemplate,
                Strings.T("숨겨진 커서 자동 감지 후 복구", "Auto-recover when hidden cursor moves"),
                Strings.T("커서가 숨겨진 상태로 일정 시간 이상 움직이면 자동으로 복구합니다.", "Automatically recovers if the cursor keeps moving while hidden."),
                new Thickness(0, 0, 0, 7));
            _chkIgnoreFullscreen = AddCheckBox(optStack, checkboxTemplate,
                Strings.T("전체 화면 앱(게임·영상)에서는 자동 복구 안 함", "Pause auto-recovery in fullscreen apps"),
                Strings.T("게임이나 동영상 전체 화면 시청 중 오작동을 방지합니다.", "Prevents accidental triggers during fullscreen games or videos."),
                new Thickness(0));

            optStack.Children.Add(CreateDivider());

            _chkStartup = AddCheckBox(optStack, checkboxTemplate,
                Strings.T("Windows 시작 시 트레이로 자동 실행", "Start minimized to tray with Windows"),
                Strings.T("PC를 켤 때 창을 띄우지 않고 작업 표시줄 트레이에서 대기합니다.", "Starts quietly in the system tray when you sign in to Windows."),
                new Thickness(0));

            HookCheckBoxEvents();

            optionsPanel.Child = optStack;
            body.Children.Add(optionsPanel);

            // 5. Official Blog / Info Section
#if STORE_BUILD
            body.Children.Add(CreateSectionHeader(Strings.T("정보 및 안내", "About & Support"), 13));
#else
            body.Children.Add(CreateSectionHeader(Strings.T("업데이트 및 무료 도구", "Updates & Free Tools"), 13));
#endif
            body.Children.Add(CreateBlogInfoPanel());

            shell.Children.Add(body);

            // 6. Native Footer Action Bar
            Border footerBar = new Border
            {
                Background = FooterBg,
                BorderBrush = BorderLight,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(16, 10, 16, 10)
            };

            Grid footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock hint = new TextBlock
            {
                Text = Strings.T("창을 닫아도 트레이에서 계속 실행됩니다", "Closing keeps FixCursor running in tray"),
                FontSize = 11,
                Foreground = TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(hint, 0);
            footer.Children.Add(hint);

            Button hideBtn = CreateSecondaryButton(Strings.T("트레이로 숨기기", "Hide to Tray"), 28);
            hideBtn.Padding = new Thickness(11, 0, 11, 0);
            hideBtn.Click += delegate
            {
                StopHotkeyCapture(false);
                Hide();
                if (_onMinimizeToTray != null) _onMinimizeToTray();
            };
            Grid.SetColumn(hideBtn, 1);
            footer.Children.Add(hideBtn);

            Button exitBtn = CreateSecondaryButton(Strings.T("종료", "Exit"), 28);
            exitBtn.MinWidth = 58;
            exitBtn.Margin = new Thickness(6, 0, 0, 0);
            exitBtn.Padding = new Thickness(11, 0, 11, 0);
            exitBtn.Click += delegate
            {
                if (_onExitRequested != null) _onExitRequested();
            };
            Grid.SetColumn(exitBtn, 2);
            footer.Children.Add(exitBtn);

            footerBar.Child = footer;
            shell.Children.Add(footerBar);

            ScrollViewer scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = shell
            };
            Content = scroller;
        }

        private UIElement CreateAppIcon()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("FixCursor.app_icon.png"))
                {
                    if (stream != null)
                    {
                        BitmapImage bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.StreamSource = stream;
                        bmp.EndInit();
                        bmp.Freeze();

                        Image img = new Image
                        {
                            Source = bmp,
                            Width = 36,
                            Height = 36,
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                        return img;
                    }
                }
            }
            catch
            {
                // Fallback icon below.
            }

            Border fallback = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(6),
                Background = AccentBlue,
                VerticalAlignment = VerticalAlignment.Center
            };
            fallback.Child = new TextBlock
            {
                Text = "FC",
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            return fallback;
        }

        private Border CreateBlogInfoPanel()
        {
            Border panel = CreatePanel(new Thickness(12, 10, 12, 10));
            StackPanel stack = new StackPanel();

            // Top identity row
            Grid topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brandRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            brandRow.Children.Add(new TextBlock
            {
                Text = "App Craft",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            brandRow.Children.Add(new TextBlock
            {
#if STORE_BUILD
                Text = Strings.T(" · 개발자 공식 블로그 및 사용 안내", " · Official Developer Blog & Guide"),
#else
                Text = Strings.T(" · 설치 없는 무료 Windows 도구 블로그", " · Free Portable Windows Utilities"),
#endif
                FontSize = 11,
                Foreground = TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetColumn(brandRow, 0);
            topRow.Children.Add(brandRow);

#if STORE_BUILD
            TextBlock shareLink = CreateInlineLink(Strings.T("안내 링크 복사", "Copy Guide Link"), delegate
            {
                if (AppLinks.CopyShareMessage())
                {
                    ShowInfoNotice(Strings.T(
                        "FixCursor 사용 안내 주소가 복사되었습니다. 메신저나 문서에 붙여넣어 공유할 수 있습니다.",
                        "Guide link copied to clipboard."));
                }
            });
            shareLink.FontSize = 11;
            shareLink.VerticalAlignment = VerticalAlignment.Center;
            shareLink.ToolTip = Strings.T("FixCursor 공식 안내 주소를 클립보드에 복사합니다.", "Copy the FixCursor guide URL to your clipboard.");
#else
            TextBlock shareLink = CreateInlineLink(Strings.T("추천 링크 복사", "Copy Share Link"), delegate
            {
                if (AppLinks.CopyShareMessage())
                {
                    ShowInfoNotice(Strings.T(
                        "블로그 다운로드 주소가 복사되었습니다. 메신저나 문서에 붙여넣어 공유할 수 있습니다.",
                        "Share link copied to clipboard."));
                }
            });
            shareLink.FontSize = 11;
            shareLink.VerticalAlignment = VerticalAlignment.Center;
            shareLink.ToolTip = Strings.T("FixCursor 블로그 다운로드 주소를 클립보드에 복사합니다.", "Copy the FixCursor download URL to your clipboard.");
#endif
            Grid.SetColumn(shareLink, 1);
            topRow.Children.Add(shareLink);

            stack.Children.Add(topRow);

            // Clear blog action buttons
            Grid btnRow = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

#if STORE_BUILD
            Button guideBtn = CreateSubtleAccentButton(Strings.T("사용 안내 · 문의 (블로그)", "User Guide & Support"), 28);
            guideBtn.ToolTip = Strings.T("공식 블로그에서 FixCursor 상세 사용법과 문의를 확인합니다.", "Open the FixCursor user guide and feedback page.");
            guideBtn.Click += delegate { AppLinks.OpenUrl(AppLinks.StoreGuideFromAppUrl); };
            Grid.SetColumn(guideBtn, 0);
            btnRow.Children.Add(guideBtn);

            Button blogBtn = CreateSecondaryButton(Strings.T("개발자 블로그 (App Craft)", "Developer Blog (App Craft)"), 28);
            blogBtn.FontSize = 11.5;
            blogBtn.Padding = new Thickness(8, 0, 8, 0);
            blogBtn.ToolTip = Strings.T("App Craft 개발자 공식 블로그를 엽니다.", "Visit the App Craft official developer blog.");
            blogBtn.Click += delegate { AppLinks.OpenUrl(AppLinks.StoreBlogFromAppUrl); };
            Grid.SetColumn(blogBtn, 2);
            btnRow.Children.Add(blogBtn);

            stack.Children.Add(btnRow);
#else
            Button updateBtn = CreateSubtleAccentButton(Strings.T("최신 버전 확인 (블로그)", "Check Updates (Blog)"), 28);
            updateBtn.ToolTip = Strings.T("공식 블로그 배포 글에서 최신 버전과 변경 내역을 확인합니다.", "Check for the latest version on the official blog.");
            updateBtn.Click += delegate { AppLinks.OpenUrl(AppLinks.BlogUpdateFromAppUrl); };
            Grid.SetColumn(updateBtn, 0);
            btnRow.Children.Add(updateBtn);

            Button blogBtn = CreateSecondaryButton(Strings.T("다른 무료 앱 둘러보기", "More Free Apps"), 28);
            blogBtn.FontSize = 11.5;
            blogBtn.Padding = new Thickness(8, 0, 8, 0);
            blogBtn.ToolTip = Strings.T("App Craft 공식 블로그에서 다른 무료 유틸리티를 확인합니다.", "Browse more free utilities on the App Craft blog.");
            blogBtn.Click += delegate { AppLinks.OpenUrl(AppLinks.BlogFromAppUrl); };
            Grid.SetColumn(blogBtn, 2);
            btnRow.Children.Add(blogBtn);

            stack.Children.Add(btnRow);

            // Quiet sibling app row
            Border siblingRow = new Border
            {
                Background = InsetBg,
                BorderBrush = new SolidColorBrush(Color.FromRgb(230, 230, 230)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(9, 6, 9, 6),
                Margin = new Thickness(0, 8, 0, 0),
                Cursor = Cursors.Hand,
                ToolTip = Strings.T("블로그에서 K-SecRemover 안내 및 다운로드를 엽니다.", "Open K-SecRemover on the App Craft blog.")
            };
            siblingRow.MouseLeftButtonUp += delegate { AppLinks.OpenUrl(AppLinks.KSecRemoverBlogUrl); };
            siblingRow.MouseEnter += delegate { siblingRow.Background = new SolidColorBrush(Color.FromRgb(242, 246, 251)); };
            siblingRow.MouseLeave += delegate { siblingRow.Background = InsetBg; };

            TextBlock siblingText = new TextBlock
            {
                FontSize = 11.2,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            siblingText.Inlines.Add(new Run(Strings.T("함께 쓰는 도구: ", "Also try: ")) { Foreground = TextSecondary });
            siblingText.Inlines.Add(new Run("K-SecRemover") { Foreground = AccentLink, FontWeight = FontWeights.SemiBold });
            siblingText.Inlines.Add(new Run(Strings.T(" (은행·공공기관 보안 프로그램 정리)", " (Korean security bloatware remover)")) { Foreground = TextSecondary });

            siblingRow.Child = siblingText;
            stack.Children.Add(siblingRow);
#endif

            panel.Child = stack;
            return panel;
        }

        private TextBlock CreateSectionHeader(string text, double topMargin)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextPrimary,
                Margin = new Thickness(1, topMargin, 0, 5)
            };
        }

        private Border CreatePanel(Thickness padding)
        {
            return new Border
            {
                Background = SurfaceBg,
                BorderBrush = BorderLight,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = padding
            };
        }

        private Border CreateDivider()
        {
            return new Border
            {
                Height = 1,
                Background = BorderDivider,
                Margin = new Thickness(0, 8, 0, 8)
            };
        }

        private TextBlock CreateInlineLink(string text, Action onClick)
        {
            TextBlock link = new TextBlock
            {
                Text = text,
                Foreground = AccentLink,
                Cursor = Cursors.Hand
            };
            link.MouseEnter += delegate { link.TextDecorations = TextDecorations.Underline; };
            link.MouseLeave += delegate { link.TextDecorations = null; };
            link.MouseLeftButtonUp += delegate
            {
                if (onClick != null) onClick();
            };
            return link;
        }

        private Button CreatePrimaryButton()
        {
            Button btn = new Button
            {
                Height = 36,
                Cursor = Cursors.Hand,
                ToolTip = Strings.T("사라진 마우스 커서를 즉시 복구합니다.", "Immediately recover a missing or invisible mouse cursor.")
            };

            string templateXaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Border x:Name='bg' Background='#0067C0' BorderBrush='#005A9E' BorderThickness='1' CornerRadius='4'>" +
                "    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='12,0'/>" +
                "  </Border>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='bg' Property='Background' Value='#1874C5'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsPressed' Value='True'>" +
                "      <Setter TargetName='bg' Property='Background' Value='#005BA9'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(templateXaml);

            StackPanel content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            content.Children.Add(new TextBlock
            {
                Text = Strings.T("지금 커서 복구", "Recover Cursor Now"),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            });
            _primaryHotkeyHint = new TextBlock
            {
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromRgb(219, 234, 254)),
                Margin = new Thickness(7, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            content.Children.Add(_primaryHotkeyHint);

            btn.Content = content;
            return btn;
        }

        private Button CreateSecondaryButton(string text, double height)
        {
            Button btn = new Button
            {
                Content = text,
                Height = height,
                Cursor = Cursors.Hand,
                FontSize = 12,
                Foreground = TextPrimary
            };

            string templateXaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Border x:Name='bg' Background='#FBFBFB' BorderBrush='#CCCCCC' BorderThickness='1' CornerRadius='4'>" +
                "    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='{TemplateBinding Padding}'/>" +
                "  </Border>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='bg' Property='Background' Value='#F0F0F0'/>" +
                "      <Setter TargetName='bg' Property='BorderBrush' Value='#B8B8B8'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsPressed' Value='True'>" +
                "      <Setter TargetName='bg' Property='Background' Value='#E5E5E5'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(templateXaml);
            return btn;
        }

        private Button CreateSubtleAccentButton(string text, double height)
        {
            Button btn = new Button
            {
                Content = text,
                Height = height,
                Padding = new Thickness(8, 0, 8, 0),
                Cursor = Cursors.Hand,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = AccentLink
            };

            string templateXaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Border x:Name='bg' Background='#F2F7FC' BorderBrush='#A7CBEB' BorderThickness='1' CornerRadius='4'>" +
                "    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='{TemplateBinding Padding}'/>" +
                "  </Border>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='bg' Property='Background' Value='#E6F0FA'/>" +
                "      <Setter TargetName='bg' Property='BorderBrush' Value='#84B7E4'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsPressed' Value='True'>" +
                "      <Setter TargetName='bg' Property='Background' Value='#D8E8F7'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(templateXaml);
            return btn;
        }

        private ControlTemplate CreateNativeCheckBoxTemplate()
        {
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>" +
                "  <Grid Background='Transparent' Cursor='Hand'>" +
                "    <Grid.ColumnDefinitions>" +
                "      <ColumnDefinition Width='Auto'/>" +
                "      <ColumnDefinition Width='*'/>" +
                "    </Grid.ColumnDefinitions>" +
                "    <Border x:Name='box' Grid.Column='0' Width='16' Height='16' CornerRadius='3' Background='White' BorderBrush='#8A8A8A' BorderThickness='1' VerticalAlignment='Center' SnapsToDevicePixels='True'>" +
                "      <Path x:Name='check' Data='M 0,3.2 L 3,6.2 L 8.5,0' Stroke='White' StrokeThickness='1.75' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' Width='9.5' Height='7.5' Stretch='Uniform' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Collapsed'/>" +
                "    </Border>" +
                "    <ContentPresenter Grid.Column='1' Margin='8,0,0,1' VerticalAlignment='Center' RecognizesAccessKey='True'/>" +
                "  </Grid>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='box' Property='BorderBrush' Value='#4A4A4A'/>" +
                "      <Setter TargetName='box' Property='Background' Value='#F5F5F5'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsChecked' Value='True'>" +
                "      <Setter TargetName='box' Property='Background' Value='#0067C0'/>" +
                "      <Setter TargetName='box' Property='BorderBrush' Value='#0067C0'/>" +
                "      <Setter TargetName='check' Property='Visibility' Value='Visible'/>" +
                "    </Trigger>" +
                "    <MultiTrigger>" +
                "      <MultiTrigger.Conditions>" +
                "        <Condition Property='IsChecked' Value='True'/>" +
                "        <Condition Property='IsMouseOver' Value='True'/>" +
                "      </MultiTrigger.Conditions>" +
                "      <Setter TargetName='box' Property='Background' Value='#1874C5'/>" +
                "      <Setter TargetName='box' Property='BorderBrush' Value='#1874C5'/>" +
                "    </MultiTrigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            return (ControlTemplate)XamlReader.Parse(xaml);
        }

        private CheckBox AddCheckBox(StackPanel container, ControlTemplate template, string label, string tooltip, Thickness margin)
        {
            CheckBox chk = new CheckBox
            {
                Content = label,
                ToolTip = tooltip,
                Template = template,
                FontSize = 12,
                Foreground = TextPrimary,
                Margin = margin,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            container.Children.Add(chk);
            return chk;
        }

        private void HookCheckBoxEvents()
        {
            RoutedEventHandler saveBasic = delegate
            {
                if (_isSyncingUi) return;
                _settings.CenterOnPrimaryMonitor = _chkCenter.IsChecked == true;
                _settings.ShowPingOverlay = _chkPing.IsChecked == true;
                _settings.DeepHardwareReset = _chkDeep.IsChecked == true;
                _settings.ShakeToRecover = _chkShake.IsChecked == true;
                _settings.AutoRecoverWhenHidden = _chkAutoHidden.IsChecked == true;
                _settings.IgnoreFullscreenApps = _chkIgnoreFullscreen.IsChecked == true;
                _settings.Save();
                if (_onSettingsChanged != null) _onSettingsChanged();
            };

            _chkCenter.Checked += saveBasic;
            _chkCenter.Unchecked += saveBasic;
            _chkPing.Checked += saveBasic;
            _chkPing.Unchecked += saveBasic;
            _chkDeep.Checked += saveBasic;
            _chkDeep.Unchecked += saveBasic;
            _chkShake.Checked += saveBasic;
            _chkShake.Unchecked += saveBasic;
            _chkAutoHidden.Checked += saveBasic;
            _chkAutoHidden.Unchecked += saveBasic;
            _chkIgnoreFullscreen.Checked += saveBasic;
            _chkIgnoreFullscreen.Unchecked += saveBasic;

            RoutedEventHandler startupHandler = delegate
            {
                if (_isSyncingUi) return;
                bool want = _chkStartup.IsChecked == true;
                StartupToggleStatus status = AppSettings.SetRunAtStartupDetailed(want);
                if (status != StartupToggleStatus.Succeeded)
                {
                    _isSyncingUi = true;
                    try { _chkStartup.IsChecked = AppSettings.IsRunAtStartupEnabled(); }
                    finally { _isSyncingUi = false; }

                    if (status == StartupToggleStatus.DisabledByUser)
                    {
                        ShowInfoNotice(Strings.T(
                            "Windows 설정(앱 > 시작 프로그램)에서 FixCursor가 꺼져 있습니다. Windows 설정에서 다시 켜 주세요.",
                            "FixCursor is disabled in Windows Settings (Apps > Startup). Please re-enable it there."));
                    }
                    else if (status == StartupToggleStatus.DisabledByPolicy)
                    {
                        ShowInfoNotice(Strings.T(
                            "시스템 정책에 의해 시작 프로그램 등록이 제한되어 있습니다.",
                            "Startup registration is restricted by system policy."));
                    }
                    else if (status == StartupToggleStatus.NotPackaged)
                    {
                        ShowInfoNotice(Strings.T(
                            "Microsoft Store 패키지 설치 환경에서 자동 실행 설정이 활성화됩니다.",
                            "Startup task is available when installed from Microsoft Store."));
                    }
                }
                if (_onSettingsChanged != null) _onSettingsChanged();
            };
            _chkStartup.Checked += startupHandler;
            _chkStartup.Unchecked += startupHandler;
        }

        private void SyncFromSettings()
        {
            _isSyncingUi = true;
            try
            {
                _chkCenter.IsChecked = _settings.CenterOnPrimaryMonitor;
                _chkPing.IsChecked = _settings.ShowPingOverlay;
                _chkDeep.IsChecked = _settings.DeepHardwareReset;
                _chkShake.IsChecked = _settings.ShakeToRecover;
                _chkAutoHidden.IsChecked = _settings.AutoRecoverWhenHidden;
                _chkIgnoreFullscreen.IsChecked = _settings.IgnoreFullscreenApps;
                _chkStartup.IsChecked = AppSettings.IsRunAtStartupEnabled();
            }
            finally
            {
                _isSyncingUi = false;
            }
            RenderHotkeyDisplay();
            UpdateMilestoneBannerVisibility();
            UpdateLiveCursorIndicator();
        }

        private void RenderHotkeyDisplay()
        {
            string formatted = AppSettings.FormatHotkey(_settings.HotkeyModifiers, _settings.HotkeyVk);
            _primaryHotkeyHint.Text = "(" + formatted + ")";

            _keycapsPanel.Children.Clear();
            List<string> tokens = AppSettings.GetHotkeyTokens(_settings.HotkeyModifiers, _settings.HotkeyVk);
            for (int i = 0; i < tokens.Count; i++)
            {
                if (i > 0)
                {
                    _keycapsPanel.Children.Add(new TextBlock
                    {
                        Text = "+",
                        FontSize = 11.5,
                        Foreground = TextSecondary,
                        Margin = new Thickness(5, 0, 5, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }

                Border cap = new Border
                {
                    Background = SurfaceBg,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(200, 200, 200)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(6, 1, 6, 2),
                    VerticalAlignment = VerticalAlignment.Center
                };
                cap.Child = new TextBlock
                {
                    Text = tokens[i],
                    FontSize = 11.5,
                    FontWeight = FontWeights.Medium,
                    Foreground = TextPrimary
                };
                _keycapsPanel.Children.Add(cap);
            }
        }

        private void StartHotkeyCapture()
        {
            _isCapturingHotkey = true;
            _changeHotkeyBtn.Content = Strings.T("취소", "Cancel");
            _hotkeyBox.Background = new SolidColorBrush(Color.FromRgb(240, 246, 252));
            _hotkeyBox.BorderBrush = AccentBlue;
            _keycapsPanel.Children.Clear();
            _keycapsPanel.Children.Add(new TextBlock
            {
                Text = Strings.T("키 조합을 누르세요 (Esc 취소)", "Press key combination (Esc to cancel)"),
                FontSize = 11.5,
                Foreground = AccentLink,
                VerticalAlignment = VerticalAlignment.Center
            });
            _hotkeyNoteText.Text = Strings.T("예: Ctrl+Alt+M, Ctrl+Shift+C, Alt+Q, F9 등", "e.g. Ctrl+Alt+M, Ctrl+Shift+C, Alt+Q, F9");
            _hotkeyNoteText.Foreground = TextSecondary;
            _hotkeyNoteText.Visibility = Visibility.Visible;
            Keyboard.Focus(this);
        }

        private void StopHotkeyCapture(bool clearNote)
        {
            _isCapturingHotkey = false;
            _changeHotkeyBtn.Content = Strings.T("변경", "Change");
            _hotkeyBox.Background = new SolidColorBrush(Color.FromRgb(250, 250, 250));
            _hotkeyBox.BorderBrush = BorderInput;
            RenderHotkeyDisplay();
            if (clearNote)
            {
                _hotkeyNoteText.Visibility = Visibility.Collapsed;
            }
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!_isCapturingHotkey) return;

            e.Handled = true;
            Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;

            if (key == Key.Escape)
            {
                StopHotkeyCapture(true);
                return;
            }

            if (key == Key.LeftCtrl || key == Key.RightCtrl ||
                key == Key.LeftAlt || key == Key.RightAlt ||
                key == Key.LeftShift || key == Key.RightShift ||
                key == Key.LWin || key == Key.RWin)
            {
                return;
            }

            ModifierKeys mods = Keyboard.Modifiers;
            uint winMods = 0;
            if ((mods & ModifierKeys.Control) != 0) winMods |= NativeMethods.MOD_CONTROL;
            if ((mods & ModifierKeys.Alt) != 0) winMods |= NativeMethods.MOD_ALT;
            if ((mods & ModifierKeys.Shift) != 0) winMods |= NativeMethods.MOD_SHIFT;
            if ((mods & ModifierKeys.Windows) != 0) winMods |= NativeMethods.MOD_WIN;

            int vkInt = KeyInterop.VirtualKeyFromKey(key);
            if (vkInt <= 0) return;
            uint vk = (uint)vkInt;

            bool isFunctionKey = (vk >= 0x70 && vk <= 0x87);
            if (winMods == 0 && !isFunctionKey)
            {
                _hotkeyNoteText.Text = Strings.T(
                    "일반 키는 Ctrl, Alt, Shift 중 하나 이상과 함께 눌러 주세요. (F1~F12는 단독 사용 가능)",
                    "Use Ctrl, Alt, or Shift with regular keys (F1-F12 can be used alone).");
                _hotkeyNoteText.Foreground = StatusAmber;
                _hotkeyNoteText.Visibility = Visibility.Visible;
                return;
            }

            ApplyNewHotkey(winMods, vk);
        }

        private void ApplyNewHotkey(uint mods, uint vk)
        {
            uint prevMods = _settings.HotkeyModifiers;
            uint prevVk = _settings.HotkeyVk;

            bool ok = _onHotkeyChanged != null && _onHotkeyChanged(mods, vk);
            if (ok)
            {
                _settings.HotkeyModifiers = mods;
                _settings.HotkeyVk = vk;
                _settings.Save();
                StopHotkeyCapture(false);
                UpdateHotkeyStatus(true);
                _hotkeyNoteText.Text = string.Format(
                    Strings.T("단축키가 {0} 으로 변경되었습니다.", "Hotkey updated to {0}."),
                    AppSettings.FormatHotkey(mods, vk));
                _hotkeyNoteText.Foreground = StatusGreen;
                _hotkeyNoteText.Visibility = Visibility.Visible;
            }
            else
            {
                bool restored = _onHotkeyChanged != null && _onHotkeyChanged(prevMods, prevVk);
                StopHotkeyCapture(false);
                UpdateHotkeyStatus(restored);
                _hotkeyNoteText.Text = string.Format(
                    Strings.T("{0} 은(는) 다른 프로그램에서 사용 중입니다. 다른 조합을 선택해 주세요.", "{0} is already in use by another app. Try a different shortcut."),
                    AppSettings.FormatHotkey(mods, vk));
                _hotkeyNoteText.Foreground = StatusAmber;
                _hotkeyNoteText.Visibility = Visibility.Visible;
            }
        }

        private void UpdateLiveCursorIndicator()
        {
            CursorStatusInfo info = CursorRecoveryEngine.GetCursorStatus();
            if (info.IsShowing)
            {
                _liveCursorDot.Fill = StatusGreen;
                _liveCursorStateText.Text = Strings.T("커서 상태: 정상", "Cursor: Visible");
            }
            else if (info.IsSuppressed)
            {
                _liveCursorDot.Fill = TextMuted;
                _liveCursorStateText.Text = Strings.T("커서 상태: 터치/펜 대기", "Cursor: Touch/Pen standby");
            }
            else
            {
                _liveCursorDot.Fill = StatusAmber;
                _liveCursorStateText.Text = Strings.T("커서 상태: 숨겨짐 감지", "Cursor: Hidden detected");
            }
            _liveCursorCoordText.Text = string.Format(Strings.T("좌표 ({0}, {1})", "Pos ({0}, {1})"), info.X, info.Y);
        }
    }
}
