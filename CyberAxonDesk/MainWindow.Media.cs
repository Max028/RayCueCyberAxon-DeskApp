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

/// <summary>Screensavers, the galleries of pictures and GIFs, and the GIF upload.</summary>
public partial class MainWindow
{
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
}
