using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TosbikSharp.Graphics;
using TosbikSharp.Services;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace TosbikSharp;

public partial class MainWindow : Window
{
    private const double BaseWidth = 200;
    private const double BaseHeight = 112;
    private const double ChatExtraHeight = 164;
    private const double SettingsExtraHeight = 344;
    private const double MinScale = 0.70; // 140x78 compact — buttons, text & drawers remain comfortably usable
    private const double MaxScale = 1.00; // 200x112 compact — exact original size

    private readonly PetStateManager _petState;
    private readonly MemoryAndRoutinesManager _memory;
    private readonly ActionAuditLogger _audit;
    private readonly AudioService _audio;
    private readonly GeminiBridge _bridge;
    private readonly MeadowRenderer _meadow;

    private readonly DispatcherTimer _renderTimer;
    private readonly DispatcherTimer _statusTimer;
    private readonly DispatcherTimer _watchdogTimer;
    private readonly DispatcherTimer _speechHideTimer;
    private readonly Stopwatch _frameClock = Stopwatch.StartNew();

    private IntPtr _hwnd;
    private IntPtr _lastUserHwnd;
    private bool _hotkeyRegistered;
    private bool _loadingUi;
    private string _activePanel = "none"; // none | chat | settings
    private double _windowScale = 1.0;
    private bool _isResizing;
    private System.Windows.Point _resizeStartMouseDip;
    private double _resizeStartScale = 1.0;
    private double _resizeStartLeft;
    private double _resizeStartTop;
    private double _resizeStartWidth;
    private double _resizeStartHeight;
    private double _resizeAnchorRight;
    private double _resizeAnchorBottom;
    private WinForms.NotifyIcon? _trayIcon;
    private WinForms.ContextMenuStrip? _trayMenu;
    private WinForms.ToolStripMenuItem? _trayToggleItem;
    private Drawing.Icon? _trayDrawingIcon;
    private bool _voiceActive;
    private string _activeMicLabel = "";
    private Border? _streamingBubble;
    private TextBlock? _streamingText;
    private TextBlock? _pendingVoiceUserText;

    private static readonly (string Key, string Label)[] Accessories =
    [
        ("auto", "Aksesuar: Otomatik (Mevsim)"),
        ("none", "Aksesuar: Yok"),
        ("glasses", "Güneş Gözlüğü"),
        ("scarf", "Atkı + Bere"),
        ("flower", "Çiçek"),
        ("leaf", "Sonbahar Yaprağı"),
        ("crown", "Altın Taç"),
        ("party_hat", "Parti Şapkası"),
        ("headphones", "Kulaklık"),
        ("bow", "Fiyonk"),
    ];

    private static readonly (string Key, string Label)[] Seasons =
    [
        ("auto", "Mevsim: Oto"),
        ("winter", "Kış"),
        ("spring", "İlkbahar"),
        ("summer", "Yaz"),
        ("autumn", "Sonbahar"),
    ];

    private static readonly (string Key, string Label)[] Times =
    [
        ("auto", "Saat: Oto"),
        ("morning", "Sabah"),
        ("noon", "Öğlen"),
        ("afternoon", "İkindi"),
        ("evening", "Akşam"),
    ];

    private static readonly (string Key, string Label)[] TtsModes =
    [
        ("off", "Okuma: Kapalı"),
        ("voice_only", "Okuma: Seslide"),
        ("always", "Okuma: Her Zaman"),
    ];

    public MainWindow()
    {
        InitializeComponent();

        _petState = new PetStateManager();
        _memory = new MemoryAndRoutinesManager();
        _audit = new ActionAuditLogger();
        _audio = new AudioService();
        _bridge = new GeminiBridge(OnBridgeEvent, _memory, _audit, () => _lastUserHwnd);
        _meadow = new MeadowRenderer();

        _audio.TtsMode = _bridge.Config.TtsMode;
        _audio.SfxEnabled = _bridge.Config.SfxEnabled;

        MeadowImage.Source = _meadow.Bitmap;
        _meadow.FruitClicked += OnFruitClicked;
        _meadow.PetClicked += OnPetClicked;

        // Assign crisp colorful pixel-art UI icons
        IconCloseImg.Source = PixelSprites.RenderUiIcon("close");
        var micIcon = PixelSprites.RenderUiIcon("mic");
        IconMicImg.Source = micIcon;
        IconChatMicImg.Source = micIcon;
        IconChatImg.Source = PixelSprites.RenderUiIcon("chat");
        IconSettingsImg.Source = PixelSprites.RenderUiIcon("settings");
        IconEyeImg.Source = PixelSprites.RenderUiIcon("eye_off");

        RestoreWindowPosition();
        PopulateDropdowns();
        SyncUiFromState();
        InitTrayIcon();

        _renderTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(42) };
        _renderTimer.Tick += (_, _) =>
        {
            double dt = _frameClock.Elapsed.TotalSeconds;
            _frameClock.Restart();
            _meadow.Step(dt);
        };

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _statusTimer.Tick += (_, _) => RefreshHudAndFruit();

        _watchdogTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _watchdogTimer.Tick += (_, _) => WatchdogTick();

        _speechHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5.5) };
        _speechHideTimer.Tick += (_, _) =>
        {
            _speechHideTimer.Stop();
            if (!_voiceActive) SpeechBubble.Visibility = Visibility.Collapsed;
        };

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        SystemWin.ApplyToolWindowStyle(_hwnd);
        var src = HwndSource.FromHwnd(_hwnd);
        src?.AddHook(WndProc);

        // Register global Ctrl+Alt+F9 (fallback Alt+Shift+F9)
        _hotkeyRegistered = SystemWin.RegisterHotKey(_hwnd, SystemWin.HOTKEY_ID, SystemWin.MOD_CONTROL | SystemWin.MOD_ALT | SystemWin.MOD_NOREPEAT, SystemWin.VK_F9)
            || SystemWin.RegisterHotKey(_hwnd, SystemWin.HOTKEY_ID, SystemWin.MOD_ALT | SystemWin.MOD_SHIFT | SystemWin.MOD_NOREPEAT, SystemWin.VK_F9);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _renderTimer.Start();
        _statusTimer.Start();
        _watchdogTimer.Start();
        RefreshHudAndFruit();
        ClampToWorkArea();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == SystemWin.WM_HOTKEY && wParam.ToInt32() == SystemWin.HOTKEY_ID)
        {
            handled = true;
            Dispatcher.BeginInvoke(() =>
            {
                if (!IsVisible) ShowFromTray();
                ToggleVoiceCapture();
            });
        }
        else if (msg == SystemWin.WM_APP_SHOW_TOSBIK)
        {
            handled = true;
            Dispatcher.BeginInvoke(ShowFromTray);
        }
        return IntPtr.Zero;
    }

    private void WatchdogTick()
    {
        if (_hwnd == IntPtr.Zero || !IsVisible) return;
        var fg = SystemWin.GetForegroundWindow();
        if (fg != IntPtr.Zero && fg != _hwnd) _lastUserHwnd = fg;
        SystemWin.EnforceTopmost(_hwnd);
    }

    // ==================== SYSTEM TRAY (HIDDEN ICONS) ====================
    private sealed class TrayDarkColorTable : WinForms.ProfessionalColorTable
    {
        public override Drawing.Color ToolStripDropDownBackground => Drawing.Color.FromArgb(0x19, 0x21, 0x14);
        public override Drawing.Color ImageMarginGradientBegin => Drawing.Color.FromArgb(0x19, 0x21, 0x14);
        public override Drawing.Color ImageMarginGradientMiddle => Drawing.Color.FromArgb(0x19, 0x21, 0x14);
        public override Drawing.Color ImageMarginGradientEnd => Drawing.Color.FromArgb(0x19, 0x21, 0x14);
        public override Drawing.Color MenuBorder => Drawing.Color.FromArgb(0x46, 0x5C, 0x34);
        public override Drawing.Color MenuItemBorder => Drawing.Color.FromArgb(0x89, 0xA6, 0x48);
        public override Drawing.Color MenuItemSelected => Drawing.Color.FromArgb(0x2F, 0x42, 0x20);
        public override Drawing.Color SeparatorDark => Drawing.Color.FromArgb(0x33, 0x43, 0x27);
        public override Drawing.Color SeparatorLight => Drawing.Color.FromArgb(0x19, 0x21, 0x14);
    }

    private static Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("TosbikSharp.Assets.tosbik.ico");
            if (stream != null)
                return new Drawing.Icon(stream);
        }
        catch { }

        try
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe))
            {
                var extracted = Drawing.Icon.ExtractAssociatedIcon(exe);
                if (extracted != null) return extracted;
            }
        }
        catch { }

        return (Drawing.Icon)Drawing.SystemIcons.Application.Clone();
    }

    private void InitTrayIcon()
    {
        _trayDrawingIcon = LoadTrayIcon();

        var menu = new WinForms.ContextMenuStrip
        {
            Renderer = new WinForms.ToolStripProfessionalRenderer(new TrayDarkColorTable()),
            ShowImageMargin = false,
            ForeColor = Drawing.Color.FromArgb(0xEE, 0xF4, 0xD8),
            BackColor = Drawing.Color.FromArgb(0x19, 0x21, 0x14),
            Font = new Drawing.Font("Segoe UI", 9f),
        };

        WinForms.ToolStripMenuItem MakeItem(string text, Action onClick)
        {
            var item = new WinForms.ToolStripMenuItem(text)
            {
                ForeColor = Drawing.Color.FromArgb(0xEE, 0xF4, 0xD8),
            };
            item.Click += (_, _) => Dispatcher.BeginInvoke(onClick);
            return item;
        }

        _trayToggleItem = MakeItem("Tosbik'i Gizle", () =>
        {
            if (IsVisible) HideToTray();
            else ShowFromTray();
        });

        menu.Items.Add(_trayToggleItem);
        menu.Items.Add(MakeItem("Sohbet", () =>
        {
            ShowFromTray();
            if (_activePanel != "chat") SetActivePanel("chat");
        }));
        menu.Items.Add(MakeItem("Sesli Komut (F9)", () =>
        {
            ShowFromTray();
            ToggleVoiceCapture();
        }));
        menu.Items.Add(MakeItem("Ayarlar", () =>
        {
            ShowFromTray();
            if (_activePanel != "settings") SetActivePanel("settings");
        }));
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(MakeItem("Boyutu Sıfırla (%100)", () =>
        {
            ShowFromTray();
            ApplyWindowScale(MaxScale);
            ClampToWorkArea();
            _petState.SaveWindowPos((int)Left, (int)Top, _windowScale);
        }));
        menu.Items.Add(MakeItem("Konumu Sıfırla", () =>
        {
            ShowFromTray();
            var wa = SystemParameters.WorkArea;
            Left = wa.Right - Width - 20;
            Top = wa.Bottom - Height - 16;
            ClampToWorkArea();
            _petState.SaveWindowPos((int)Left, (int)Top, _windowScale);
        }));
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(MakeItem("Çıkış", Close));

        menu.Opening += (_, _) =>
        {
            if (_trayToggleItem != null)
                _trayToggleItem.Text = IsVisible ? "Tosbik'i Gizle" : "Tosbik'i Göster";
        };

        _trayMenu = menu;
        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = _trayDrawingIcon,
            Text = "Tosbik — Masaüstü Kaplumbağası",
            ContextMenuStrip = _trayMenu,
            Visible = true,
        };
        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left)
                Dispatcher.BeginInvoke(ShowFromTray);
        };
    }

    private void HideToTray()
    {
        if (!IsVisible) return;
        _renderTimer.Stop();
        Hide();
    }

    private void ShowFromTray()
    {
        if (!IsVisible)
        {
            Show();
            _frameClock.Restart();
            _renderTimer.Start();
        }
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        ClampToWorkArea();
        SystemWin.EnforceTopmost(_hwnd);
        Activate();
    }

    // ==================== WINDOW POSITION & BOUNDED RESIZING ====================
    private void RestoreWindowPosition()
    {
        _windowScale = Math.Clamp(_petState.Data.WindowScale ?? MaxScale, MinScale, MaxScale);
        ApplyWindowScale(_windowScale);

        var wa = SystemParameters.WorkArea;
        if (_petState.Data.WindowX.HasValue && _petState.Data.WindowY.HasValue)
        {
            Left = _petState.Data.WindowX.Value;
            Top = _petState.Data.WindowY.Value;
        }
        else
        {
            Left = wa.Right - Width - 20;
            Top = wa.Bottom - Height - 16;
        }
        ClampToWorkArea();
    }

    private double GetBaseTotalHeight() => _activePanel switch
    {
        "chat" => BaseHeight + ChatExtraHeight,
        "settings" => BaseHeight + SettingsExtraHeight,
        _ => BaseHeight,
    };

    private void ApplyWindowScale(double scale, bool syncSlider = true)
    {
        _windowScale = Math.Clamp(scale, MinScale, MaxScale);

        double newW = Math.Round(BaseWidth * _windowScale);
        double stageH = Math.Round(BaseHeight * _windowScale);
        double chatH = Math.Round(ChatExtraHeight * _windowScale);
        double settingsH = Math.Round(SettingsExtraHeight * _windowScale);

        Width = newW;
        MeadowViewbox.Width = Math.Max(1, newW - 2);
        MeadowViewbox.Height = Math.Max(1, stageH - 2);
        TextOptions.SetTextFormattingMode(
            MeadowViewbox,
            _windowScale >= 0.99 ? TextFormattingMode.Display : TextFormattingMode.Ideal);

        ChatPanel.Height = chatH;
        SettingsPanel.Height = settingsH;
        Height = _activePanel switch
        {
            "chat" => stageH + chatH,
            "settings" => stageH + settingsH,
            _ => stageH,
        };

        // Keep headers & combo rows readable at compact widths
        ChatTitleText.FontSize = newW < 165 ? 8.3 : 9.2;
        if (newW < 172)
        {
            SeasonCol1.Width = new GridLength(0);
            Grid.SetRow(CmbSeason, 0);
            Grid.SetColumn(CmbSeason, 0);
            Grid.SetColumnSpan(CmbSeason, 2);
            CmbSeason.Margin = new Thickness(0, 0, 0, 4);

            Grid.SetRow(CmbTime, 1);
            Grid.SetColumn(CmbTime, 0);
            Grid.SetColumnSpan(CmbTime, 2);
            CmbTime.Margin = new Thickness(0);
        }
        else
        {
            SeasonCol1.Width = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(CmbSeason, 0);
            Grid.SetColumn(CmbSeason, 0);
            Grid.SetColumnSpan(CmbSeason, 1);
            CmbSeason.Margin = new Thickness(0, 0, 2, 0);

            Grid.SetRow(CmbTime, 0);
            Grid.SetColumn(CmbTime, 1);
            Grid.SetColumnSpan(CmbTime, 1);
            CmbTime.Margin = new Thickness(2, 0, 0, 0);
        }

        int pct = (int)Math.Round(_windowScale * 100);
        TxtScalePct.Text = $"%{pct}";
        if (syncSlider)
        {
            bool prev = _loadingUi;
            _loadingUi = true;
            SldWindowScale.Value = pct;
            _loadingUi = prev;
        }
    }

    private System.Windows.Point GetMouseScreenPosDip()
    {
        if (!SystemWin.GetCursorPos(out var pt))
            return new System.Windows.Point(0, 0);
        var src = PresentationSource.FromVisual(this);
        if (src?.CompositionTarget != null)
            return src.CompositionTarget.TransformFromDevice.Transform(new System.Windows.Point(pt.X, pt.Y));
        return new System.Windows.Point(pt.X, pt.Y);
    }

    private void ResizeThumb_DragStarted(object sender, DragStartedEventArgs e)
    {
        _isResizing = true;
        _resizeStartMouseDip = GetMouseScreenPosDip();
        _resizeStartScale = _windowScale;
        _resizeStartLeft = Left;
        _resizeStartTop = Top;
        _resizeStartWidth = Width;
        _resizeStartHeight = Height;
        _resizeAnchorRight = Left + Width;
        _resizeAnchorBottom = Top + Height;
    }

    private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (!_isResizing || sender is not Thumb thumb) return;
        string dir = thumb.Tag?.ToString() ?? "SE";
        var cur = GetMouseScreenPosDip();
        double dx = cur.X - _resizeStartMouseDip.X;
        double dy = cur.Y - _resizeStartMouseDip.Y;

        bool hasW = dir.Contains('W');
        bool hasE = dir.Contains('E');
        bool hasN = dir.Contains('N');
        bool hasS = dir.Contains('S');

        double baseTotalH = GetBaseTotalHeight();
        double scaleFromW = hasW
            ? (_resizeStartWidth - dx) / BaseWidth
            : (_resizeStartWidth + dx) / BaseWidth;
        double scaleFromH = hasN
            ? (_resizeStartHeight - dy) / baseTotalH
            : (_resizeStartHeight + dy) / baseTotalH;

        double targetScale;
        if ((hasW || hasE) && (hasN || hasS))
        {
            targetScale = Math.Abs(scaleFromW - _resizeStartScale) >= Math.Abs(scaleFromH - _resizeStartScale)
                ? scaleFromW
                : scaleFromH;
        }
        else if (hasW || hasE)
        {
            targetScale = scaleFromW;
        }
        else
        {
            targetScale = scaleFromH;
        }

        ApplyWindowScale(targetScale);

        Left = hasW ? _resizeAnchorRight - Width : _resizeStartLeft;
        Top = hasN ? _resizeAnchorBottom - Height : _resizeStartTop;
    }

    private void ResizeThumb_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        _isResizing = false;
        if (!IsMouseOver) ResizeGripVisual.Opacity = 0.0;
        ClampToWorkArea();
        _petState.SaveWindowPos((int)Left, (int)Top, _windowScale);
    }

    private void SldWindowScale_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loadingUi || !IsLoaded) return;
        double oldRight = Left + Width;
        double oldBottom = Top + Height;
        var wa = SystemParameters.WorkArea;
        bool nearRight = (wa.Right - oldRight) < 40;
        bool nearBottom = (wa.Bottom - oldBottom) < 40;

        ApplyWindowScale(e.NewValue / 100.0, syncSlider: false);
        if (nearRight) Left = oldRight - Width;
        if (nearBottom) Top = oldBottom - Height;
        ClampToWorkArea();
    }

    private void SldWindowScale_DragEnd(object sender, MouseButtonEventArgs e)
    {
        if (_loadingUi) return;
        _petState.SaveWindowPos((int)Left, (int)Top, _windowScale);
    }

    private void ClampToWorkArea()
    {
        var wa = SystemParameters.WorkArea;
        if (Left + Width > wa.Right) Left = wa.Right - Width;
        if (Left < wa.Left) Left = wa.Left;
        if (Top + Height > wa.Bottom) Top = wa.Bottom - Height;
        if (Top < wa.Top) Top = wa.Top;
    }

    private void SetActivePanel(string panel)
    {
        _activePanel = _activePanel == panel ? "none" : panel;
        ChatPanel.Visibility = _activePanel == "chat" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = _activePanel == "settings" ? Visibility.Visible : Visibility.Collapsed;

        ApplyWindowScale(_windowScale);
        var activeBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xBB, 0xCF, 0x48));
        var idleBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x55, 0xD9, 0xEB, 0x7A));
        BtnChat.BorderBrush = _activePanel == "chat" ? activeBrush : idleBrush;
        BtnSettings.BorderBrush = _activePanel == "settings" ? activeBrush : idleBrush;
        ClampToWorkArea();

        if (_activePanel == "chat")
        {
            ChatInput.Focus();
            ChatScroll.ScrollToEnd();
        }
        else if (_activePanel == "settings")
        {
            RefreshMicList();
            SyncUiFromState();
        }
    }

    private void PopulateDropdowns()
    {
        _loadingUi = true;
        CmbModel.ItemsSource = GeminiBridge.AllowedModels;
        CmbTts.ItemsSource = TtsModes.Select(x => x.Label).ToList();
        CmbAccessory.ItemsSource = Accessories.Select(x => x.Label).ToList();
        CmbSeason.ItemsSource = Seasons.Select(x => x.Label).ToList();
        CmbTime.ItemsSource = Times.Select(x => x.Label).ToList();
        RefreshMicList();
        _loadingUi = false;
    }

    private void RefreshMicList()
    {
        bool prev = _loadingUi;
        _loadingUi = true;
        var mics = AudioService.ListMicrophones();
        var items = new List<string> { "Otomatik (Sistem Varsayılanı)" };
        foreach (var m in mics) items.Add(m.IsDefault ? $"{m.Name} (Varsayılan)" : m.Name);
        CmbMic.ItemsSource = items;

        string saved = _bridge.Config.MicDevice;
        int selIdx = 0;
        if (!string.IsNullOrWhiteSpace(saved))
        {
            for (int i = 0; i < mics.Count; i++)
            {
                if (mics[i].Name.Equals(saved, StringComparison.OrdinalIgnoreCase) ||
                    mics[i].Name.Contains(saved, StringComparison.OrdinalIgnoreCase))
                {
                    selIdx = i + 1;
                    break;
                }
            }
        }
        CmbMic.SelectedIndex = selIdx;
        var (_, permLabel) = SystemWin.GetWindowsMicPermission();
        MicStatusText.Text = $"{mics.Count} mikrofon • Win: {permLabel}";
        _loadingUi = prev;
    }

    private void SyncUiFromState()
    {
        _loadingUi = true;
        var cfg = _bridge.Config;
        var st = _petState.GetStatus();

        CmbModel.SelectedItem = GeminiBridge.AllowedModels.Contains(cfg.Model) ? cfg.Model : GeminiBridge.DefaultModel;
        string effKey = _bridge.GetEffectiveApiKey();
        ApiKeyStatusText.Text = string.IsNullOrEmpty(effKey) ? "API anahtarı gerekli" : $"Anahtar kayıtlı ({effKey[..Math.Min(4, effKey.Length)]}...{effKey[^Math.Min(4, effKey.Length)..]}) ✓";

        ChkBgMode.IsChecked = cfg.BackgroundMode;
        ChkPermWeb.IsChecked = cfg.PermWeb;
        ChkPermApps.IsChecked = cfg.PermApps;
        ChkPermFiles.IsChecked = cfg.PermFiles;
        ChkPermSys.IsChecked = cfg.PermSystem;
        ChkPermAuto.IsChecked = cfg.PermAutomation;
        ChkPermVis.IsChecked = cfg.PermVision;
        ChkVisualAlways.IsChecked = cfg.VisualAlways;
        ChkSfx.IsChecked = cfg.SfxEnabled;
        CmbTts.SelectedIndex = Math.Max(0, Array.FindIndex(TtsModes, x => x.Key == cfg.TtsMode));

        TxtPetName.Text = st.PetName;
        TxtFeedMin.Text = st.FeedIntervalMinutes.ToString();
        CmbAccessory.SelectedIndex = Math.Max(0, Array.FindIndex(Accessories, x => x.Key == st.Accessory));
        CmbSeason.SelectedIndex = Math.Max(0, Array.FindIndex(Seasons, x => x.Key == st.SeasonOverride));
        CmbTime.SelectedIndex = Math.Max(0, Array.FindIndex(Times, x => x.Key == st.TimeOverride));
        ChkWinStartup.IsChecked = SystemWin.IsStartupEnabled();
        int pct = (int)Math.Round(_windowScale * 100);
        TxtScalePct.Text = $"%{pct}";
        SldWindowScale.Value = pct;

        _meadow.SetOverrides(st.SeasonOverride, st.TimeOverride, st.Accessory);
        _loadingUi = false;
    }

    private void RefreshHudAndFruit()
    {
        ClockText.Text = DateTime.Now.ToString("HH:mm");
        var st = _petState.GetStatus();
        FullnessFill.Width = Math.Max(2, 34.0 * st.Fullness / 100.0);
        FullnessFill.Background = st.IsFull
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xBB, 0xCF, 0x48))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xF5, 0xA6, 0x38));
        FullnessPct.Text = $"{st.Fullness}%";
        _meadow.SyncAvailableFruit(!st.IsFull, st.NextFood.Id);
    }

    private void ShowSpeech(string text, double seconds = 5.0, bool showMeter = false)
    {
        SpeechText.Text = text;
        VoiceMeterBox.Visibility = showMeter ? Visibility.Visible : Visibility.Collapsed;
        SpeechBubble.Visibility = Visibility.Visible;
        _speechHideTimer.Stop();
        if (seconds > 0)
        {
            _speechHideTimer.Interval = TimeSpan.FromSeconds(seconds);
            _speechHideTimer.Start();
        }
    }

    // ==================== PET INTERACTIONS ====================
    private void OnFruitClicked()
    {
        var res = _petState.TryFeed();
        if (res.Fed && res.FoodEaten != null)
        {
            ShowSpeech(res.ApproachMessage, 3.0);
            _meadow.EatWaitingFruit(res.FoodEaten.Id, () =>
            {
                Dispatcher.Invoke(() =>
                {
                    _audio.PlayEat();
                    ShowSpeech(res.Message, 5.5);
                    RefreshHudAndFruit();
                });
            });
        }
        else
        {
            _meadow.TriggerFullReaction();
            _audio.PlayFull();
            ShowSpeech(res.Message, 5.0);
        }
    }

    private void OnPetClicked(string reaction)
    {
        var res = _petState.PetTurtle(reaction);
        _audio.PlayPet(res.Reaction);
        ShowSpeech(res.Message, 4.5);
    }

    // ==================== VOICE CAPTURE ====================
    private void ToggleVoiceCapture()
    {
        if (_voiceActive)
        {
            _voiceActive = false;
            SetMicButtonsVisual(false);
            var (wav, hadSpeech, _) = _audio.StopVoiceCapture();
            HandleVoiceResult(wav, hadSpeech);
            return;
        }

        if (_bridge.IsBusy)
        {
            ShowSpeech("Önceki komut sürüyor...", 2.5);
            return;
        }

        var (ok, devOrErr) = _audio.StartVoiceCapture(
            _bridge.Config.MicDevice,
            onLevel: (lvl, speech) => Dispatcher.BeginInvoke(() =>
            {
                if (!_voiceActive) return;
                VoiceMeterFill.Width = Math.Clamp(lvl * 1.4, 4, 142);
                VoiceMeterFill.Background = speech
                    ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(120, 224, 96))
                    : new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 92, 108));
            }),
            onAutoComplete: (wav, hadSpeech, _) => Dispatcher.BeginInvoke(() =>
            {
                if (!_voiceActive) return;
                _voiceActive = false;
                SetMicButtonsVisual(false);
                HandleVoiceResult(wav, hadSpeech);
            }));

        if (!ok)
        {
            ShowSpeech($"🎤 {devOrErr}", 5.0);
            return;
        }

        _voiceActive = true;
        _activeMicLabel = devOrErr.Length > 20 ? devOrErr[..20] + "…" : devOrErr;
        SetMicButtonsVisual(true);
        ShowSpeech($"🎤 Dinliyorum… ({_activeMicLabel})", 0, showMeter: true);
    }

    private void SetMicButtonsVisual(bool active)
    {
        BtnMic.Background = active
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xE6, 0x45, 0x45))
            : new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xC4, 0x16, 0x1F, 0x10));
        BtnChatMic.Background = active
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xE6, 0x45, 0x45))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x2A, 0x37, 0x20));
    }

    private void HandleVoiceResult(byte[]? wav, bool hadSpeech)
    {
        VoiceMeterBox.Visibility = Visibility.Collapsed;
        if (wav == null || !hadSpeech)
        {
            ShowSpeech("Seni duyamadım, mikrofonu kontrol edip tekrar dene 🎤", 4.0);
            return;
        }
        AppendChatBubble("user", "🎤 Dinlendi...", out _pendingVoiceUserText);
        var (ok, err) = _bridge.SendVoiceCommand(wav, _petState.Data.PetName, BtnVisualToggle.IsChecked == true);
        if (!ok) { _pendingVoiceUserText = null; ShowSpeech(err, 4.5); }
    }

    // ==================== GEMINI BRIDGE EVENTS ====================
    private void OnBridgeEvent(BridgeEvent ev)
    {
        Dispatcher.BeginInvoke(() =>
        {
            switch (ev.Type)
            {
                case "start":
                    _meadow.SetThinking(true);
                    BtnChatSend.Content = "■";
                    ShowSpeech(ev.Voice ? "Dinledim, bakıyorum..." : "Bakıyorum...", 0);
                    _streamingBubble = AppendChatBubble("bot", "…", out _streamingText);
                    break;
                case "status":
                    ShowSpeech(ev.Text, 0);
                    if (_streamingText != null) _streamingText.Text = ev.Text;
                    break;
                case "visual_state":
                    StopVisualPill.Visibility = ev.Running ? Visibility.Visible : Visibility.Collapsed;
                    break;
                case "transcript":
                    if (_pendingVoiceUserText != null && !string.IsNullOrWhiteSpace(ev.Text))
                        _pendingVoiceUserText.Text = $"🎤 \"{ev.Text}\"";
                    break;
                case "token":
                    if (_streamingText != null) _streamingText.Text = ev.Text;
                    else AppendChatBubble("bot", ev.Text);
                    ShowSpeech(ev.Text, 7.0);
                    _audio.Speak(ev.Text, isVoiceReply: ev.Voice);
                    ChatScroll.ScrollToEnd();
                    break;
                case "error":
                    if (_streamingText != null) _streamingText.Text = "⚠ " + ev.Text;
                    else AppendChatBubble("bot", "⚠ " + ev.Text);
                    ShowSpeech("⚠ " + ev.Text, 6.0);
                    break;
                case "done":
                    _meadow.SetThinking(false);
                    BtnChatSend.Content = "▸";
                    _streamingBubble = null;
                    _streamingText = null;
                    _pendingVoiceUserText = null;
                    RefreshHudAndFruit();
                    break;
            }
        });
    }

    private Border AppendChatBubble(string role, string text) => AppendChatBubble(role, text, out _);

    private Border AppendChatBubble(string role, string text, out TextBlock tb)
    {
        bool isUser = role == "user";
        tb = new TextBlock
        {
            Text = text,
            Foreground = new SolidColorBrush(isUser ? System.Windows.Media.Color.FromRgb(235, 250, 225) : System.Windows.Media.Color.FromRgb(230, 240, 255)),
            FontSize = 8.8,
            TextWrapping = TextWrapping.Wrap,
        };
        var b = new Border
        {
            Background = new SolidColorBrush(isUser ? System.Windows.Media.Color.FromRgb(0x32, 0x47, 0x22) : System.Windows.Media.Color.FromRgb(0x23, 0x2E, 0x1C)),
            BorderBrush = new SolidColorBrush(isUser ? System.Windows.Media.Color.FromRgb(0x5A, 0x7A, 0x36) : System.Windows.Media.Color.FromRgb(0x36, 0x47, 0x29)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 3.5, 6, 3.5),
            Margin = new Thickness(isUser ? 16 : 0, 2, isUser ? 0 : 12, 2),
            HorizontalAlignment = isUser ? System.Windows.HorizontalAlignment.Right : System.Windows.HorizontalAlignment.Left,
            Child = tb,
        };
        ChatMessages.Children.Add(b);
        if (ChatMessages.Children.Count > 40) ChatMessages.Children.RemoveAt(0);
        ChatScroll.ScrollToEnd();
        return b;
    }

    // ==================== WINDOW & CONTROL HANDLERS ====================
    private void ClipHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ClipHost.Clip = new RectangleGeometry(new Rect(0, 0, e.NewSize.Width, e.NewSize.Height), 6, 6);
    }

    private void Window_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        RightRail.Opacity = 1.0;
        FullnessPill.Opacity = 0.95;
        ResizeGripVisual.Opacity = 0.85;
    }

    private void Window_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        RightRail.Opacity = 0.32;
        FullnessPill.Opacity = 0.0;
        if (!_isResizing) ResizeGripVisual.Opacity = 0.0;
    }

    private void MeadowImage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var pos = e.GetPosition(MeadowImage);
        double px = pos.X / MeadowImage.ActualWidth * MeadowRenderer.W;
        double py = pos.Y / MeadowImage.ActualHeight * MeadowRenderer.H;

        if (!_meadow.IsPointOnFruitOrTurtle(px, py) && py < 30)
        {
            try
            {
                DragMove();
                _petState.SaveWindowPos((int)Left, (int)Top, _windowScale);
            }
            catch { }
            return;
        }
        _meadow.HandleClick(px, py);
    }

    private void MeadowImage_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        var pos = e.GetPosition(MeadowImage);
        double px = pos.X / MeadowImage.ActualWidth * MeadowRenderer.W;
        double py = pos.Y / MeadowImage.ActualHeight * MeadowRenderer.H;
        _meadow.HandleHover(px, py);
    }

    private void MeadowImage_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e) => _meadow.ClearHover();

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase or PasswordBox) return;
        if (e.Key is Key.Left or Key.A) _meadow.KeyLeft = true;
        else if (e.Key is Key.Right or Key.D) _meadow.KeyRight = true;
        else if (e.Key == Key.F9 && !e.IsRepeat) { e.Handled = true; ToggleVoiceCapture(); }
    }

    private void Window_PreviewKeyUp(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.A) _meadow.KeyLeft = false;
        else if (e.Key is Key.Right or Key.D) _meadow.KeyRight = false;
    }

    private void SpeechBubble_Click(object sender, MouseButtonEventArgs e)
    {
        if (_voiceActive) ToggleVoiceCapture();
        else SpeechBubble.Visibility = Visibility.Collapsed;
    }

    private void FullnessPill_Click(object sender, MouseButtonEventArgs e)
    {
        var st = _petState.GetStatus();
        if (st.IsFull)
        {
            _meadow.TriggerFullReaction();
            _audio.PlayFull();
            ShowSpeech($"Tokum! {st.RemainingLabel} sonra {st.NextFood.Name} düşer 🐢", 4.5);
        }
        else
        {
            ShowSpeech($"Acıktım! Soldaki {st.NextFood.ShortName} meyvesine tıkla 🥬", 4.5);
        }
    }

    private void StopVisualPill_Click(object sender, RoutedEventArgs e) => _bridge.CancelCurrent();
    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
    private void BtnMic_Click(object sender, RoutedEventArgs e) => ToggleVoiceCapture();
    private void BtnChat_Click(object sender, RoutedEventArgs e) => SetActivePanel("chat");
    private void BtnSettings_Click(object sender, RoutedEventArgs e) => SetActivePanel("settings");
    private void BtnChatClose_Click(object sender, RoutedEventArgs e) => SetActivePanel("none");
    private void BtnSettingsClose_Click(object sender, RoutedEventArgs e) => SetActivePanel("none");

    private void BtnVisualToggle_Changed(object sender, RoutedEventArgs e)
    {
        IconEyeImg.Source = PixelSprites.RenderUiIcon(BtnVisualToggle.IsChecked == true ? "eye_on" : "eye_off");
    }

    private void BtnChatNew_Click(object sender, RoutedEventArgs e)
    {
        _bridge.ResetSession();
        ChatMessages.Children.Clear();
        ShowSpeech("Yeni sohbet hazır 🐢", 2.5);
    }

    private void BtnChatSend_Click(object sender, RoutedEventArgs e)
    {
        if (_bridge.IsBusy) { _bridge.CancelCurrent(); return; }
        SendChatPrompt();
    }

    private void ChatInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; SendChatPrompt(); }
    }

    private void SendChatPrompt()
    {
        var txt = ChatInput.Text.Trim();
        if (txt.Length == 0) return;
        ChatInput.Clear();
        AppendChatBubble("user", txt);
        var (ok, err) = _bridge.SendMessage(txt, _petState.Data.PetName, BtnVisualToggle.IsChecked == true);
        if (!ok) { AppendChatBubble("bot", "⚠ " + err); ShowSpeech(err, 4.5); }
    }

    // ==================== SETTINGS HANDLERS ====================
    private void SettingsAutoSave_Changed(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;
        var cfg = _bridge.Config;
        if (CmbModel.SelectedItem is string m) cfg.Model = m;
        cfg.BackgroundMode = ChkBgMode.IsChecked == true;
        cfg.PermWeb = ChkPermWeb.IsChecked == true;
        cfg.PermApps = ChkPermApps.IsChecked == true;
        cfg.PermFiles = ChkPermFiles.IsChecked == true;
        cfg.PermSystem = ChkPermSys.IsChecked == true;
        cfg.PermAutomation = ChkPermAuto.IsChecked == true;
        cfg.PermVision = ChkPermVis.IsChecked == true;
        cfg.VisualAlways = ChkVisualAlways.IsChecked == true;
        cfg.SfxEnabled = ChkSfx.IsChecked == true;
        if (CmbTts.SelectedIndex >= 0 && CmbTts.SelectedIndex < TtsModes.Length)
            cfg.TtsMode = TtsModes[CmbTts.SelectedIndex].Key;
        _audio.SfxEnabled = cfg.SfxEnabled;
        _audio.TtsMode = cfg.TtsMode;
        _bridge.SaveConfig();
    }

    private void BtnSaveApiKey_Click(object sender, RoutedEventArgs e)
    {
        var k = TxtApiKey.Password.Trim();
        if (k.Length == 0) return;
        _bridge.Config.ApiKey = k;
        _bridge.SaveConfig();
        TxtApiKey.Clear();
        SyncUiFromState();
        ShowSpeech("API anahtarı kaydedildi ✓", 3.0);
    }

    private void CmbMic_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi || CmbMic.SelectedIndex < 0) return;
        var mics = AudioService.ListMicrophones();
        _bridge.Config.MicDevice = CmbMic.SelectedIndex == 0 ? "" : (CmbMic.SelectedIndex - 1 < mics.Count ? mics[CmbMic.SelectedIndex - 1].Name : "");
        _bridge.SaveConfig();
    }

    private void BtnMicRefresh_Click(object sender, RoutedEventArgs e) => RefreshMicList();
    private void BtnWinMicSettings_Click(object sender, RoutedEventArgs e) => SystemWin.OpenWindowsMicSettings();

    private async void BtnMicTest_Click(object sender, RoutedEventArgs e)
    {
        MicStatusText.Text = "🎙 Test ediliyor (konuş)...";
        var (_, msg, _) = await _audio.TestMicrophoneAsync(_bridge.Config.MicDevice);
        MicStatusText.Text = msg;
    }

    private void PetPrefsAutoSave_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi) return;
        string acc = CmbAccessory.SelectedIndex >= 0 ? Accessories[CmbAccessory.SelectedIndex].Key : "auto";
        string sea = CmbSeason.SelectedIndex >= 0 ? Seasons[CmbSeason.SelectedIndex].Key : "auto";
        string tim = CmbTime.SelectedIndex >= 0 ? Times[CmbTime.SelectedIndex].Key : "auto";
        _petState.UpdatePreferences(accessory: acc, seasonOverride: sea, timeOverride: tim);
        _meadow.SetOverrides(sea, tim, acc);
    }

    private void BtnSavePetPrefs_Click(object sender, RoutedEventArgs e)
    {
        int.TryParse(TxtFeedMin.Text.Trim(), out int mins);
        _petState.UpdatePreferences(petName: TxtPetName.Text.Trim(), feedIntervalMinutes: mins > 0 ? mins : null);
        ShowSpeech("Tercihler kaydedildi ✓", 3.0);
        RefreshHudAndFruit();
    }

    private void BtnResetHunger_Click(object sender, RoutedEventArgs e)
    {
        _petState.UpdatePreferences(resetHunger: true);
        RefreshHudAndFruit();
        ShowSpeech("Karnım guruldadı, meyve düşüyor! 🥬", 4.0);
    }

    private void ChkWinStartup_Click(object sender, RoutedEventArgs e)
    {
        var (_, enabled, msg) = SystemWin.SetStartupEnabled(ChkWinStartup.IsChecked == true);
        ChkWinStartup.IsChecked = enabled;
        ShowSpeech(msg, 3.0);
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _renderTimer.Stop();
        _statusTimer.Stop();
        _watchdogTimer.Stop();
        _speechHideTimer.Stop();
        if (_hotkeyRegistered && _hwnd != IntPtr.Zero)
            SystemWin.UnregisterHotKey(_hwnd, SystemWin.HOTKEY_ID);
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        _trayMenu?.Dispose();
        _trayMenu = null;
        _trayDrawingIcon?.Dispose();
        _trayDrawingIcon = null;
        _petState.SaveWindowPos((int)Left, (int)Top, _windowScale);
        _bridge.CancelCurrent();
        _audio.Dispose();
    }
}
