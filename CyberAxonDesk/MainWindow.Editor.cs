using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CyberAxonDesk.Device;
using CyberAxonDesk.Keys;
using CyberAxonDesk.Media;
using Microsoft.Win32;

namespace CyberAxonDesk;

/// <summary>The key editor under the grid: label, picture, each action setting, steps, long press, OBS connection.</summary>
public partial class MainWindow
{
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
        InspectorPreview.Source = KeyRenderer.Draw(key, 192, face: FaceOf(key));
        ResetIconButton.Visibility = key.Image == null && key.Glyph == null ? Visibility.Collapsed : Visibility.Visible;

        InspectorFields.Children.Clear();
        InspectorFields.Children.Add(Field(L.KeyLabel, MakeTextBox(key.Title, v => { key.Title = v.Trim(); Changed(); }, L.KeyLabelPlaceholder)));
        InspectorFields.Children.Add(LookEditor(key));
        if (def != null) foreach (var p in def.Params) InspectorFields.Children.Add(ParamEditor(key, p));
        if (def?.IsContainer == true) InspectorFields.Children.Add(StepsEditor(key, def));
        if (key.Kind is "obs.source" or "obs.filter" or "obs.mute" or "obs.studiomode" or "obs.vcam" or "obs.replaytoggle")
            InspectorFields.Children.Add(new TextBlock { Text = L.ObsStateHint, Style = (Style)FindResource("Hint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        if (def?.Category is ActionCatalog.Obs or ActionCatalog.Discord)
            InspectorFields.Children.Add(new TextBlock { Text = L.TestingNotice, Style = (Style)FindResource("Hint"), Foreground = (Brush)FindResource("Warn"),
                                                         TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        if (key.Kind == "live.nowplaying")
            InspectorFields.Children.Add(new TextBlock { Text = L.NowPlayingHint, Style = (Style)FindResource("Hint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        if (key.Kind is "live.stopwatch" or "live.timer")
            InspectorFields.Children.Add(new TextBlock { Text = L.LiveHint, Style = (Style)FindResource("Hint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        if (def?.WhileHeld != true) InspectorFields.Children.Add(HoldEditor(key)); // push-to-talk: holding is the action itself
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
        if (CurrentPage.Keys[s] is { } k) InspectorPreview.Source = KeyRenderer.Draw(k, 192, face: FaceOf(k));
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
            case ParamType.Minutes:
                var num = MakeTextBox(value, v =>
                {
                    if (int.TryParse(v.Trim(), out int n) && n >= (p.Type == ParamType.Milliseconds ? 0 : 1) && (p.Type != ParamType.Minutes || n <= 999)) Set(n.ToString());
                    else ShowToast(L.ErrNumber, true);
                });
                num.Width = 120; num.HorizontalAlignment = HorizontalAlignment.Left;
                return Field(p.Label, num);
            case ParamType.Profile:
            {
                var profiles = Profile.All();
                var current = profiles.FirstOrDefault(pr => pr.Id == value && key.Args.ContainsKey(p.Name));
                return Field(p.Label, ChoiceButton(current?.DisplayName ?? "", profiles.Select(pr => (pr.DisplayName, (Action)(() => { Set(pr.Id); ShowInspector(); })))));
            }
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

    /// <summary>The key's long-press action: none (a long press runs the same action) or one action with its settings.</summary>
    FrameworkElement HoldEditor(KeyConfig key)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = L.F(L.LongPressHint, _settings.LongPressMs / 1000.0), Style = (Style)FindResource("Hint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        if (key.Hold is { } hold)
        {
            var hdef = ActionCatalog.Find(hold.Kind);
            var box = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 10, 8, 4), BorderBrush = (Brush)FindResource("Line"), BorderThickness = new Thickness(1) };
            var content = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var remove = SmallButton("", L.Remove, true, () => { key.Hold = null; Changed(); ShowInspector(); });
            DockPanel.SetDock(remove, Dock.Right);
            head.Children.Add(remove);
            var title = new StackPanel { Orientation = Orientation.Horizontal };
            title.Children.Add(new TextBlock { Text = hdef?.Glyph ?? "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 13, Foreground = (Brush)FindResource("Neon"), VerticalAlignment = VerticalAlignment.Center });
            title.Children.Add(new TextBlock { Text = hdef?.Name ?? hold.Kind, Margin = new Thickness(9, 0, 0, 0), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            head.Children.Add(title);
            content.Children.Add(head);
            if (hdef != null) foreach (var p in hdef.Params) content.Children.Add(ParamEditor(hold, p));
            box.Child = content;
            panel.Children.Add(box);
        }
        else
        {
            var add = new Button { Style = (Style)FindResource("SecondaryBtn"), HorizontalAlignment = HorizontalAlignment.Left, Content = L.AddLongPress };
            add.Click += (_, _) =>
            {
                var menu = new ContextMenu { PlacementTarget = add, Placement = PlacementMode.Bottom };
                foreach (var a in ActionCatalog.Categories.SelectMany(c => c.Actions).Where(a => !a.IsContainer && !a.StepOnly && a.Category != ActionCatalog.Live))
                {
                    var item = new MenuItem { Header = a.Name, Icon = new TextBlock { Text = a.Glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 13 } };
                    item.Click += (_, _) => { key.Hold = a.NewKey(); Changed(); ShowInspector(); };
                    menu.Items.Add(item);
                }
                menu.IsOpen = true;
            };
            panel.Children.Add(add);
        }
        return Field(L.LongPressTitle, panel);
    }

    FrameworkElement StepsEditor(KeyConfig key, ActionDef def)
    {
        key.Steps ??= [];
        // A toggle has two states, a carousel any number; both run one state per press. A multi-action runs all its steps.
        bool toggle = def.Id is "flow.toggle" or "flow.carousel", carousel = def.Id == "flow.carousel";
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = carousel ? L.CarouselHint : toggle ? L.ToggleHint : L.MultiHint, Style = (Style)FindResource("Hint"), Margin = new Thickness(0, 0, 0, 10) });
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
        if (!toggle || carousel || key.Steps.Count < 2)
        {
            var add = new Button { Style = (Style)FindResource("SecondaryBtn"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 0) };
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(new TextBlock { Text = "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
            label.Children.Add(new TextBlock { Text = toggle ? L.AddState : L.AddStep, Margin = new Thickness(8, 0, 0, 0) });
            add.Content = label;
            add.Click += (_, _) =>
            {
                var menu = new ContextMenu { PlacementTarget = add, Placement = PlacementMode.Bottom };
                foreach (var a in ActionCatalog.Categories.SelectMany(c => c.Actions).Where(a => !a.IsContainer && !a.WhileHeld && (!a.StepOnly || !toggle)))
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

    // ---- look: colours, text size, icon from the library -----------------------------------------------

    static readonly string[] TilePalette = ["#C62828", "#EF6C00", "#F9A825", "#2E7D32", "#00838F", "#1565C0", "#5E35B1", "#AD1457", "#4E342E", "#455A64", "#000000", "#ECEFF1"];
    static readonly string[] InkPalette = ["#FFFFFF", "#101412", "#58FF84", "#FFD54F", "#FF8A80", "#82B1FF", "#EA80FC", "#FFAB40"];

    FrameworkElement LookEditor(KeyConfig key)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = L.LookBackground, Style = (Style)FindResource("Hint"), Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(Swatches(TilePalette, key.Background, v => key.Background = v));
        panel.Children.Add(new TextBlock { Text = L.LookInk, Style = (Style)FindResource("Hint"), Margin = new Thickness(0, 8, 0, 4) });
        panel.Children.Add(Swatches(InkPalette, key.TextColor, v => key.TextColor = v));
        panel.Children.Add(new TextBlock { Text = L.LookTextSize, Style = (Style)FindResource("Hint"), Margin = new Thickness(0, 8, 0, 4) });
        (string? Value, string Label)[] sizes = [("small", L.SizeSmall), (null, L.SizeNormal), ("large", L.SizeLarge)];
        var size = ChoiceButton(sizes.First(s => s.Value == key.TextSize).Label,
                                sizes.Select(s => (s.Label, (Action)(() => { key.TextSize = s.Value; Changed(); ShowInspector(); }))));
        size.HorizontalAlignment = HorizontalAlignment.Left;
        size.MinWidth = 140;
        panel.Children.Add(size);
        return Field(L.KeyLook, panel);
    }

    /// <summary>A row of colour swatches, the first being the app's own look (null); the chosen one is outlined.</summary>
    WrapPanel Swatches(string[] palette, string? current, Action<string?> set)
    {
        var row = new WrapPanel();
        foreach (var hex in palette.Prepend(null))
        {
            bool chosen = string.Equals(hex, current, StringComparison.OrdinalIgnoreCase);
            var swatch = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, Focusable = true,
                Background = hex == null ? new SolidColorBrush(Color.FromRgb(0x16, 0x22, 0x1C)) : new SolidColorBrush(KeyRenderer.ParseColor(hex)!.Value),
                BorderThickness = new Thickness(2),
                BorderBrush = chosen ? (Brush)FindResource("Neon") : (Brush)FindResource("Line"),
                ToolTip = hex ?? L.LookDefault,
                Child = hex == null ? new TextBlock { Text = "\uE711", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 10, Foreground = (Brush)FindResource("Faint"),
                                                      HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } : null,
            };
            AutomationPropertiesHelper.SetName(swatch, hex ?? L.LookDefault);
            void Pick() { set(hex); Changed(); ShowInspector(); }
            swatch.MouseLeftButtonUp += (_, _) => Pick();
            swatch.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Space) { Pick(); e.Handled = true; } };
            row.Children.Add(swatch);
        }
        return row;
    }

    /// <summary>"Change icon": a ready-made icon from the library, or the user's own picture.</summary>
    void KeyImage_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = PlacementMode.Bottom };
        var library = new MenuItem { Header = L.IconFromLibrary };
        library.Click += (_, _) => ShowIconLibrary((UIElement)sender);
        var file = new MenuItem { Header = L.IconFromFile };
        file.Click += (_, _) => PickKeyPicture();
        menu.Items.Add(library);
        menu.Items.Add(file);
        menu.IsOpen = true;
    }

    void ShowIconLibrary(UIElement anchor)
    {
        if (_selected is not int s || CurrentPage.Keys[s] is not { } key) return;
        var list = new StackPanel { Margin = new Thickness(12) };
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Right, StaysOpen = false, AllowsTransparency = true };
        foreach (var group in IconLibrary.Groups)
        {
            list.Children.Add(new TextBlock { Text = group.Name, Style = (Style)FindResource("Label"), Margin = new Thickness(2, list.Children.Count == 0 ? 0 : 10, 0, 6) });
            var grid = new WrapPanel { Width = 10 * 38 };
            foreach (char c in group.Glyphs)
            {
                var glyph = c.ToString();
                var b = new Button
                {
                    Style = (Style)FindResource("GhostBtn"), Width = 36, Height = 36, Margin = new Thickness(0, 0, 2, 2), Padding = new Thickness(0),
                    Content = new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 18,
                                              Foreground = (Brush)FindResource(glyph == key.Glyph ? "Neon" : "Text") },
                };
                AutomationPropertiesHelper.SetName(b, $"{group.Name} U+{(int)c:X4}");
                b.Click += (_, _) => { key.Glyph = glyph; key.Image = null; popup.IsOpen = false; Changed(); ShowInspector(); };
                grid.Children.Add(b);
            }
            list.Children.Add(grid);
        }
        popup.Child = new Border
        {
            Background = (Brush)FindResource("Raised"), BorderBrush = (Brush)FindResource("LineStrong"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
            Child = new ScrollViewer { MaxHeight = 460, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list },
        };
        popup.IsOpen = true;
    }

    void PickKeyPicture()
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
            key.Glyph = null;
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
        key.Glyph = null;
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
}
