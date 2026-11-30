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
    readonly Profile _profile = Profile.Load();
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
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(L.Ietf);
        LangCode.Text = L.Code.ToUpperInvariant();
        VersionText.Text = L.F(L.VersionLine, typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "");

        _brightnessDebounce.Tick += async (_, _) => { _brightnessDebounce.Stop(); if (_device is { } d) await Try(d.SetBrightness(_settings.Brightness)); };
        D3Transport.ExtraIds = _settings.ExtraDeviceIds();
        _device = new D3Device(_settings.StartMode) { PortsLeft = _settings.PortsLeft, Brightness = _settings.Brightness, KeyImage = i => _keyJpegs[i] };
        _runner = new ActionRunner(this);
        _device.StateChanged += () => Dispatcher.BeginInvoke(UpdateStatus);
        _device.KeyTapped += i => Dispatcher.BeginInvoke(() => OnDeviceKey(i));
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
        AutoStart.IsChecked = AppSettings.StartsWithWindows;
        BrightnessSlider.Value = _settings.Brightness;
        BrightnessValue.Text = $"{_settings.Brightness} %";
        (_settings.StartMode switch { ScreenMode.Keys => TabKeys, ScreenMode.Gif => TabGif, _ => TabSaver }).IsChecked = true;
        LoadGifPreview();
        UpdateStatus();
        _loading = false;
        // Only now: the key icons above must exist before the first connection sends them.
        bool offline = Environment.GetCommandLineArgs().Any(a => a.StartsWith("--screenshot=", StringComparison.OrdinalIgnoreCase) || a.StartsWith("--export-saver=", StringComparison.OrdinalIgnoreCase));
        if (!offline) _device.Start();

        _refreshDebounce.Tick += async (_, _) => { _refreshDebounce.Stop(); await Try(_device.RefreshKeys()); };
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); Toast.Visibility = Visibility.Collapsed; };
        _watch.Tick += (_, _) => CheckRayCue();
        _watch.Start();
        CheckRayCue();
        _gifTimer.Tick += (_, _) => NextGifFrame();
        StateChanged += (_, _) => MaxButton.Content = WindowState == WindowState.Maximized ? "" : "";
        ContentRendered += (_, _) => SaveScreenshotIfAsked();
    }

    /// <summary>"--screenshot=file.png [--tab=keys|saver|gif] [--select=n]": renders the window to a picture and quits (docs, checks).</summary>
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
        await Task.Delay(2500);
        UpdateLayout();
        var shot = ScreenImage.Render(Root, (int)Root.ActualWidth, (int)Root.ActualHeight);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Background, null, new Rect(0, 0, shot.Width, shot.Height));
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

    /// <summary>Follows the slider on the device as it moves, a few times a second; saves the value.</summary>
    void Brightness_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (BrightnessValue == null) return;
        int v = (int)Math.Round(e.NewValue);
        BrightnessValue.Text = $"{v} %";
        if (_loading || v == _settings.Brightness) return;
        _settings.Brightness = v;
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

    void AutoStart_Click(object sender, RoutedEventArgs e)
    {
        try { AppSettings.StartsWithWindows = AutoStart.IsChecked == true; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException or System.Runtime.InteropServices.COMException) { ShowToast(ex.Message, true); }
        AutoStart.IsChecked = AppSettings.StartsWithWindows;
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
            tile.MouseEnter += (_, _) => { if (_selected != index) tile.BorderBrush = (Brush)FindResource("LineStrong"); };
            tile.MouseLeave += (_, _) => PaintSelection();
            tile.DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(typeof(ActionDef)) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            tile.Drop += (_, e) => { if (e.Data.GetData(typeof(ActionDef)) is ActionDef a) Assign(index, a); };
            tile.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Space) Select(index); };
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
        _keyJpegs[i] = KeyRenderer.DeviceImage(key);
        var grid = (Grid)_keyTiles[i].Child;
        grid.Children.Clear();
        if (key == null)
        {
            grid.Children.Add(new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1.2), BorderBrush = (Brush)FindResource("Line") });
            grid.Children.Add(new TextBlock { Text = "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 18, Foreground = (Brush)FindResource("Faint"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            ((Image)_deviceCells[i].Child).Source = null;
        }
        else
        {
            var img = KeyRenderer.Draw(key, 216);
            grid.Children.Add(new Image { Source = img, Stretch = Stretch.Uniform, Margin = new Thickness(3) });
            ((Image)_deviceCells[i].Child).Source = KeyRenderer.Draw(key, 64);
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
            rb.Checked += (_, _) => { if (_page != page) { _page = page; RenderPage(); } };
            PageButtons.Children.Add(rb);
        }
        RemovePageButton.IsEnabled = _profile.Pages.Count > 1;
    }

    void AddPage_Click(object sender, RoutedEventArgs e)
    {
        _profile.Pages.Add(new KeyPage());
        _page = _profile.Pages.Count - 1;
        _selected = null;
        SaveProfile();
        RenderPage();
    }

    void RemovePage_Click(object sender, RoutedEventArgs e)
    {
        if (_profile.Pages.Count <= 1) return;
        if (CurrentPage.Keys.Any(k => k != null) &&
            MessageBox.Show(this, L.F(L.ConfirmRemovePage, _page + 1), "CyberAxon Desk", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _profile.Pages.RemoveAt(_page);
        _page = Math.Max(0, _page - 1);
        _selected = null;
        SaveProfile();
        RenderPage();
    }

    // ---- ActionRunner.IHost -------------------------------------------------------------------------

    public void GoToPage(int index, bool relative)
    {
        int n = _profile.Pages.Count;
        int target = relative ? ((_page + index) % n + n) % n : index;
        if (target < 0 || target >= n || target == _page) return;
        _page = target;
        RenderPage();
    }

    public void ShowScreen(ScreenMode mode) => SelectTab(mode);

    public void Report(string message) => ShowToast(message);

    public (string Address, int Port, string Password) ObsConnection => (_settings.ObsAddress, _settings.ObsPort, Secret.Unprotect(_settings.ObsPassword));

    // ---- touches on the device -------------------------------------------------------------------

    /// <summary>A tap on the device: run the action and flash the pressed look on the key and in the app.</summary>
    async void OnDeviceKey(int index)
    {
        var key = CurrentPage.Keys[index];
        if (key == null) return;
        _deviceCells[index].Background = (Brush)FindResource("Neon");
        var run = _runner.Run(key);
        await Try(_device.ShowKey(index, KeyRenderer.DeviceImage(key, pressed: true)));
        await Task.Delay(120);
        await Try(_device.ShowKey(index, _keyJpegs[index]));
        _deviceCells[index].Background = _selected == index ? (Brush)FindResource("NeonSoft") : Brushes.Transparent;
        await run;
    }

    /// <summary>The user swiped to another screen on the device: follow it, and give the keys back their icons.</summary>
    async void OnDeviceMode(ScreenMode mode)
    {
        _followingDevice = true;
        SelectTab(mode);
        _followingDevice = false;
        UpdateStatus();
        if (mode == ScreenMode.Keys) await Try(_device.RefreshKeys());
    }

    // ---- library -----------------------------------------------------------------------------------

    void BuildLibrary(string filter = "")
    {
        LibraryList.Children.Clear();
        foreach (var cat in ActionCatalog.Categories)
        {
            var actions = cat.Actions.Where(a => !a.StepOnly && (filter.Length == 0 || a.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase))).ToList();
            if (actions.Count == 0) continue;
            // While searching every group is open, so a match is never hidden in a folded one.
            bool open = filter.Length > 0 || !_settings.CollapsedCategories.Contains(cat.Id);
            LibraryList.Children.Add(CategoryHeader(cat, open, actions.Count, first: LibraryList.Children.Count == 0, searching: filter.Length > 0));
            if (open) foreach (var a in actions) LibraryList.Children.Add(LibraryItem(a));
        }
    }

    /// <summary>A group title that folds and unfolds its actions; the choice is kept in settings.json.</summary>
    FrameworkElement CategoryHeader(ActionCategory cat, bool open, int count, bool first, bool searching)
    {
        var header = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(4, 6, 6, 6), Margin = new Thickness(0, first ? 0 : 8, 0, 2),
            Background = Brushes.Transparent, Cursor = searching ? null : Cursors.Hand, ToolTip = searching ? null : (open ? L.Collapse : L.Expand) };
        var row = new DockPanel();
        var chevron = new TextBlock { Text = open ? "" : "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 9,
            Foreground = (Brush)FindResource("Faint"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0) };
        DockPanel.SetDock(chevron, Dock.Right);
        row.Children.Add(chevron);
        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(new TextBlock { Text = cat.Glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 12, Foreground = (Brush)FindResource("Faint"), VerticalAlignment = VerticalAlignment.Center });
        title.Children.Add(new TextBlock { Text = cat.Name.ToUpperInvariant(), Style = (Style)FindResource("Section"), Margin = new Thickness(8, 0, 0, 0) });
        if (!open) title.Children.Add(new TextBlock { Text = count.ToString(), Style = (Style)FindResource("Hint"), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(title);
        header.Child = row;
        AutomationPropertiesHelper.SetName(header, cat.Name);
        if (searching) return header;
        header.MouseEnter += (_, _) => header.Background = (Brush)FindResource("Hover");
        header.MouseLeave += (_, _) => header.Background = Brushes.Transparent;
        header.MouseLeftButtonUp += (_, _) =>
        {
            if (!_settings.CollapsedCategories.Remove(cat.Id)) _settings.CollapsedCategories.Add(cat.Id);
            _settings.Save();
            BuildLibrary(Search.Text.Trim());
        };
        return header;
    }

    FrameworkElement LibraryItem(ActionDef a)
    {
        var row = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 7, 8, 7), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = L.DragOrDoubleClick };
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(new Border
        {
            Width = 28, Height = 28, CornerRadius = new CornerRadius(7), Background = (Brush)FindResource("Raised"),
            BorderBrush = (Brush)FindResource("Line"), BorderThickness = new Thickness(1),
            Child = new TextBlock { Text = a.Glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        });
        sp.Children.Add(new TextBlock { Text = a.Name, Margin = new Thickness(11, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        row.Child = sp;
        row.MouseEnter += (_, _) => row.Background = (Brush)FindResource("Hover");
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
        Point start = default;
        row.PreviewMouseLeftButtonDown += (_, e) =>
        {
            start = e.GetPosition(this);
            if (e.ClickCount == 2 && _selected is int k) { Assign(k, a); e.Handled = true; }
        };
        row.MouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            var d = e.GetPosition(this) - start;
            if (Math.Abs(d.X) + Math.Abs(d.Y) < 6) return;
            DragDrop.DoDragDrop(row, new DataObject(typeof(ActionDef), a), DragDropEffects.Copy);
        };
        return row;
    }

    void Search_Changed(object sender, TextChangedEventArgs e)
    {
        SearchPlaceholder.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        BuildLibrary(Search.Text.Trim());
    }

    // ---- key editor --------------------------------------------------------------------------------

    void ShowInspector()
    {
        var key = _selected is int s ? CurrentPage.Keys[s] : null;
        InspectorEmpty.Text = _selected == null ? L.SelectKeyHint : L.EmptyKeyHint;
        InspectorEmpty.Visibility = key == null ? Visibility.Visible : Visibility.Collapsed;
        InspectorBody.Visibility = key == null ? Visibility.Collapsed : Visibility.Visible;
        if (key == null) return;

        var def = ActionCatalog.Find(key.Kind);
        InspectorGlyph.Text = def?.Glyph ?? "";
        InspectorTitle.Text = def?.Name ?? key.Kind;
        InspectorCategory.Text = L.F(L.KeyOnPage, _selected!.Value + 1, _page + 1);
        InspectorPreview.Source = KeyRenderer.Draw(key, 192);
        ResetIconButton.Visibility = key.Image == null ? Visibility.Collapsed : Visibility.Visible;

        InspectorFields.Children.Clear();
        InspectorFields.Children.Add(Field(L.KeyLabel, MakeTextBox(key.Title, v => { key.Title = v.Trim(); Changed(); }, L.KeyLabelPlaceholder)));
        if (def != null) foreach (var p in def.Params) InspectorFields.Children.Add(ParamEditor(key, p));
        if (def?.IsContainer == true) InspectorFields.Children.Add(StepsEditor(key, def));
        bool usesObs = def?.Category == ActionCatalog.Obs || key.Steps?.Any(s => ActionCatalog.Find(s.Kind)?.Category == ActionCatalog.Obs) == true;
        if (usesObs) InspectorFields.Children.Add(ObsConnectionEditor());
    }

    /// <summary>Where OBS listens; shared by every OBS key, saved in settings.json (password encrypted).</summary>
    FrameworkElement ObsConnectionEditor()
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = L.ObsConnectionHint, Style = (Style)FindResource("Hint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
        var address = Field(L.ObsAddress, MakeTextBox(_settings.ObsAddress, v => { _settings.ObsAddress = v.Trim().Length > 0 ? v.Trim() : "127.0.0.1"; _settings.Save(); }));
        var port = Field(L.ObsPort, MakeTextBox(_settings.ObsPort.ToString(), v =>
        {
            if (int.TryParse(v.Trim(), out int n) && n is > 0 and < 65536) { _settings.ObsPort = n; _settings.Save(); }
            else ShowToast(L.ErrNumber, true);
        }));
        Grid.SetColumn(port, 2);
        grid.Children.Add(address);
        grid.Children.Add(port);
        panel.Children.Add(grid);
        panel.Children.Add(Field(L.ObsPassword, MakePasswordBox(_settings.ObsPassword, clear => { _settings.ObsPassword = Secret.Protect(clear); _settings.Save(); })));
        var test = new Button { Content = L.ObsTest, Style = (Style)FindResource("SecondaryBtn"), HorizontalAlignment = HorizontalAlignment.Left };
        test.Click += async (_, _) =>
        {
            test.IsEnabled = false;
            try
            {
                var (a, p, pw) = ObsConnection;
                var info = await ObsClient.Request(a, p, pw, "GetVersion");
                ShowToast(L.F(L.ObsConnected, (string?)info?["obsVersion"] ?? "?"));
            }
            catch (ObsException ex) { ShowToast(ex.Message, true); }
            catch (OperationCanceledException) { ShowToast(L.ObsUnreachable, true); }
            catch (System.Security.Cryptography.CryptographicException) { ShowToast(L.PasswordUnreadable, true); }
            finally { test.IsEnabled = true; }
        };
        panel.Children.Add(test);
        return Field(L.ObsConnectionTitle, panel);
    }

    /// <summary>A key setting changed: save, redraw it and its preview, send it to the device.</summary>
    void Changed()
    {
        if (_selected is not int s) return;
        SaveProfile(s);
        if (CurrentPage.Keys[s] is { } k) InspectorPreview.Source = KeyRenderer.Draw(k, 192);
    }

    FrameworkElement Field(string label, UIElement editor)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        sp.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("Label"), Margin = new Thickness(0, 0, 0, 5) });
        sp.Children.Add(editor);
        return sp;
    }

    TextBox MakeTextBox(string value, Action<string> commit, string? placeholder = null, bool multiline = false)
    {
        var tb = new TextBox { Text = value, AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, MinHeight = multiline ? 70 : 0 };
        if (placeholder != null) tb.ToolTip = placeholder;
        tb.LostKeyboardFocus += (_, _) => { if (tb.Text != value) { value = tb.Text; commit(value); } };
        tb.KeyDown += (_, e) => { if (e.Key == Key.Enter && !multiline) { value = tb.Text; commit(value); } };
        return tb;
    }

    FrameworkElement ParamEditor(KeyConfig key, ParamDef p)
    {
        var editor = ParamControl(key, p);
        if (p.Hint == null || editor is not StackPanel field) return editor;
        field.Children.Add(new TextBlock { Text = p.Hint, Style = (Style)FindResource("Hint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) });
        return field;
    }

    /// <summary>A button showing the current choice; a click opens the (themed) menu of the others.</summary>
    Button ChoiceButton(string current, IEnumerable<(string Label, Action Pick)> options)
    {
        var b = new Button { Style = (Style)FindResource("SecondaryBtn"), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var content = new DockPanel();
        var chevron = new TextBlock { Text = "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 9, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        DockPanel.SetDock(chevron, Dock.Right);
        content.Children.Add(chevron);
        content.Children.Add(new TextBlock { Text = current, TextTrimming = TextTrimming.CharacterEllipsis });
        b.Content = content;
        var list = options.ToList();
        b.Click += (_, _) =>
        {
            var menu = new ContextMenu { PlacementTarget = b, Placement = PlacementMode.Bottom, MinWidth = b.ActualWidth };
            foreach (var (label, pick) in list)
            {
                var item = new MenuItem { Header = label };
                item.Click += (_, _) => pick();
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        };
        return b;
    }

    PasswordBox MakePasswordBox(string stored, Action<string> commitClear)
    {
        // The real password is never put back on screen: the box shows dots of a placeholder when one is saved.
        const string Saved = "••••••••";
        var box = new PasswordBox { Password = stored.Length > 0 ? Saved : "" };
        box.LostKeyboardFocus += (_, _) => { if (box.Password != Saved) commitClear(box.Password); };
        return box;
    }

    FrameworkElement ParamControl(KeyConfig key, ParamDef p)
    {
        void Set(string v) { key.Args[p.Name] = v; Changed(); }
        string value = key.Arg(p.Name);
        switch (p.Type)
        {
            case ParamType.Shortcut:
                var sc = new TextBox { Text = value, IsReadOnly = true, Cursor = Cursors.Hand, ToolTip = L.PressShortcut };
                sc.PreviewKeyDown += (_, e) =>
                {
                    var k = e.Key == Key.System ? e.SystemKey : e.Key;
                    if (k is Key.Tab) return;
                    e.Handled = true;
                    var text = NativeInput.Describe(Keyboard.Modifiers, k);
                    sc.Text = text;
                    if (!text.EndsWith("Ctrl") && !text.EndsWith("Shift") && !text.EndsWith("Alt") && !text.EndsWith("Win")) Set(text);
                };
                return Field(p.Label + " · " + L.PressShortcut, sc);
            case ParamType.Program:
            case ParamType.Sound:
                var row = new DockPanel();
                var browse = new Button { Content = L.Browse, Style = (Style)FindResource("SecondaryBtn"), Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(12, 7, 12, 7) };
                DockPanel.SetDock(browse, Dock.Right);
                var path = MakeTextBox(value, Set);
                browse.Click += (_, _) =>
                {
                    var dlg = new OpenFileDialog { Filter = p.Type == ParamType.Sound ? L.SoundFilter : L.ProgramFilter, DereferenceLinks = false };
                    if (dlg.ShowDialog(this) == true) { path.Text = dlg.FileName; Set(dlg.FileName); }
                };
                row.Children.Add(browse);
                row.Children.Add(path);
                return Field(p.Label, row);
            case ParamType.MultilineText:
                return Field(p.Label, MakeTextBox(value, Set, multiline: true));
            case ParamType.Page:
            case ParamType.Milliseconds:
                var num = MakeTextBox(value, v =>
                {
                    if (int.TryParse(v.Trim(), out int n) && n >= (p.Type == ParamType.Page ? 1 : 0)) Set(n.ToString());
                    else ShowToast(L.ErrNumber, true);
                });
                num.Width = 120; num.HorizontalAlignment = HorizontalAlignment.Left;
                return Field(p.Label, num);
            case ParamType.Choice:
                var options = p.Options ?? [];
                var chosen = options.FirstOrDefault(o => o.Value == value) ?? options.FirstOrDefault();
                return Field(p.Label, ChoiceButton(chosen?.Label ?? "", options.Select(o => (o.Label, (Action)(() => { Set(o.Value); ShowInspector(); })))));
            case ParamType.Password:
                return Field(p.Label, MakePasswordBox(value, clear => Set(Secret.Protect(clear))));
            case ParamType.AudioOutput:
            case ParamType.AudioInput:
                IReadOnlyList<AudioDevice> devices;
                try { devices = p.Type == ParamType.AudioOutput ? AudioDevices.Outputs() : AudioDevices.Inputs(); }
                catch (System.Runtime.InteropServices.COMException) { devices = []; }
                var savedName = key.Arg(p.Name + "Name");
                var shown = devices.FirstOrDefault(d => d.Id == value)?.Name
                            ?? (value.Length > 0 ? L.F(L.DeviceDisconnected, savedName) : L.ChooseDevice);
                return Field(p.Label, ChoiceButton(shown, devices.Select(d => (d.Name, (Action)(() =>
                {
                    key.Args[p.Name + "Name"] = d.Name;
                    Set(d.Id);
                    ShowInspector();
                })))));
            default:
                return Field(p.Label, MakeTextBox(value, Set, p.Type == ParamType.Url ? "https://…" : null));
        }
    }

    FrameworkElement StepsEditor(KeyConfig key, ActionDef def)
    {
        key.Steps ??= [];
        bool toggle = def.Id == "flow.toggle";
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = toggle ? L.ToggleHint : L.MultiHint, Style = (Style)FindResource("Hint"), Margin = new Thickness(0, 0, 0, 10) });
        for (int i = 0; i < key.Steps.Count; i++)
        {
            int index = i;
            var step = key.Steps[i];
            var sdef = ActionCatalog.Find(step.Kind);
            var box = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 10, 8, 4), Margin = new Thickness(0, 0, 0, 8), BorderBrush = (Brush)FindResource("Line"), BorderThickness = new Thickness(1) };
            var content = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var tools = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(tools, Dock.Right);
            tools.Children.Add(SmallButton("", L.MoveUp, index > 0, () => { (key.Steps[index - 1], key.Steps[index]) = (key.Steps[index], key.Steps[index - 1]); Changed(); ShowInspector(); }));
            tools.Children.Add(SmallButton("", L.MoveDown, index < key.Steps.Count - 1, () => { (key.Steps[index + 1], key.Steps[index]) = (key.Steps[index], key.Steps[index + 1]); Changed(); ShowInspector(); }));
            tools.Children.Add(SmallButton("", L.Remove, true, () => { key.Steps.RemoveAt(index); Changed(); ShowInspector(); }));
            head.Children.Add(tools);
            var title = new StackPanel { Orientation = Orientation.Horizontal };
            title.Children.Add(new TextBlock { Text = sdef?.Glyph ?? "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 13, Foreground = (Brush)FindResource("Neon"), VerticalAlignment = VerticalAlignment.Center });
            title.Children.Add(new TextBlock { Text = (toggle ? L.F(L.StateN, i + 1) + " · " : $"{i + 1}. ") + (sdef?.Name ?? step.Kind), Margin = new Thickness(9, 0, 0, 0), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            head.Children.Add(title);
            content.Children.Add(head);
            if (sdef != null) foreach (var p in sdef.Params) content.Children.Add(ParamEditor(step, p));
            box.Child = content;
            panel.Children.Add(box);
        }
        if (!toggle || key.Steps.Count < 2)
        {
            var add = new Button { Style = (Style)FindResource("SecondaryBtn"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 0) };
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(new TextBlock { Text = "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
            label.Children.Add(new TextBlock { Text = toggle ? L.AddState : L.AddStep, Margin = new Thickness(8, 0, 0, 0) });
            add.Content = label;
            add.Click += (_, _) =>
            {
                var menu = new ContextMenu { PlacementTarget = add, Placement = PlacementMode.Bottom };
                foreach (var a in ActionCatalog.Categories.SelectMany(c => c.Actions).Where(a => !a.IsContainer && (!a.StepOnly || !toggle)))
                {
                    var item = new MenuItem { Header = a.Name, Icon = new TextBlock { Text = a.Glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 13 } };
                    item.Click += (_, _) => { key.Steps.Add(a.NewKey()); Changed(); ShowInspector(); };
                    menu.Items.Add(item);
                }
                menu.IsOpen = true;
            };
            panel.Children.Add(add);
        }
        return Field(toggle ? L.States : L.Steps, panel);
    }

    Button SmallButton(string glyph, string tip, bool enabled, Action click)
    {
        var b = new Button { Style = (Style)FindResource("GhostBtn"), ToolTip = tip, IsEnabled = enabled, Padding = new Thickness(7, 4, 7, 4),
            Content = new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 11 } };
        AutomationPropertiesHelper.SetName(b, tip);
        b.Click += (_, _) => click();
        return b;
    }

    void KeyImage_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is not int s || CurrentPage.Keys[s] is not { } key) return;
        var dlg = new OpenFileDialog { Filter = L.ImageFilter };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var folder = Path.Combine(AppSettings.DataFolder, "icons");
            var name = Guid.NewGuid().ToString("N")[..12] + ".png";
            var square = ScreenImage.Fill(ScreenImage.Load(dlg.FileName), 216, 216);
            ScreenImage.SavePng(square, Path.Combine(folder, name));
            key.Image = name;
            Changed();
            ShowInspector();
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or ArgumentException)
        {
            ShowToast(L.F(L.ErrImage, ex.Message), true);
        }
    }

    void KeyImageReset_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is not int s || CurrentPage.Keys[s] is not { } key) return;
        key.Image = null;
        Changed();
        ShowInspector();
    }

    void RemoveKey_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is not int s) return;
        CurrentPage.Keys[s] = null;
        SaveProfile(s);
        ShowInspector();
    }

    // ---- screensavers ------------------------------------------------------------------------------

    int _selectedSlot = 1;
    readonly Border[] _slotFrames = new Border[D3Protocol.ScreensaverSlots];
    readonly ProgressBar[] _slotProgress = new ProgressBar[D3Protocol.ScreensaverSlots];
    readonly UIElement[] _slotPlaceholders = new UIElement[D3Protocol.ScreensaverSlots];

    /// <summary>The three slots: click one to select it (the gallery sends to it), or drop a picture on it.</summary>
    void BuildSaverSlots()
    {
        for (int slot = 1; slot <= D3Protocol.ScreensaverSlots; slot++)
        {
            int n = slot;
            var placeholder = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            placeholder.Children.Add(new TextBlock { Text = "\uEB9F", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 26, Foreground = (Brush)FindResource("Faint"), HorizontalAlignment = HorizontalAlignment.Center });
            placeholder.Children.Add(new TextBlock { Text = L.SaverUnknown, Style = (Style)FindResource("Hint"), TextAlignment = TextAlignment.Center, Margin = new Thickness(12, 8, 12, 0) });
            // The picture is the frame's background brush, so the rounded corners clip it.
            var frame = new Border
            {
                Height = 0, CornerRadius = new CornerRadius(14), Background = Brushes.Black, AllowDrop = true, Cursor = Cursors.Hand,
                BorderThickness = new Thickness(2.5), Child = placeholder, Focusable = true,
            };
            AutomationPropertiesHelper.SetName(frame, L.F(L.ScreensaverN, n));
            frame.SizeChanged += (_, e) => { if (e.WidthChanged) frame.Height = e.NewSize.Width * 3 / 4; };
            frame.MouseLeftButtonUp += (_, _) => SelectSlot(n);
            frame.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Space) SelectSlot(n); };
            frame.MouseEnter += (_, _) => { if (_selectedSlot != n) frame.BorderBrush = (Brush)FindResource("LineStrong"); };
            frame.MouseLeave += (_, _) => PaintSlots();
            frame.DragOver += FileDragOver;
            frame.Drop += async (_, e) => { if (DroppedFile(e) is string f && CanSend()) { SelectSlot(n); await UploadScreensaver(n, AddToLibrary(SaverLibrary, f)); } };
            var progress = new ProgressBar { Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Hidden };

            var card = new StackPanel { Margin = new Thickness(8, 0, 8, 0) };
            card.Children.Add(new TextBlock { Text = L.F(L.ScreensaverN, n), Style = (Style)FindResource("Title"), Margin = new Thickness(2, 0, 0, 10) });
            card.Children.Add(frame);
            card.Children.Add(progress);
            _slotFrames[n - 1] = frame; _slotProgress[n - 1] = progress; _slotPlaceholders[n - 1] = placeholder;
            RefreshSlot(n);
            SaverSlots.Children.Add(card);
        }
        PaintSlots();
    }

    void SelectSlot(int n)
    {
        _selectedSlot = n;
        PaintSlots();
        _slotFrames[n - 1].Focus();
    }

    void PaintSlots()
    {
        for (int i = 0; i < _slotFrames.Length; i++)
        {
            bool selected = i + 1 == _selectedSlot;
            _slotFrames[i].BorderBrush = (Brush)FindResource(selected ? "Neon" : "Line");
            _slotFrames[i].Effect = selected ? (Effect)FindResource("NeonGlow") : null;
        }
        SaverGalleryHint.Text = L.F(L.SaverGalleryHint, _selectedSlot);
    }

    void RefreshSlot(int n)
    {
        var file = Path.Combine(SaverFolder, $"slot{n}.png");
        var picture = File.Exists(file) ? LoadUnlocked(file) : null;
        _slotFrames[n - 1].Background = picture != null ? new ImageBrush(picture) { Stretch = Stretch.UniformToFill } : Brushes.Black;
        _slotPlaceholders[n - 1].Visibility = picture == null ? Visibility.Visible : Visibility.Collapsed;
    }

    async Task UploadScreensaver(int slot, string path)
    {
        byte[] jpeg; BitmapSource landscape;
        try
        {
            landscape = await Sta.Run(() => ScreenImage.Fill(ScreenImage.Load(path)));
            jpeg = await Sta.Run(() => ScreenImage.Jpeg(ScreenImage.ForDevice(landscape)));
        }
        catch (Exception e) when (e is IOException or NotSupportedException or ArgumentException or UriFormatException or FileFormatException)
        {
            ShowToast(L.F(L.ErrImage, e.Message), true);
            return;
        }

        var progress = _slotProgress[slot - 1];
        SetUploading(true);
        progress.Value = 0; progress.Visibility = Visibility.Visible;
        try
        {
            await _device.UploadScreensaver(slot, jpeg, new Progress<double>(v => progress.Value = v));
            ScreenImage.SavePng(landscape, Path.Combine(SaverFolder, $"slot{slot}.png"));
            _saverShown = slot;
            RefreshSlot(slot);
            ShowToast(L.F(L.SaverDone, slot));
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or UnauthorizedAccessException)
        {
            ShowToast(L.F(L.ErrUpload, e.Message), true);
        }
        finally
        {
            progress.Visibility = Visibility.Hidden;
            SetUploading(false);
        }
    }

    // ---- galleries: every picture and GIF sent, kept in the data folder to send again in one click ----

    static string SaverLibrary => Path.Combine(AppSettings.DataFolder, "gallery", "screensavers");
    static string GifLibrary => Path.Combine(AppSettings.DataFolder, "gallery", "gif");
    static readonly string[] PictureTypes = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".tif", ".tiff"];

    /// <summary>Copies a file into a gallery (once: identical files share a name) and returns the copy's path.</summary>
    static string AddToLibrary(string folder, string source)
    {
        Directory.CreateDirectory(folder);
        if (Path.GetDirectoryName(Path.GetFullPath(source))!.Equals(Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase)) return source;
        var bytes = File.ReadAllBytes(source);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(bytes))[..12].ToLowerInvariant();
        var target = Path.Combine(folder, hash + Path.GetExtension(source).ToLowerInvariant());
        if (!File.Exists(target)) File.WriteAllBytes(target, bytes);
        File.SetLastWriteTimeUtc(target, DateTime.UtcNow); // most recent first
        return target;
    }

    /// <summary>First use: the gallery starts with what the app has already sent.</summary>
    void SeedGalleries()
    {
        if (!Directory.Exists(SaverLibrary))
            for (int n = 1; n <= D3Protocol.ScreensaverSlots; n++)
                if (File.Exists(Path.Combine(SaverFolder, $"slot{n}.png"))) TryAdd(SaverLibrary, Path.Combine(SaverFolder, $"slot{n}.png"));
        if (!Directory.Exists(GifLibrary) && File.Exists(GifFile)) TryAdd(GifLibrary, GifFile);
        Directory.CreateDirectory(SaverLibrary);
        Directory.CreateDirectory(GifLibrary);

        static void TryAdd(string folder, string file)
        {
            try { AddToLibrary(folder, file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    void BuildGalleries()
    {
        BuildGallery(SaverGallery, SaverLibrary, L.AddPictures, L.ImageFilter, async f => { if (CanSend()) await UploadScreensaver(_selectedSlot, f); });
        BuildGallery(GifGallery, GifLibrary, L.AddGifs, L.GifFilter, async f => { if (CanSend()) await UploadGif(f); });
    }

    void BuildGallery(WrapPanel panel, string folder, string addLabel, string filter, Func<string, Task> send)
    {
        panel.Children.Clear();

        // The add tile, always first
        var add = Tile(null);
        var addContent = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        addContent.Children.Add(new TextBlock { Text = "\uE710", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 18, Foreground = (Brush)FindResource("Muted"), HorizontalAlignment = HorizontalAlignment.Center });
        addContent.Children.Add(new TextBlock { Text = addLabel, Style = (Style)FindResource("Hint"), Margin = new Thickness(0, 7, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
        add.Child = addContent;
        add.Background = Brushes.Transparent;
        add.BorderBrush = (Brush)FindResource("LineStrong");
        add.MouseLeftButtonUp += (_, _) =>
        {
            var dlg = new OpenFileDialog { Filter = filter, Multiselect = true };
            if (dlg.ShowDialog(this) != true) return;
            AddFiles(folder, dlg.FileNames);
        };
        panel.Children.Add(add);

        if (!Directory.Exists(folder)) return;
        foreach (var file in new DirectoryInfo(folder).GetFiles().Where(f => PictureTypes.Contains(f.Extension.ToLowerInvariant())).OrderByDescending(f => f.LastWriteTimeUtc))
        {
            var path = file.FullName;
            var thumb = ScreenImage.LoadThumbnail(path, 256);
            if (thumb == null) continue;
            var tile = Tile(new ImageBrush(thumb) { Stretch = Stretch.UniformToFill });
            tile.ToolTip = L.GallerySendTip;
            tile.MouseLeftButtonUp += async (_, _) => await send(path);
            var remove = new MenuItem { Header = L.RemoveFromGallery, Icon = new TextBlock { Text = "\uE74D", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 12 } };
            remove.Click += (_, _) =>
            {
                try { File.Delete(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ShowToast(e.Message, true); }
                BuildGalleries();
            };
            tile.ContextMenu = new ContextMenu { Items = { remove } };
            panel.Children.Add(tile);
        }
    }

    Border Tile(Brush? picture)
    {
        var tile = new Border
        {
            Width = 136, Height = 102, Margin = new Thickness(5), CornerRadius = new CornerRadius(10), Cursor = Cursors.Hand,
            BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Background = picture ?? Brushes.Black,
        };
        tile.MouseEnter += (_, _) => tile.BorderBrush = (Brush)FindResource("Neon");
        tile.MouseLeave += (_, _) => tile.BorderBrush = tile.Child == null ? Brushes.Transparent : (Brush)FindResource("LineStrong");
        return tile;
    }

    void AddFiles(string folder, IEnumerable<string> files)
    {
        foreach (var f in files)
        {
            try { AddToLibrary(folder, f); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ShowToast(L.F(L.ErrImage, e.Message), true); }
        }
        BuildGalleries();
    }

    void GalleryDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    void SaverGallery_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files) AddFiles(SaverLibrary, files);
    }

    void GifGallery_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files) AddFiles(GifLibrary, files.Where(f => f.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Uploads need the device and one at a time; says why not otherwise.</summary>
    bool CanSend()
    {
        if (_uploading) { ShowToast(L.WaitUpload, true); return false; }
        if (_device.State != LinkState.Connected) { ShowToast(L.ErrDisconnected, true); return false; }
        return true;
    }

    // ---- GIF ---------------------------------------------------------------------------------------

    async void Gif_Drop(object sender, DragEventArgs e)
    {
        if (DroppedFile(e) is string f && CanSend()) await UploadGif(AddToLibrary(GifLibrary, f));
    }

    async Task UploadGif(string path)
    {
        GifVideo.Result video;
        GifStatus.Text = L.Converting;
        try { video = await Sta.Run(() => GifVideo.Build(path)); }
        catch (Exception e) when (e is IOException or NotSupportedException or ArgumentException or InvalidDataException or FileFormatException)
        {
            GifStatus.Text = "";
            ShowToast(L.F(L.ErrImage, e.Message), true);
            return;
        }

        SetUploading(true);
        GifProgress.Value = 0; GifProgress.Visibility = Visibility.Visible;
        GifStatus.Text = L.F(L.Sending, video.Frames, video.DurationMs / 1000.0, video.Mov.Length / 1024);
        try
        {
            await _device.UploadGif(video.Mov, new Progress<double>(v => GifProgress.Value = v));
            Directory.CreateDirectory(Path.GetDirectoryName(GifFile)!);
            if (Path.GetExtension(path).Equals(".gif", StringComparison.OrdinalIgnoreCase)) File.Copy(path, GifFile, overwrite: true);
            else ScreenImage.SavePng(ScreenImage.Fill(ScreenImage.Load(path)), GifFile);
            LoadGifPreview();
            GifStatus.Text = L.GifRestarting;
            ShowToast(L.GifDone);
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or UnauthorizedAccessException)
        {
            GifStatus.Text = "";
            ShowToast(L.F(L.ErrUpload, e.Message), true);
        }
        finally
        {
            GifProgress.Visibility = Visibility.Collapsed;
            SetUploading(false);
        }
    }

    void LoadGifPreview()
    {
        _gifFrames = [];
        if (File.Exists(GifFile))
        {
            try { _gifFrames = GifFrames.Decode(GifFile); }
            catch (Exception e) when (e is IOException or NotSupportedException or ArgumentException or InvalidDataException or FileFormatException) { }
        }
        _gifFrame = 0;
        GifPlaceholder.Visibility = _gifFrames.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        GifPreviewSurface.Background = _gifFrames.Count > 0 ? new ImageBrush(_gifFrames[0].Image) { Stretch = Stretch.UniformToFill } : null;
        GifInfo.Text = _gifFrames.Count == 0 ? L.GifUnknown : L.F(L.GifInfoLine, _gifFrames.Count, _gifFrames.Sum(f => f.DelayMs) / 1000.0);
        _gifTimer.Interval = TimeSpan.FromMilliseconds(_gifFrames.Count > 0 ? _gifFrames[0].DelayMs : 100);
        UpdateDeviceScreen();
    }

    void NextGifFrame()
    {
        if (_gifFrames.Count < 2) return;
        _gifFrame = (_gifFrame + 1) % _gifFrames.Count;
        GifPreviewSurface.Background = new ImageBrush(_gifFrames[_gifFrame].Image) { Stretch = Stretch.UniformToFill };
        if (_device.Mode == ScreenMode.Gif) DeviceScreenImage.Source = _gifFrames[_gifFrame].Image;
        _gifTimer.Interval = TimeSpan.FromMilliseconds(_gifFrames[_gifFrame].DelayMs);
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

    void Language_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = LangButton, Placement = PlacementMode.Bottom };
        void Add(string code, string name)
        {
            var item = new MenuItem { Header = name, IsCheckable = true, IsChecked = _settings.Language == code };
            item.Click += (_, _) =>
            {
                if (_settings.Language == code) return;
                _settings.Language = code;
                _settings.Save();
                ((App)Application.Current).Restart();
            };
            menu.Items.Add(item);
        }
        Add("", L.SystemLanguage);
        Add("it", "Italiano");
        Add("en", "English");
        menu.IsOpen = true;
    }

    void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Maximize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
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
