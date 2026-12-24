using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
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
        private Border _statusBadgeBorder;
        private Ellipse _statusBadgeDot;
        private TextBlock _statusBadgeText;

        private TextBlock _heroHotkeyHintText;
        private Ellipse _liveCursorDot;
        private TextBlock _liveCursorText;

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

        private static readonly FontFamily UiFont = new FontFamily("Malgun Gothic, Segoe UI, sans-serif");
        private static readonly Brush PageBg = new SolidColorBrush(Color.FromRgb(244, 246, 250));
        private static readonly Brush CardBg = Brushes.White;
        private static readonly Brush CardBorder = new SolidColorBrush(Color.FromRgb(226, 232, 240));
        private static readonly Brush TextPrimary = new SolidColorBrush(Color.FromRgb(15, 23, 42));
        private static readonly Brush TextSecondary = new SolidColorBrush(Color.FromRgb(100, 116, 139));
        private static readonly Brush AccentBlue = new SolidColorBrush(Color.FromRgb(37, 99, 235));
        private static readonly Brush AccentCyan = new SolidColorBrush(Color.FromRgb(6, 182, 212));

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

            Title = "FixCursor — 마우스 커서 살리기";
            Width = 468;
            SizeToContent = SizeToContent.Height;
            MaxHeight = Math.Max(540, SystemParameters.WorkArea.Height - 24);
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = PageBg;
            FontFamily = UiFont;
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
            UpdateHotkeyStatusBadge(initialHotkeyRegistered);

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
            string centerNote = result.MovedToCenter ? "화면 중앙 이동" : "현재 위치 복구";
            _feedbackText.Text = string.Format(
                "✓ 커서 복구 완료 ({0} · {1} · {2}) · 누적 {3}회",
                result.Reason,
                centerNote,
                timeStr,
                _settings.TotalRecoveries);
            _feedbackBanner.Background = new SolidColorBrush(Color.FromRgb(236, 253, 245));
            _feedbackBanner.BorderBrush = new SolidColorBrush(Color.FromRgb(167, 243, 208));
            _feedbackText.Foreground = new SolidColorBrush(Color.FromRgb(6, 95, 70));
            _feedbackBanner.Visibility = Visibility.Visible;
            UpdateMilestoneBannerVisibility();
            UpdateLiveCursorIndicator();
        }

        private void ShowInfoToast(string message)
        {
            _feedbackText.Text = message;
            _feedbackBanner.Background = new SolidColorBrush(Color.FromRgb(239, 246, 255));
            _feedbackBanner.BorderBrush = new SolidColorBrush(Color.FromRgb(191, 219, 254));
            _feedbackText.Foreground = new SolidColorBrush(Color.FromRgb(30, 64, 175));
            _feedbackBanner.Visibility = Visibility.Visible;
        }

        private void UpdateMilestoneBannerVisibility()
        {
            if (_milestoneBanner == null) return;
            bool shouldShow = !_settings.PromoDismissed && _settings.TotalRecoveries >= 3;
            _milestoneBanner.Visibility = shouldShow ? Visibility.Visible : Visibility.Collapsed;
        }

        public void UpdateHotkeyStatusBadge(bool registered)
        {
            if (registered)
            {
                _statusBadgeBorder.Background = new SolidColorBrush(Color.FromRgb(236, 253, 245));
                _statusBadgeBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(167, 243, 208));
                _statusBadgeDot.Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129));
                _statusBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(6, 95, 70));
                _statusBadgeText.Text = "대기 중";
            }
            else
            {
                _statusBadgeBorder.Background = new SolidColorBrush(Color.FromRgb(255, 251, 235));
                _statusBadgeBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(253, 230, 138));
                _statusBadgeDot.Fill = new SolidColorBrush(Color.FromRgb(245, 158, 11));
                _statusBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(146, 64, 14));
                _statusBadgeText.Text = "단축키 충돌";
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
            ControlTemplate toggleTemplate = CreateToggleSwitchTemplate();

            StackPanel root = new StackPanel();
            root.Margin = new Thickness(18, 16, 18, 16);

            // 1. Header
            Grid header = new Grid();
            header.Margin = new Thickness(0, 0, 0, 14);
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            UIElement logoBadge = CreateLogoBadge();
            Grid.SetColumn(logoBadge, 0);
            header.Children.Add(logoBadge);

            StackPanel titleStack = new StackPanel();
            titleStack.VerticalAlignment = VerticalAlignment.Center;
            titleStack.Margin = new Thickness(12, 0, 0, 0);

            TextBlock titleText = new TextBlock();
            titleText.Text = "FixCursor";
            titleText.FontSize = 19;
            titleText.FontWeight = FontWeights.Bold;
            titleText.Foreground = TextPrimary;

            TextBlock subtitleText = new TextBlock();
            subtitleText.Text = "사라진 마우스 커서를 한 번에 되살리는 도구";
            subtitleText.FontSize = 12;
            subtitleText.Foreground = TextSecondary;
            subtitleText.Margin = new Thickness(0, 2, 0, 0);

            titleStack.Children.Add(titleText);
            titleStack.Children.Add(subtitleText);
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);

            _statusBadgeBorder = new Border();
            _statusBadgeBorder.CornerRadius = new CornerRadius(12);
            _statusBadgeBorder.BorderThickness = new Thickness(1);
            _statusBadgeBorder.Padding = new Thickness(10, 5, 11, 5);
            _statusBadgeBorder.VerticalAlignment = VerticalAlignment.Center;

            StackPanel badgeContent = new StackPanel { Orientation = Orientation.Horizontal };
            _statusBadgeDot = new Ellipse { Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            _statusBadgeText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            badgeContent.Children.Add(_statusBadgeDot);
            badgeContent.Children.Add(_statusBadgeText);
            _statusBadgeBorder.Child = badgeContent;
            Grid.SetColumn(_statusBadgeBorder, 2);
            header.Children.Add(_statusBadgeBorder);

            root.Children.Add(header);

            // 2. Hero Action Card
            Border heroCard = CreateCard();
            StackPanel heroPanel = new StackPanel();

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
                    RecoveryResult res = _onRecoverRequested("복구 버튼 클릭");
                    ShowRecoveryResult(res);
                }
            };
            actionRow.Children.Add(recoverBtn);

            Button pingBtn = CreateSecondaryButton("위치 핑", 48);
            pingBtn.ToolTip = "현재 커서 위치에 원형 파동 효과를 표시합니다";
            pingBtn.Padding = new Thickness(14, 0, 14, 0);
            Grid.SetColumn(pingBtn, 2);
            pingBtn.Click += delegate
            {
                if (_onPingOnlyRequested != null) _onPingOnlyRequested();
            };
            actionRow.Children.Add(pingBtn);

            heroPanel.Children.Add(actionRow);

            // Live cursor bar
            Border liveBar = new Border();
            liveBar.Background = new SolidColorBrush(Color.FromRgb(248, 250, 252));
            liveBar.BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240));
            liveBar.BorderThickness = new Thickness(1);
            liveBar.CornerRadius = new CornerRadius(8);
            liveBar.Padding = new Thickness(11, 7, 11, 7);
            liveBar.Margin = new Thickness(0, 10, 0, 0);

            StackPanel liveStack = new StackPanel { Orientation = Orientation.Horizontal };
            _liveCursorDot = new Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            _liveCursorText = new TextBlock { FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(51, 65, 85)), VerticalAlignment = VerticalAlignment.Center };
            liveStack.Children.Add(_liveCursorDot);
            liveStack.Children.Add(_liveCursorText);
            liveBar.Child = liveStack;
            heroPanel.Children.Add(liveBar);

            // Recovery feedback banner
            _feedbackBanner = new Border();
            _feedbackBanner.CornerRadius = new CornerRadius(8);
            _feedbackBanner.BorderThickness = new Thickness(1);
            _feedbackBanner.Padding = new Thickness(11, 7, 11, 7);
            _feedbackBanner.Margin = new Thickness(0, 8, 0, 0);
            _feedbackBanner.Visibility = Visibility.Collapsed;
            _feedbackText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.Medium, TextWrapping = TextWrapping.Wrap };
            _feedbackBanner.Child = _feedbackText;
            heroPanel.Children.Add(_feedbackBanner);

            // Milestone thank-you promo banner (shown gently after 3+ recoveries, dismissible)
            _milestoneBanner = new Border();
            _milestoneBanner.Background = new SolidColorBrush(Color.FromRgb(238, 242, 255));
            _milestoneBanner.BorderBrush = new SolidColorBrush(Color.FromRgb(199, 210, 254));
            _milestoneBanner.BorderThickness = new Thickness(1);
            _milestoneBanner.CornerRadius = new CornerRadius(8);
            _milestoneBanner.Padding = new Thickness(10, 6, 8, 6);
            _milestoneBanner.Margin = new Thickness(0, 8, 0, 0);
            _milestoneBanner.Visibility = Visibility.Collapsed;

            Grid msGrid = new Grid();
            msGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            msGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock msText = new TextBlock
            {
                Text = "★ 도움이 되셨나요? App Craft 블로그에서 다른 무료 앱도 구경해 보세요 →",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(49, 46, 129)),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            msText.MouseLeftButtonUp += delegate { AppLinks.OpenUrl(AppLinks.BlogFromMilestoneUrl); };
            Grid.SetColumn(msText, 0);
            msGrid.Children.Add(msText);

            TextBlock msClose = new TextBlock
            {
                Text = "✕",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(99, 102, 241)),
                Cursor = Cursors.Hand,
                Margin = new Thickness(8, 0, 2, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "다시 표시하지 않기"
            };
            msClose.MouseLeftButtonUp += delegate
            {
                _settings.PromoDismissed = true;
                _settings.Save();
                _milestoneBanner.Visibility = Visibility.Collapsed;
            };
            Grid.SetColumn(msClose, 1);
            msGrid.Children.Add(msClose);
            _milestoneBanner.Child = msGrid;
            heroPanel.Children.Add(_milestoneBanner);

            heroCard.Child = heroPanel;
            root.Children.Add(heroCard);

            // 3. Hotkey Card
            Border hotkeyCard = CreateCard();
            hotkeyCard.Margin = new Thickness(0, 10, 0, 0);
            StackPanel hkPanel = new StackPanel();

            TextBlock hkTitle = new TextBlock { Text = "전역 복구 단축키", FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = TextPrimary };
            TextBlock hkDesc = new TextBlock { Text = "어떤 프로그램 화면에서든 누르면 즉시 커서를 복구합니다", FontSize = 11.5, Foreground = TextSecondary, Margin = new Thickness(0, 2, 0, 10) };
            hkPanel.Children.Add(hkTitle);
            hkPanel.Children.Add(hkDesc);

            Grid hkRow = new Grid();
            hkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _hotkeyBox = new Border();
            _hotkeyBox.Background = new SolidColorBrush(Color.FromRgb(248, 250, 252));
            _hotkeyBox.BorderBrush = CardBorder;
            _hotkeyBox.BorderThickness = new Thickness(1.2);
            _hotkeyBox.CornerRadius = new CornerRadius(9);
            _hotkeyBox.Padding = new Thickness(10, 6, 10, 6);
            _hotkeyBox.MinHeight = 36;
            _hotkeyBox.VerticalAlignment = VerticalAlignment.Center;
            _hotkeyBox.Cursor = Cursors.Hand;
            _hotkeyBox.MouseLeftButtonUp += delegate { StartHotkeyCapture(); };

            _keycapsPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _hotkeyBox.Child = _keycapsPanel;
            Grid.SetColumn(_hotkeyBox, 0);
            hkRow.Children.Add(_hotkeyBox);

            _changeHotkeyBtn = CreateSecondaryButton("변경", 36);
            _changeHotkeyBtn.Margin = new Thickness(8, 0, 0, 0);
            _changeHotkeyBtn.Padding = new Thickness(12, 0, 12, 0);
            _changeHotkeyBtn.Click += delegate
            {
                if (_isCapturingHotkey) StopHotkeyCapture(true);
                else StartHotkeyCapture();
            };
            Grid.SetColumn(_changeHotkeyBtn, 1);
            hkRow.Children.Add(_changeHotkeyBtn);

            _resetHotkeyBtn = CreateSecondaryButton("기본값", 36);
            _resetHotkeyBtn.Margin = new Thickness(6, 0, 0, 0);
            _resetHotkeyBtn.Padding = new Thickness(10, 0, 10, 0);
            _resetHotkeyBtn.ToolTip = "Ctrl + Alt + M 으로 초기화";
            _resetHotkeyBtn.Click += delegate
            {
                StopHotkeyCapture(false);
                ApplyNewHotkey(NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, 0x4D);
            };
            Grid.SetColumn(_resetHotkeyBtn, 2);
            hkRow.Children.Add(_resetHotkeyBtn);

            hkPanel.Children.Add(hkRow);

            _hotkeyNoteText = new TextBlock
            {
                FontSize = 11,
                Foreground = TextSecondary,
                Margin = new Thickness(2, 6, 0, 0),
                Visibility = Visibility.Collapsed,
                TextWrapping = TextWrapping.Wrap
            };
            hkPanel.Children.Add(_hotkeyNoteText);

            hotkeyCard.Child = hkPanel;
            root.Children.Add(hotkeyCard);

            // 4. Options Card
            Border optionsCard = CreateCard();
            optionsCard.Margin = new Thickness(0, 10, 0, 0);
            StackPanel optPanel = new StackPanel();

            TextBlock optHeader = new TextBlock
            {
                Text = "복구 및 편의 설정",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextPrimary,
                Margin = new Thickness(0, 0, 0, 8)
            };
            optPanel.Children.Add(optHeader);

            _chkCenter = AddToggleRow(optPanel, toggleTemplate, "주 모니터 중앙으로 이동", "복구 시 커서를 주 모니터 정중앙으로 불러옵니다", false);
            _chkPing = AddToggleRow(optPanel, toggleTemplate, "복구 시 위치 핑 효과", "커서 주변에 원형 파동을 띄워 한눈에 찾게 합니다", true);
            _chkDeep = AddToggleRow(optPanel, toggleTemplate, "강력 복구 (하드웨어 커서 재초기화)", "드라이버 오류로 투명해진 커서까지 강제로 새로고침합니다", true);
            _chkShake = AddToggleRow(optPanel, toggleTemplate, "마우스 흔들어서 자동 복구", "마우스를 좌우로 빠르게 흔들면 자동으로 되살립니다", true);
            _chkAutoHidden = AddToggleRow(optPanel, toggleTemplate, "숨겨진 커서 자동 감지 복구", "커서가 숨겨진 채로 계속 움직이면 자동으로 복구합니다", true);
            _chkIgnoreFullscreen = AddToggleRow(optPanel, toggleTemplate, "전체 화면 앱(게임·영상) 자동 복구 제외", "게임이나 전체 화면 동영상 시청 중 오작동을 방지합니다", true);
            _chkStartup = AddToggleRow(optPanel, toggleTemplate, "Windows 시작 시 트레이로 자동 실행", "PC를 켤 때 작업 표시줄 트레이에서 조용히 대기합니다", true);

            HookToggleEvents();

            optionsCard.Child = optPanel;
            root.Children.Add(optionsCard);

            // 5. App Craft Hub Card (Blog, Update/GitHub, Share, Cross-Promotion)
            Border hubCard = CreateAppCraftHubCard();
            hubCard.Margin = new Thickness(0, 10, 0, 0);
            root.Children.Add(hubCard);

            // 6. Footer
            Grid footer = new Grid();
            footer.Margin = new Thickness(2, 12, 2, 0);
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock hint = new TextBlock
            {
                Text = "창을 닫아도 트레이에서 계속 작동합니다",
                FontSize = 11.5,
                Foreground = TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(hint, 0);
            footer.Children.Add(hint);

            Button hideBtn = CreateSecondaryButton("트레이로 숨기기", 32);
            hideBtn.Padding = new Thickness(12, 0, 12, 0);
            hideBtn.Click += delegate
            {
                StopHotkeyCapture(false);
                Hide();
                if (_onMinimizeToTray != null) _onMinimizeToTray();
            };
            Grid.SetColumn(hideBtn, 1);
            footer.Children.Add(hideBtn);

            Button exitBtn = CreateDangerGhostButton("완전 종료", 32);
            exitBtn.Margin = new Thickness(6, 0, 0, 0);
            exitBtn.Click += delegate
            {
                if (_onExitRequested != null) _onExitRequested();
            };
            Grid.SetColumn(exitBtn, 2);
            footer.Children.Add(exitBtn);

            root.Children.Add(footer);

            ScrollViewer scroller = new ScrollViewer();
            scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroller.Content = root;
            Content = scroller;
        }

        private UIElement CreateLogoBadge()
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

                        Image img = new Image();
                        img.Source = bmp;
                        img.Width = 44;
                        img.Height = 44;
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                        return img;
                    }
                }
            }
            catch
            {
                // Fallback to vector badge below.
            }

            Border b = new Border();
            b.Width = 42;
            b.Height = 42;
            b.CornerRadius = new CornerRadius(12);
            b.Background = new LinearGradientBrush(
                Color.FromRgb(37, 99, 235),
                Color.FromRgb(6, 182, 212),
                new Point(0, 0),
                new Point(1, 1));

            Canvas c = new Canvas { Width = 42, Height = 42 };

            Ellipse ring = new Ellipse
            {
                Width = 16,
                Height = 16,
                Stroke = new SolidColorBrush(Color.FromArgb(165, 255, 255, 255)),
                StrokeThickness = 1.6
            };
            Canvas.SetLeft(ring, 5);
            Canvas.SetTop(ring, 4);
            c.Children.Add(ring);

            Polygon arrow = new Polygon();
            arrow.Fill = Brushes.White;
            arrow.Points = new PointCollection(new[]
            {
                new Point(13, 10),
                new Point(13, 31),
                new Point(19, 26),
                new Point(23.5, 34),
                new Point(27.5, 31.8),
                new Point(23, 24),
                new Point(30, 23.5)
            });
            c.Children.Add(arrow);

            b.Child = c;
            return b;
        }

        private Border CreateAppCraftHubCard()
        {
            Border card = CreateCard();
            card.Padding = new Thickness(14, 11, 14, 11);

            StackPanel sp = new StackPanel();

            // Header row
            Grid topRow = new Grid();
            topRow.Margin = new Thickness(0, 0, 0, 8);
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock hubTitle = new TextBlock
            {
                Text = "App Craft · 무료 도구 & 업데이트",
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(hubTitle, 0);
            topRow.Children.Add(hubTitle);

            TextBlock versionLink = new TextBlock
            {
                Text = "GitHub · " + AppLinks.AppVersion + " ↗",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = AccentBlue,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "FixCursor GitHub 저장소 열기"
            };
            versionLink.MouseLeftButtonUp += delegate { AppLinks.OpenUrl(AppLinks.GitHubRepoUrl); };
            Grid.SetColumn(versionLink, 1);
            topRow.Children.Add(versionLink);
            sp.Children.Add(topRow);

            // 3 compact action buttons
            Grid btnGrid = new Grid();
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button blogBtn = CreateAccentSoftButton("블로그 바로가기", 32);
            blogBtn.ToolTip = "App Craft 개발자 블로그에서 더 많은 무료 앱 보기";
            blogBtn.Click += delegate { AppLinks.OpenUrl(AppLinks.BlogFromAppUrl); };
            Grid.SetColumn(blogBtn, 0);
            btnGrid.Children.Add(blogBtn);

            Button updateBtn = CreateSecondaryButton("최신 버전 확인", 32);
            updateBtn.Padding = new Thickness(6, 0, 6, 0);
            updateBtn.FontSize = 11.5;
            updateBtn.ToolTip = "GitHub Releases에서 최신 버전을 확인합니다";
            updateBtn.Click += delegate { AppLinks.OpenUrl(AppLinks.GitHubReleasesUrl); };
            Grid.SetColumn(updateBtn, 2);
            btnGrid.Children.Add(updateBtn);

            Button shareBtn = CreateSecondaryButton("추천 링크 복사", 32);
            shareBtn.Padding = new Thickness(6, 0, 6, 0);
            shareBtn.FontSize = 11.5;
            shareBtn.ToolTip = "지인에게 FixCursor와 블로그를 추천할 메시지를 복사합니다";
            shareBtn.Click += delegate
            {
                if (AppLinks.CopyShareMessage())
                {
                    ShowInfoToast("✓ 추천 메시지와 블로그 주소가 복사되었습니다! 카톡·커뮤니티에 붙여넣어 공유해 보세요.");
                }
            };
            Grid.SetColumn(shareBtn, 4);
            btnGrid.Children.Add(shareBtn);

            sp.Children.Add(btnGrid);

            // Cross-promotion strip for sibling App Craft tool
            Border promoStrip = new Border();
            promoStrip.Background = new SolidColorBrush(Color.FromRgb(248, 250, 252));
            promoStrip.BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240));
            promoStrip.BorderThickness = new Thickness(1);
            promoStrip.CornerRadius = new CornerRadius(8);
            promoStrip.Padding = new Thickness(10, 6, 10, 6);
            promoStrip.Margin = new Thickness(0, 8, 0, 0);
            promoStrip.Cursor = Cursors.Hand;
            promoStrip.ToolTip = "블로그에서 K-SecRemover 자세히 보기";
            promoStrip.MouseLeftButtonUp += delegate { AppLinks.OpenUrl(AppLinks.KSecRemoverBlogUrl); };

            Grid promoGrid = new Grid();
            promoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            promoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            promoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border tag = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(219, 234, 254)),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 1.5, 6, 1.5),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            tag.Child = new TextBlock
            {
                Text = "함께 추천",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = AccentBlue
            };
            Grid.SetColumn(tag, 0);
            promoGrid.Children.Add(tag);

            TextBlock promoText = new TextBlock
            {
                Text = "K-SecRemover — 은행·공공기관 보안 프로그램 정리기",
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(promoText, 1);
            promoGrid.Children.Add(promoText);

            TextBlock arrowText = new TextBlock
            {
                Text = "↗",
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Foreground = AccentBlue,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(arrowText, 2);
            promoGrid.Children.Add(arrowText);

            promoStrip.Child = promoGrid;
            sp.Children.Add(promoStrip);

            card.Child = sp;
            return card;
        }

        private Button CreateAccentSoftButton(string text, double height)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.Height = height;
            btn.Padding = new Thickness(6, 0, 6, 0);
            btn.Cursor = Cursors.Hand;
            btn.FontSize = 11.5;
            btn.FontWeight = FontWeights.Bold;
            btn.Foreground = new SolidColorBrush(Color.FromRgb(29, 78, 216));

            string templateXaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Border x:Name='bg' Background='#EFF6FF' BorderBrush='#BFDBFE' BorderThickness='1' CornerRadius='9'>" +
                "    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='{TemplateBinding Padding}'/>" +
                "  </Border>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='bg' Property='Background' Value='#DBEAFE'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsPressed' Value='True'>" +
                "      <Setter TargetName='bg' Property='Background' Value='#BFDBFE'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(templateXaml);
            return btn;
        }

        private Border CreateCard()
        {
            Border card = new Border();
            card.Background = CardBg;
            card.BorderBrush = CardBorder;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(14);
            card.Padding = new Thickness(15, 13, 15, 13);
            card.Effect = new DropShadowEffect
            {
                Color = Color.FromRgb(15, 23, 42),
                Direction = 270,
                ShadowDepth = 2,
                BlurRadius = 10,
                Opacity = 0.05
            };
            return card;
        }

        private Button CreatePrimaryButton()
        {
            Button btn = new Button();
            btn.Height = 48;
            btn.Cursor = Cursors.Hand;
            btn.BorderThickness = new Thickness(0);

            string templateXaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Border x:Name='bg' CornerRadius='10'>" +
                "    <Border.Background>" +
                "      <LinearGradientBrush StartPoint='0,0' EndPoint='1,0'>" +
                "        <GradientStop Color='#2563EB' Offset='0'/>" +
                "        <GradientStop Color='#0284C7' Offset='1'/>" +
                "      </LinearGradientBrush>" +
                "    </Border.Background>" +
                "    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='14,0'/>" +
                "  </Border>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='bg' Property='Opacity' Value='0.93'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsPressed' Value='True'>" +
                "      <Setter TargetName='bg' Property='Opacity' Value='0.84'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(templateXaml);

            StackPanel content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            TextBlock label = new TextBlock
            {
                Text = "지금 커서 되살리기",
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            };
            content.Children.Add(label);

            Border shortcutPill = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(48, 255, 255, 255)),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _heroHotkeyHintText = new TextBlock
            {
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            };
            shortcutPill.Child = _heroHotkeyHintText;
            content.Children.Add(shortcutPill);

            btn.Content = content;
            return btn;
        }

        private Button CreateSecondaryButton(string text, double height)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.Height = height;
            btn.Cursor = Cursors.Hand;
            btn.FontSize = 12;
            btn.FontWeight = FontWeights.SemiBold;
            btn.Foreground = new SolidColorBrush(Color.FromRgb(51, 65, 85));

            string templateXaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Border x:Name='bg' Background='#F1F5F9' BorderBrush='#CBD5E1' BorderThickness='1' CornerRadius='9'>" +
                "    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='{TemplateBinding Padding}'/>" +
                "  </Border>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='bg' Property='Background' Value='#E2E8F0'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsPressed' Value='True'>" +
                "      <Setter TargetName='bg' Property='Background' Value='#CBD5E1'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(templateXaml);
            return btn;
        }

        private Button CreateDangerGhostButton(string text, double height)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.Height = height;
            btn.Padding = new Thickness(11, 0, 11, 0);
            btn.Cursor = Cursors.Hand;
            btn.FontSize = 12;
            btn.FontWeight = FontWeights.SemiBold;
            btn.Foreground = new SolidColorBrush(Color.FromRgb(220, 38, 38));

            string templateXaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Border x:Name='bg' Background='#FEF2F2' BorderBrush='#FECACA' BorderThickness='1' CornerRadius='9'>" +
                "    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='{TemplateBinding Padding}'/>" +
                "  </Border>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='bg' Property='Background' Value='#FEE2E2'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsPressed' Value='True'>" +
                "      <Setter TargetName='bg' Property='Background' Value='#FECACA'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(templateXaml);
            return btn;
        }

        private ControlTemplate CreateToggleSwitchTemplate()
        {
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>" +
                "  <Border x:Name='track' Width='42' Height='24' CornerRadius='12' Background='#CBD5E1' SnapsToDevicePixels='True' Cursor='Hand'>" +
                "    <Ellipse x:Name='thumb' Width='18' Height='18' Fill='White' HorizontalAlignment='Left' VerticalAlignment='Center' Margin='3,0,0,0'>" +
                "      <Ellipse.Effect>" +
                "        <DropShadowEffect ShadowDepth='1' BlurRadius='3' Opacity='0.22' Direction='270'/>" +
                "      </Ellipse.Effect>" +
                "    </Ellipse>" +
                "  </Border>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsChecked' Value='True'>" +
                "      <Setter TargetName='track' Property='Background' Value='#2563EB'/>" +
                "      <Setter TargetName='thumb' Property='HorizontalAlignment' Value='Right'/>" +
                "      <Setter TargetName='thumb' Property='Margin' Value='0,0,3,0'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='track' Property='Opacity' Value='0.9'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            return (ControlTemplate)XamlReader.Parse(xaml);
        }

        private CheckBox AddToggleRow(StackPanel container, ControlTemplate toggleTemplate, string title, string desc, bool addTopDivider)
        {
            if (addTopDivider)
            {
                Border div = new Border
                {
                    Height = 1,
                    Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
                    Margin = new Thickness(0, 5.5, 0, 5.5)
                };
                container.Children.Add(div);
            }

            Grid row = new Grid();
            row.Background = Brushes.Transparent;
            row.Cursor = Cursors.Hand;
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            TextBlock t = new TextBlock { Text = title, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary };
            TextBlock d = new TextBlock { Text = desc, FontSize = 11, Foreground = TextSecondary, Margin = new Thickness(0, 1.5, 0, 0), TextWrapping = TextWrapping.Wrap };
            texts.Children.Add(t);
            texts.Children.Add(d);
            Grid.SetColumn(texts, 0);
            row.Children.Add(texts);

            CheckBox chk = new CheckBox();
            chk.Template = toggleTemplate;
            chk.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(chk, 1);
            row.Children.Add(chk);

            // Clicking anywhere on the text toggles the checkbox cleanly
            texts.MouseLeftButtonUp += delegate
            {
                chk.IsChecked = !(chk.IsChecked == true);
            };

            container.Children.Add(row);
            return chk;
        }

        private void HookToggleEvents()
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
                bool ok = AppSettings.SetRunAtStartup(want);
                if (!ok)
                {
                    _isSyncingUi = true;
                    try { _chkStartup.IsChecked = AppSettings.IsRunAtStartupEnabled(); }
                    finally { _isSyncingUi = false; }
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
            _heroHotkeyHintText.Text = formatted;

            _keycapsPanel.Children.Clear();
            List<string> tokens = AppSettings.GetHotkeyTokens(_settings.HotkeyModifiers, _settings.HotkeyVk);
            for (int i = 0; i < tokens.Count; i++)
            {
                if (i > 0)
                {
                    _keycapsPanel.Children.Add(new TextBlock
                    {
                        Text = "+",
                        FontSize = 12,
                        FontWeight = FontWeights.Bold,
                        Foreground = TextSecondary,
                        Margin = new Thickness(5, 0, 5, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }

                Border cap = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                    BorderThickness = new Thickness(1, 1, 1, 2),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(8, 2, 8, 2),
                    VerticalAlignment = VerticalAlignment.Center
                };
                cap.Child = new TextBlock
                {
                    Text = tokens[i],
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = TextPrimary
                };
                _keycapsPanel.Children.Add(cap);
            }
        }

        private void StartHotkeyCapture()
        {
            _isCapturingHotkey = true;
            _changeHotkeyBtn.Content = "취소";
            _hotkeyBox.Background = new SolidColorBrush(Color.FromRgb(239, 246, 255));
            _hotkeyBox.BorderBrush = AccentBlue;
            _keycapsPanel.Children.Clear();
            _keycapsPanel.Children.Add(new TextBlock
            {
                Text = "원하는 키 조합을 누르세요… (Esc 취소)",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = AccentBlue,
                VerticalAlignment = VerticalAlignment.Center
            });
            _hotkeyNoteText.Text = "예: Ctrl + Alt + M, Ctrl + Shift + C, Alt + Q, F9 등";
            _hotkeyNoteText.Foreground = TextSecondary;
            _hotkeyNoteText.Visibility = Visibility.Visible;
            Focus();
        }

        private void StopHotkeyCapture(bool clearNote)
        {
            _isCapturingHotkey = false;
            _changeHotkeyBtn.Content = "변경";
            _hotkeyBox.Background = new SolidColorBrush(Color.FromRgb(248, 250, 252));
            _hotkeyBox.BorderBrush = CardBorder;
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
                _hotkeyNoteText.Text = "일반 키는 Ctrl, Alt, Shift 중 하나 이상과 함께 눌러 주세요 (또는 F1~F12 단독 사용 가능).";
                _hotkeyNoteText.Foreground = new SolidColorBrush(Color.FromRgb(180, 83, 9));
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
                UpdateHotkeyStatusBadge(true);
                _hotkeyNoteText.Text = string.Format("✓ 단축키가 [{0}] (으)로 적용되었습니다.", AppSettings.FormatHotkey(mods, vk));
                _hotkeyNoteText.Foreground = new SolidColorBrush(Color.FromRgb(6, 95, 70));
                _hotkeyNoteText.Visibility = Visibility.Visible;
            }
            else
            {
                // Restore previous hotkey if possible
                bool restored = _onHotkeyChanged != null && _onHotkeyChanged(prevMods, prevVk);
                StopHotkeyCapture(false);
                UpdateHotkeyStatusBadge(restored);
                _hotkeyNoteText.Text = string.Format("⚠ [{0}] 단축키는 다른 프로그램에서 이미 사용 중입니다. 다른 조합을 선택해 주세요.", AppSettings.FormatHotkey(mods, vk));
                _hotkeyNoteText.Foreground = new SolidColorBrush(Color.FromRgb(180, 83, 9));
                _hotkeyNoteText.Visibility = Visibility.Visible;
            }
        }

        private void UpdateLiveCursorIndicator()
        {
            CursorStatusInfo info = CursorRecoveryEngine.GetCursorStatus();
            if (info.IsShowing)
            {
                _liveCursorDot.Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129));
                _liveCursorText.Text = string.Format("커서 상태: 정상 표시 중   ·   현재 좌표 ({0}, {1})", info.X, info.Y);
            }
            else if (info.IsSuppressed)
            {
                _liveCursorDot.Fill = new SolidColorBrush(Color.FromRgb(100, 116, 139));
                _liveCursorText.Text = string.Format("커서 상태: 터치/펜 대기 중   ·   좌표 ({0}, {1})", info.X, info.Y);
            }
            else
            {
                _liveCursorDot.Fill = new SolidColorBrush(Color.FromRgb(245, 158, 11));
                _liveCursorText.Text = string.Format("커서 상태: 숨겨짐 감지됨!   ·   좌표 ({0}, {1})", info.X, info.Y);
            }
        }
    }
}
