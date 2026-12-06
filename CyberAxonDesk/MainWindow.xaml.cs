using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CyberAxonDesk.Device;
using CyberAxonDesk.Keys;
using CyberAxonDesk.Media;
using Microsoft.Win32;

namespace CyberAxonDesk;

public partial class MainWindow : Window, ActionRunner.IHost
{
    const string RayCueProcess = "RayCue CyberAxon";

    readonly AppSettings _settings = AppSettings.Load();
    Profile _profile;
    readonly D3Device _device;
    readonly ActionRunner _runner;
    readonly byte[]?[] _keyJpegs = new byte[]?[D3Protocol.KeyCount];
    readonly Border[] _keyTiles = new Border[D3Protocol.KeyCount];
    readonly Border[] _deviceCells = new Border[D3Protocol.KeyCount];
    readonly DispatcherTimer _refreshDebounce = new() { Interval = TimeSpan.FromMilliseconds(250) };
    readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    readonly DispatcherTimer _watch = new() { Interval = TimeSpan.FromSeconds(3) };
    readonly DispatcherTimer _gifTimer = new();
    readonly DispatcherTimer _brightnessDebounce = new() { Interval = TimeSpan.FromMilliseconds(120) };
    List<GifFrames.Frame> _gifFrames = [];
    int _gifFrame;
    int _page;
    int? _selected;
    bool _loading = true;
    bool _uploading;
    bool _followingDevice;
    int _saverShown = 1;

    public bool ExitRequested { get; set; }

    static string SaverFolder => Path.Combine(AppSettings.DataFolder, "screensavers");
    static string GifFile => Path.Combine(AppSettings.DataFolder, "gif", "current.gif");

    public MainWindow()
    {
        InitializeComponent();
        _profile = Profile.Load(_settings.ActiveProfile);
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(L.Ietf);
        if (L.RightToLeft) FlowDirection = FlowDirection.RightToLeft;
        Themes.AttachGlass(this);

        _brightnessDebounce.Tick += async (_, _) => { _brightnessDebounce.Stop(); if (_device is { } d) await Try(d.SetBrightness(ActiveBrightness)); };
        D3Transport.ExtraIds = _settings.ExtraDeviceIds();
        _night = _settings.IsNight(DateTime.Now);
        _device = new D3Device(_settings.StartMode) { PortsLeft = _settings.PortsLeft, Brightness = ActiveBrightness, KeyImage = i => _keyJpegs[i],
                               LongPress = TouchTracker.Allowed(_settings.LongPressMs) };
        _runner = new ActionRunner(this);
        _device.StateChanged += () => Dispatcher.BeginInvoke(UpdateStatus);
        _device.KeyTapped += t => Dispatcher.BeginInvoke(() => OnDeviceKey(t.Key, t.Long));
        _device.ModeChangedOnDevice += m => Dispatcher.BeginInvoke(() => OnDeviceMode(m));

        BuildKeyTiles();
        BuildLibrary();
        BuildSaverSlots();
        SeedGalleries();
        BuildGalleries();
        RenderPage();

        (_settings.PortsLeft ? PortsLeft : PortsRight).IsChecked = true;
        DeviceTurn.Angle = _settings.PortsLeft ? 0 : 180;
        (_settings.StartMode switch { ScreenMode.Keys => StartKeys, ScreenMode.Gif => StartGif, _ => StartSaver }).IsChecked = true;
        BrightnessSlider.Value = ActiveBrightness;
        ShowBrightness(ActiveBrightness);
        (_settings.StartMode switch { ScreenMode.Keys => TabKeys, ScreenMode.Gif => TabGif, _ => TabSaver }).IsChecked = true;
        LoadGifPreview();
        UpdateStatus();
        _loading = false;
        // Only now: the key icons above must exist before the first connection sends them.
        bool offline = Environment.GetCommandLineArgs().Any(a => a.StartsWith("--screenshot=", StringComparison.OrdinalIgnoreCase) || a.StartsWith("--export-saver=", StringComparison.OrdinalIgnoreCase));
        if (!offline) _device.Start();
        if (!offline) CheckForUpdateInBackground();
        if (!offline) StartLiveFeatures();
        UpdateCloseTip();

        _refreshDebounce.Tick += async (_, _) => { _refreshDebounce.Stop(); await Try(_device.RefreshKeys()); };
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); Toast.Visibility = Visibility.Collapsed; };
        _watch.Tick += (_, _) => CheckRayCue();
        _watch.Start();
        CheckRayCue();
        _gifTimer.Tick += (_, _) => NextGifFrame();
        StateChanged += (_, _) => MaxButton.Content = WindowState == WindowState.Maximized ? "" : "";
        ContentRendered += (_, _) => SaveScreenshotIfAsked();
        if (!offline) ContentRendered += (_, _) => ShowWhatsNewOnce(); // first time the window shows: after the tray start, when opened
    }

    /// <summary>"--screenshot=file.png [--tab=keys|saver|gif|settings|whatsnew] [--select=n]": renders the window (or that dialog) to a picture and quits (docs, checks).</summary>
    async void SaveScreenshotIfAsked()
    {
        var args = Environment.GetCommandLineArgs();
        // "--export-saver=picture|out.jpg": writes the exact screensaver bytes the device would get, then quits (diagnostics).
        if (args.FirstOrDefault(a => a.StartsWith("--export-saver=", StringComparison.OrdinalIgnoreCase))?[15..].Split('|') is [var src, var dst])
        {
            File.WriteAllBytes(dst, ScreenImage.Jpeg(ScreenImage.ForDevice(ScreenImage.Fill(ScreenImage.Load(src)))));
            ((App)Application.Current).Quit();
            return;
        }
        var target = args.FirstOrDefault(a => a.StartsWith("--screenshot=", StringComparison.OrdinalIgnoreCase))?[13..];
        if (target == null) return;
        var tab = args.FirstOrDefault(a => a.StartsWith("--tab=", StringComparison.OrdinalIgnoreCase))?[6..];
        if (tab == "keys") TabKeys.IsChecked = true; else if (tab == "saver") TabSaver.IsChecked = true; else if (tab == "gif") TabGif.IsChecked = true;
        if (args.FirstOrDefault(a => a.StartsWith("--select=", StringComparison.OrdinalIgnoreCase)) is { } sel && int.TryParse(sel[9..], out int n)) Select(n - 1);
        Window window = tab switch
        {
            "settings" => new SettingsWindow(_settings, null) { Owner = this },
            "whatsnew" => new WhatsNewWindow(UpdateCheck.Current, L.NotesSince("0.9.5", UpdateCheck.Current)) { Owner = this },
            _ => this,
        };
        if (window != this) window.Show();
        await Task.Delay(2500);
        window.UpdateLayout();
        var root = (FrameworkElement)window.Content;
        var shot = ScreenImage.Render(root, (int)root.ActualWidth, (int)root.ActualHeight);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(window.Background, null, new Rect(0, 0, shot.Width, shot.Height));
            // A right-to-left window renders its content mirrored when taken on its own: flip it back as it is seen.
            if (window.FlowDirection == FlowDirection.RightToLeft) dc.PushTransform(new ScaleTransform(-1, 1, shot.Width / 2, 0));
            dc.DrawImage(shot, new Rect(0, 0, shot.Width, shot.Height));
        }
        ScreenImage.SavePng(ScreenImage.Render(dv, (int)shot.Width, (int)shot.Height), Path.GetFullPath(target));
        ((App)Application.Current).Quit();
    }

    // ---- device status ---------------------------------------------------------------------------

    void UpdateStatus()
    {
        bool on = _device.State == LinkState.Connected;
        StatusDot.Fill = (Brush)FindResource(on ? "Green" : _device.LastError != null ? "Warn" : "Faint");
        StatusText.Text = !on ? _device.LastError ?? L.Searching
            : _device.ExperimentalId is { } x ? L.F(L.ConnectedExperimental, $"{x.Vid:X4}:{x.Pid:X4}") : L.Connected;
        ScreenCaption.Text = on ? L.F(L.ScreenShows, ModeLabel(_device.Mode)) : L.ConnectHint;
        UpdateDeviceScreen();
    }

    /// <summary>
    /// Mirrors on the drawing what the D3 shows: the keys, the screensaver or the GIF. The device never says which of
    /// its three screensavers is on (swipes between them send nothing), so the last one sent from here is shown, else the first.
    /// </summary>
    void UpdateDeviceScreen()
    {
        var mode = _device.Mode;
        DeviceScreen.Visibility = mode == ScreenMode.Keys ? Visibility.Collapsed : Visibility.Visible;
        if (mode == ScreenMode.Gif || TabGif.IsChecked == true) _gifTimer.Start(); else _gifTimer.Stop();
        BitmapSource? picture = mode switch
        {
            ScreenMode.Screensaver => LoadUnlocked(Path.Combine(SaverFolder, $"slot{_saverShown}.png")),
            ScreenMode.Gif => _gifFrames.Count > 0 ? _gifFrames[Math.Min(_gifFrame, _gifFrames.Count - 1)].Image : null,
            _ => null,
        };
        DeviceScreenImage.Source = picture;
        DeviceScreenGlyph.Text = mode == ScreenMode.Gif ? "" : "";
    }

    static string ModeLabel(ScreenMode m) => m switch { ScreenMode.Keys => L.KeysTab, ScreenMode.Gif => "GIF", _ => L.Screensaver };

    void CheckRayCue()
    {
        bool running = Process.GetProcessesByName(RayCueProcess).Length > 0;
        RayCueWarning.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
    }

    void CloseRayCue_Click(object sender, RoutedEventArgs e)
    {
        // Ended, not closed: when it closes normally the official app turns the D3's screen off.
        foreach (var p in Process.GetProcessesByName(RayCueProcess))
        {
            try { p.Kill(); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { ShowToast(L.RayCueElevated, true); }
            finally { p.Dispose(); }
        }
        CheckRayCue();
    }

    // ---- left column settings ----------------------------------------------------------------------

    async void Orientation_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.PortsLeft = PortsLeft.IsChecked == true;
        _settings.Save();
        DeviceTurn.Angle = _settings.PortsLeft ? 0 : 180;
        await Try(_device.SetOrientation(_settings.PortsLeft));
        ShowToast(L.OrientationSaved);
    }

    /// <summary>Night hours on (Settings → night brightness): the slider, the keys and the D3 use the night level.</summary>
    bool _night;

    int ActiveBrightness
    {
        get => _night ? _settings.NightBrightness : _settings.Brightness;
        set { if (_night) _settings.NightBrightness = value; else _settings.Brightness = value; }
    }

    void ShowBrightness(int v) => BrightnessValue.Text = _night ? $"{v} % · {L.NightShort}" : $"{v} %";

    /// <summary>At the start and end of the night hours: the slider and the D3 switch to the other level.</summary>
    void CheckNight()
    {
        bool night = _settings.IsNight(DateTime.Now);
        if (night == _night) return;
        _night = night;
        Log.Info(night ? "Night hours: night brightness" : "Day hours: day brightness");
        BrightnessSlider.Value = ActiveBrightness; // equal to the stored level: nothing is saved
        ShowBrightness(ActiveBrightness);
        _ = Try(_device.SetBrightness(ActiveBrightness));
    }

    /// <summary>Follows the slider on the device as it moves, a few times a second; saves the value (day or night level).</summary>
    void Brightness_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (BrightnessValue == null) return;
        int v = (int)Math.Round(e.NewValue);
        ShowBrightness(v);
        if (_loading || v == ActiveBrightness) return;
        ActiveBrightness = v;
        _settings.Save();
        if (!_brightnessDebounce.IsEnabled) _brightnessDebounce.Start();
    }

    void StartScreen_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.StartScreen = AppSettings.ModeName(StartKeys.IsChecked == true ? ScreenMode.Keys : StartGif.IsChecked == true ? ScreenMode.Gif : ScreenMode.Screensaver);
        _settings.Save();
        _device.StartMode = _settings.StartMode;
    }

    // ---- tabs ------------------------------------------------------------------------------------

    async void Tab_Checked(object sender, RoutedEventArgs e)
    {
        var mode = TabKeys.IsChecked == true ? ScreenMode.Keys : TabGif.IsChecked == true ? ScreenMode.Gif : ScreenMode.Screensaver;
        KeysPage.Visibility = mode == ScreenMode.Keys ? Visibility.Visible : Visibility.Collapsed;
        SaverPage.Visibility = mode == ScreenMode.Screensaver ? Visibility.Visible : Visibility.Collapsed;
        GifPage.Visibility = mode == ScreenMode.Gif ? Visibility.Visible : Visibility.Collapsed;
        bool library = mode == ScreenMode.Keys;
        Library.Visibility = library ? Visibility.Visible : Visibility.Collapsed;
        LibraryColumn.Width = new GridLength(library ? 300 : 0);
        LibraryGap.Width = new GridLength(library ? 18 : 0);
        if (_loading || _followingDevice || _device.Mode == mode) { UpdateStatus(); return; }
        await Try(_device.SetMode(mode));
        UpdateStatus();
    }

    void SelectTab(ScreenMode mode) =>
        (mode switch { ScreenMode.Keys => TabKeys, ScreenMode.Gif => TabGif, _ => TabSaver }).IsChecked = true;

    // ---- key grid ----------------------------------------------------------------------------------

    KeyPage CurrentPage => _profile.Pages[_page];

    void BuildKeyTiles()
    {
        for (int i = 0; i < D3Protocol.KeyCount; i++)
        {
            int index = i;
            var tile = new Border
            {
                Width = 120, Height = 120, Margin = new Thickness(4), CornerRadius = new CornerRadius(24), BorderThickness = new Thickness(2),
                Background = Brushes.Transparent, Cursor = Cursors.Hand, AllowDrop = true, Focusable = true,
                Child = new Grid(),
            };
            AutomationPropertiesHelper.SetName(tile, L.F(L.KeyN, i + 1));
            tile.MouseLeftButtonUp += (_, _) => Select(index);
            tile.PreviewMouseLeftButtonDown += (_, e) => _dragFrom = (index, e.GetPosition(tile));
            tile.MouseMove += (_, e) => DragKey(tile, index, e);
            tile.MouseRightButtonUp += (_, e) =>
            {
                Select(index);
                var menu = KeyMenu(index); // built now, so it reflects the key and the copied key
                menu.PlacementTarget = tile;
                menu.IsOpen = true;
                e.Handled = true;
            };
            tile.MouseEnter += (_, _) => { if (_selected != index) tile.BorderBrush = (Brush)FindResource("LineStrong"); };
            tile.MouseLeave += (_, _) => PaintSelection();
            tile.DragOver += (_, e) =>
            {
                e.Effects = e.Data.GetDataPresent(typeof(ActionDef)) ? DragDropEffects.Copy : e.Data.GetDataPresent(typeof(KeyDrag)) ? DragDropEffects.Move : DragDropEffects.None;
                e.Handled = true;
            };
            tile.Drop += (_, e) =>
            {
                if (e.Data.GetData(typeof(ActionDef)) is ActionDef a) Assign(index, a);
                else if (e.Data.GetData(typeof(KeyDrag)) is KeyDrag d) SwapKeys(d.Index, index);
            };
            tile.KeyDown += (_, e) => OnTileKey(index, e);
            _keyTiles[i] = tile;
            KeyGrid.Children.Add(tile);

            var cell = new Border
            {
                Margin = new Thickness(2.2), CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1),
                BorderBrush = (Brush)FindResource("GreenDim"), Background = Brushes.Transparent, Cursor = Cursors.Hand,
                Child = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(2) },
            };
            cell.MouseLeftButtonUp += (_, _) => { TabKeys.IsChecked = true; Select(index); };
            _deviceCells[i] = cell;
            DeviceKeys.Children.Add(cell);
        }
    }

    /// <summary>Redraws every key of the page on show, in the app and (shortly after) on the device.</summary>
    void RenderPage()
    {
        _page = Math.Clamp(_page, 0, _profile.Pages.Count - 1);
        for (int i = 0; i < D3Protocol.KeyCount; i++) RenderKey(i);
        BuildPageButtons();
        PaintSelection();
        ShowInspector();
        _refreshDebounce.Stop();
        _refreshDebounce.Start();
    }

    void RenderKey(int i)
    {
        var key = CurrentPage.Keys[i];
        var face = _lastFace[i] = FaceOf(key);
        _keyJpegs[i] = KeyRenderer.DeviceImage(key, face: face);
        var grid = (Grid)_keyTiles[i].Child;
        grid.Children.Clear();
        if (key == null)
        {
            grid.Children.Add(new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1.2), BorderBrush = (Brush)FindResource("Line") });
            grid.Children.Add(new TextBlock { Text = "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 18, Foreground = (Brush)FindResource("SlotMark"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            ((Image)_deviceCells[i].Child).Source = null;
        }
        else
        {
            var img = KeyRenderer.Draw(key, 216, face: face);
            grid.Children.Add(new Image { Source = img, Stretch = Stretch.Uniform, Margin = new Thickness(3) });
            ((Image)_deviceCells[i].Child).Source = KeyRenderer.Draw(key, 64, face: face);
            if (_selected == i) InspectorPreview.Source = KeyRenderer.Draw(key, 192, face: face);
        }
    }

    void Select(int index)
    {
        _selected = index;
        PaintSelection();
        ShowInspector();
        _keyTiles[index].Focus();
    }

    void PaintSelection()
    {
        for (int i = 0; i < D3Protocol.KeyCount; i++)
        {
            bool sel = _selected == i;
            _keyTiles[i].BorderBrush = sel ? (Brush)FindResource("Neon") : Brushes.Transparent;
            _keyTiles[i].Effect = sel ? (Effect)FindResource("NeonGlow") : null;
            _deviceCells[i].Background = sel ? (Brush)FindResource("NeonSoft") : Brushes.Transparent;
            _deviceCells[i].BorderBrush = (Brush)FindResource(sel ? "Neon" : "GreenDim");
        }
    }

    // ---- copy, paste and drag keys -----------------------------------------------------------------

    /// <summary>A key being dragged to another place on the same page.</summary>
    sealed record KeyDrag(int Index);

    KeyConfig? _copiedKey;  // the app's own clipboard: a key holds settings (a password, paths) that should not leave the app
    (int Key, Point At)? _dragFrom; // where the mouse went down, to tell a drag from a click

    void DragKey(Border tile, int index, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragFrom is not { } from || from.Key != index || CurrentPage.Keys[index] == null) return;
        var moved = e.GetPosition(tile) - from.At;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _dragFrom = null;
        DragDrop.DoDragDrop(tile, new DataObject(typeof(KeyDrag), new KeyDrag(index)), DragDropEffects.Move);
    }

    void SwapKeys(int from, int to)
    {
        if (from == to) return;
        var keys = CurrentPage.Keys;
        (keys[from], keys[to]) = (keys[to], keys[from]);
        SaveProfile();
        Select(to);
    }

    void OnTileKey(int index, KeyEventArgs e)
    {
        bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        switch (e.Key)
        {
            case Key.Enter or Key.Space: Select(index); break;
            case Key.C when ctrl: CopyKey(index, cut: false); break;
            case Key.X when ctrl: CopyKey(index, cut: true); break;
            case Key.V when ctrl: PasteKey(index); break;
            case Key.Delete: ClearKey(index); break;
            default: return;
        }
        e.Handled = true;
    }

    ContextMenu KeyMenu(int index)
    {
        var menu = new ContextMenu();
        bool has = CurrentPage.Keys[index] != null;
        void Add(string header, string gesture, bool enabled, Action act)
        {
            var item = new MenuItem { Header = header, InputGestureText = gesture, IsEnabled = enabled };
            item.Click += (_, _) => act();
            menu.Items.Add(item);
        }
        Add(L.KeyCopy, "Ctrl+C", has, () => CopyKey(index, cut: false));
        Add(L.KeyCut, "Ctrl+X", has, () => CopyKey(index, cut: true));
        Add(L.KeyPaste, "Ctrl+V", _copiedKey != null, () => PasteKey(index));
        menu.Items.Add(new Separator());
        Add(L.ClearKey, L.DeleteKeyName, has, () => ClearKey(index));
        return menu;
    }

    void CopyKey(int index, bool cut)
    {
        if (CurrentPage.Keys[index] is not { } key) return;
        _copiedKey = key.Clone();
        if (cut) ClearKey(index);
    }

    /// <summary>Each paste is its own copy, so pasted keys can then be changed one by one.</summary>
    void PasteKey(int index)
    {
        if (_copiedKey == null) return;
        CurrentPage.Keys[index] = _copiedKey.Clone();
        SaveProfile(index);
        Select(index);
    }

    void ClearKey(int index)
    {
        if (CurrentPage.Keys[index] == null) return;
        CurrentPage.Keys[index] = null;
        SaveProfile(index);
        Select(index);
    }

    void Assign(int index, ActionDef action)
    {
        if (action.StepOnly) { ShowToast(L.DelayOnlyInMulti, true); return; }
        CurrentPage.Keys[index] = action.NewKey();
        SaveProfile(index);
        Select(index);
    }

    void SaveProfile(int? changedKey = null)
    {
        try { _profile.Save(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ShowToast(L.F(L.ErrSave, e.Message), true); }
        if (changedKey is int k) RenderKey(k); else for (int i = 0; i < D3Protocol.KeyCount; i++) RenderKey(i);
        _refreshDebounce.Stop();
        _refreshDebounce.Start();
    }

    // ---- pages -----------------------------------------------------------------------------------

    void BuildPageButtons()
    {
        PageButtons.Children.Clear();
        for (int p = 0; p < _profile.Pages.Count; p++)
        {
            int page = p;
            var rb = new RadioButton { Content = (p + 1).ToString(), Style = (Style)FindResource("Segment"), GroupName = "Pages", MinWidth = 34, IsChecked = p == _page };
            rb.Checked += (_, _) => { if (_page != page) { _autoFrom = null; _page = page; RenderPage(); } }; // by hand: no automatic return
            rb.ContextMenu = PageMenu(page);
            PageButtons.Children.Add(rb);
        }
        RemovePageButton.IsEnabled = _profile.Pages.Count > 1;
        ProfileText.Text = _profile.DisplayName;
        PageAppText.Text = CurrentPage.App is { } app ? Path.GetFileNameWithoutExtension(app) : L.PageAppNone;
        AutomationPropertiesHelper.SetName(PageAppButton, L.PageAppHint + ": " + PageAppText.Text);
    }

    ContextMenu PageMenu(int page)
    {
        var menu = new ContextMenu();
        void Add(string header, bool enabled, Func<int> act)
        {
            var item = new MenuItem { Header = header, IsEnabled = enabled };
            item.Click += (_, _) => PageChanged(act());
            menu.Items.Add(item);
        }
        Add(L.PageDuplicate, true, () =>
        {
            int copy = _profile.DuplicatePage(page);
            ShowToast(L.F(L.PageDuplicated, page + 1, copy + 1));
            return copy;
        });
        Add(L.PageMoveLeft, page > 0, () => _profile.MovePage(page, -1));
        Add(L.PageMoveRight, page < _profile.Pages.Count - 1, () => _profile.MovePage(page, +1));
        return menu;
    }

    /// <summary>After pages were added or moved: show <paramref name="page"/>; page numbers remembered for Back no longer hold.</summary>
    void PageChanged(int page)
    {
        _pageHistory.Clear();
        _autoFrom = null;
        _page = page;
        _selected = null;
        SaveProfile();
        RenderPage();
    }

    // ---- profiles --------------------------------------------------------------------------------

    void Profile_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = ProfileButton, Placement = PlacementMode.Bottom };
        void Add(string header, bool check, Action act, bool enabled = true)
        {
            var item = new MenuItem { Header = header, IsChecked = check, IsEnabled = enabled };
            item.Click += (_, _) => act();
            menu.Items.Add(item);
        }
        foreach (var p in Profile.All()) Add(p.DisplayName, p.Id == _profile.Id, () => SwitchProfile(p.Id));
        menu.Items.Add(new Separator());
        Add(L.NewProfile, false, () => { if (AskText(L.NewProfile, L.ProfileName, "") is { } name) OpenProfile(Profile.Create(name)); });
        Add(L.DuplicateProfile, false, () => { if (AskText(L.DuplicateProfile, L.ProfileName, _profile.DisplayName + " 2") is { } name) { _profile.Save(); OpenProfile(Profile.Create(name, _profile)); } });
        Add(L.RenameProfile, false, () =>
        {
            if (AskText(L.RenameProfile, L.ProfileName, _profile.DisplayName) is not { } name) return;
            _profile.Name = name;
            SaveProfile();
            BuildPageButtons();
        });
        Add(L.DeleteProfile, false, () =>
        {
            if (MessageBox.Show(this, L.F(L.ConfirmDeleteProfile, _profile.DisplayName), "CyberAxon Desk", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            var gone = _profile;
            OpenProfile(Profile.Load(""));
            try { gone.Delete(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { ShowToast(L.F(L.ErrSave, ex.Message), true); }
        }, enabled: _profile.Id.Length > 0); // the main profile stays
        menu.IsOpen = true;
    }

    /// <summary>From a key (or the menu): the profile with that id, or the next one in the list when null.</summary>
    public void SwitchProfile(string? id)
    {
        if (id == null)
        {
            var all = Profile.All();
            int i = all.FindIndex(p => p.Id == _profile.Id);
            id = all[(i + 1) % all.Count].Id;
        }
        if (id == _profile.Id) return;
        SaveProfile();
        OpenProfile(Profile.Load(id));
    }

    void OpenProfile(Profile profile)
    {
        _profile = profile;
        _settings.ActiveProfile = profile.Id;
        _settings.Save();
        Log.Info("Profile switched");
        PageChanged(0);
        ShowToast(L.F(L.ProfileSwitched, profile.DisplayName));
    }

    /// <summary>A small themed box asking for one line of text; null when cancelled or left empty.</summary>
    string? AskText(string title, string label, string initial)
    {
        var box = new TextBox { Text = initial, MinWidth = 280, Margin = new Thickness(0, 6, 0, 14) };
        var ok = new Button { Content = L.Ok, Style = (Style)FindResource("PrimaryBtn"), IsDefault = true, Margin = new Thickness(8, 0, 0, 0), MinWidth = 80 };
        var cancel = new Button { Content = L.Cancel, Style = (Style)FindResource("SecondaryBtn"), IsCancel = true, MinWidth = 80 };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        var content = new StackPanel { Margin = new Thickness(20) };
        content.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("Label") });
        content.Children.Add(box);
        content.Children.Add(buttons);
        var dialog = new Window
        {
            Title = title, Owner = this, Content = content, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, Background = (Brush)FindResource("Bg"),
            Foreground = (Brush)FindResource("Text"), FontFamily = (FontFamily)FindResource("Body"), FlowDirection = FlowDirection,
        };
        ok.Click += (_, _) => dialog.DialogResult = true;
        dialog.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        if (dialog.ShowDialog() != true) return null;
        var name = box.Text.Trim();
        return name.Length > 0 ? name[..Math.Min(name.Length, 40)] : null;
    }

    /// <summary>Links the page on show to a program (chosen as its .exe), or removes the link.</summary>
    void PageApp_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = PageAppButton, Placement = PlacementMode.Bottom };
        var choose = new MenuItem { Header = L.PageAppChoose };
        choose.Click += (_, _) =>
        {
            var dlg = new OpenFileDialog { Filter = L.ExeFilter, DereferenceLinks = true };
            if (dlg.ShowDialog(this) != true) return;
            CurrentPage.App = Path.GetFileName(dlg.FileName);
            SaveProfile();
            BuildPageButtons();
            ShowToast(L.F(L.PageAppSet, _page + 1, Path.GetFileNameWithoutExtension(dlg.FileName)));
        };
        menu.Items.Add(choose);
        if (CurrentPage.App != null)
        {
            var clear = new MenuItem { Header = L.PageAppRemove };
            clear.Click += (_, _) => { CurrentPage.App = null; SaveProfile(); BuildPageButtons(); };
            menu.Items.Add(clear);
        }
        menu.IsOpen = true;
    }

    void AddPage_Click(object sender, RoutedEventArgs e)
    {
        _profile.Pages.Add(new KeyPage());
        PageChanged(_profile.Pages.Count - 1);
    }

    void RemovePage_Click(object sender, RoutedEventArgs e)
    {
        if (_profile.Pages.Count <= 1) return;
        if (CurrentPage.Keys.Any(k => k != null) &&
            MessageBox.Show(this, L.F(L.ConfirmRemovePage, _page + 1), "CyberAxon Desk", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _profile.Pages.RemoveAt(_page);
        PageChanged(Math.Max(0, _page - 1));
    }

    // ---- ActionRunner.IHost -------------------------------------------------------------------------

    public void GoToPage(int index, bool relative)
    {
        int n = _profile.Pages.Count;
        int target = relative ? ((_page + index) % n + n) % n : index;
        if (target < 0 || target >= n || target == _page) return;
        RememberPage(_page);
        _autoFrom = null;
        _page = target;
        RenderPage();
    }

    public void ShowScreen(ScreenMode mode) => SelectTab(mode);

    public void Report(string message) => ShowToast(message);

    /// <summary>Moves the brightness slider, which saves the value and sends it to the D3 (as dragging it does).</summary>
    public void AdjustBrightness(int delta) =>
        BrightnessSlider.Value = Math.Clamp(ActiveBrightness + delta, (int)BrightnessSlider.Minimum, (int)BrightnessSlider.Maximum);

    public (string Address, int Port, string Password) ObsConnection => (_settings.ObsAddress, _settings.ObsPort, Secret.Unprotect(_settings.ObsPassword));

    // ---- touches on the device -------------------------------------------------------------------

    /// <summary>
    /// A tap on the device: run the action (a long press runs the key's long-press action when it has one, else the
    /// same action) and flash the pressed look on the key and in the app.
    /// </summary>
    async void OnDeviceKey(int index, bool longPress)
    {
        if (WakeFromIdle()) { EndOfRepeat(index); return; } // dark after the idle time-out: this touch only wakes it
        if (EndOfRepeat(index)) return; // held volume key: it already ran while held
        var key = CurrentPage.Keys[index];
        if (key == null) return;
        _deviceCells[index].Background = (Brush)FindResource("Neon");
        var run = _runner.Run(key, longPress);
        await Try(_device.ShowKey(index, KeyRenderer.DeviceImage(key, pressed: true, face: FaceOf(key))));
        await Task.Delay(120);
        await Try(_device.ShowKey(index, _keyJpegs[index]));
        _deviceCells[index].Background = _selected == index ? (Brush)FindResource("NeonSoft") : Brushes.Transparent;
        await run;
        if (LiveKeys.NeedsObs(key)) await PollObs(); // show the new on/off state now, not at the next poll
    }

    /// <summary>The user swiped to another screen on the device: follow it, and give the keys back their icons.</summary>
    async void OnDeviceMode(ScreenMode mode)
    {
        WakeFromIdle(); // a swipe on the dark screen lights it again
        _followingDevice = true;
        SelectTab(mode);
        _followingDevice = false;
        UpdateStatus();
        if (mode == ScreenMode.Keys) await Try(_device.RefreshKeys());
    }

    // ---- shared helpers -----------------------------------------------------------------------------

    void SetUploading(bool on)
    {
        _uploading = on;
        UpdateStatus();
    }

    void FileDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) && _device.State == LinkState.Connected && !_uploading ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    static string? DroppedFile(DragEventArgs e) => (e.Data.GetData(DataFormats.FileDrop) as string[])?.FirstOrDefault();

    static BitmapSource? LoadUnlocked(string path)
    {
        try { return ScreenImage.Load(path); }
        catch (Exception e) when (e is IOException or NotSupportedException) { return null; }
    }

    void ShowToast(string message, bool warning = false)
    {
        ToastText.Text = message;
        ToastGlyph.Text = warning ? "" : "";
        ToastGlyph.Foreground = (Brush)FindResource(warning ? "Warn" : "Neon");
        Toast.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    /// <summary>Runs a device operation and reports a failure instead of crashing.</summary>
    async Task Try(Task t)
    {
        try { await t; }
        catch (Exception e) when (e is IOException or OperationCanceledException or UnauthorizedAccessException) { ShowToast(e.Message, true); }
    }

    // ---- window ------------------------------------------------------------------------------------

    UpdateInfo? _update;

    public void Settings_Click(object? sender, RoutedEventArgs? e)
    {
        Show();
        Activate();
        new SettingsWindow(_settings, _update) { Owner = this }.ShowDialog();
        UpdateCloseTip();
        _device.LongPress = TouchTracker.Allowed(_settings.LongPressMs);
        CheckNight(); // night hours may have been changed
        ShowInspector(); // the long-press hint names the time
    }

    /// <summary>The close button says what it does: hide to the notification area, or exit (Settings).</summary>
    void UpdateCloseTip()
    {
        var tip = _settings.CloseToTray ? L.CloseToTray : L.CloseAndQuit;
        CloseButton.ToolTip = tip;
        AutomationPropertiesHelper.SetName(CloseButton, tip);
    }

    void ShowWhatsNewOnce()
    {
        var current = UpdateCheck.Current;
        var seen = _settings.LastSeenVersion;
        if (seen == current.ToString(3)) return;
        _settings.LastSeenVersion = current.ToString(3);
        _settings.Save();
        if (WhatsNewWindow.ShouldShow(seen, current)) new WhatsNewWindow(current, L.NotesSince(seen, current)) { Owner = this }.ShowDialog();
    }

    /// <summary>At most once a day, if allowed in Settings: a newer release lights a dot on the gear and is announced once.</summary>
    async void CheckForUpdateInBackground()
    {
        if (!_settings.CheckForUpdates || _settings.LastUpdateCheck is { } last && DateTime.Now - last < TimeSpan.FromHours(20)) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(20)); // not while Windows is still starting everything else
            var found = await UpdateCheck.FindNewer();
            _settings.LastUpdateCheck = DateTime.Now;
            _settings.Save();
            Log.Info(found == null ? "Update check: up to date" : $"Update check: {found.Tag} available");
            if (found == null) return;
            _update = found;
            UpdateDot.Visibility = Visibility.Visible;
            ((App)Application.Current).AnnounceUpdate(found);
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or InvalidOperationException)
        {
            Log.Warn("Update check failed: " + ex.Message); // offline is normal: try again next start
        }
    }

    void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Maximize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!ExitRequested && !_settings.CloseToTray)
        {
            // Settings → "closing the window keeps the app running" is off: closing quits (nothing is sent to the D3).
            Log.Info("Window closed: quitting");
            ExitRequested = true;
            Dispatcher.BeginInvoke(() => Application.Current.Shutdown());
        }
        if (!ExitRequested)
        {
            // The window goes to the notification area: the keys keep working.
            e.Cancel = true;
            Hide();
            ((App)Application.Current).HintTray();
            return;
        }
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        StopLiveFeatures();
        _device.Dispose();
        base.OnClosed(e);
    }
}

/// <summary>Runs work that builds WPF bitmaps on its own STA thread, off the UI thread.</summary>
static class Sta
{
    public static Task<T> Run<T>(Func<T> work)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var t = new Thread(() =>
        {
            try { tcs.SetResult(work()); }
            catch (Exception e) { tcs.SetException(e); }
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        return tcs.Task;
    }
}

static class AutomationPropertiesHelper
{
    public static void SetName(DependencyObject o, string name) => System.Windows.Automation.AutomationProperties.SetName(o, name);
}
