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

/// <summary>The action list on the right: groups that fold, drag or double-click (or Enter) to put an action on a key.</summary>
public partial class MainWindow
{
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
        title.Children.Add(new TextBlock { Text = cat.Glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 14, Foreground = (Brush)FindResource("Accent"), VerticalAlignment = VerticalAlignment.Center });
        title.Children.Add(new TextBlock { Text = cat.Name.ToUpperInvariant(), Style = (Style)FindResource("Section"), Margin = new Thickness(8, 0, 0, 0) });
        if (!open) title.Children.Add(new TextBlock { Text = count.ToString(), Style = (Style)FindResource("Hint"), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(title);
        header.Child = row;
        AutomationPropertiesHelper.SetName(header, cat.Name);
        if (searching) return header;
        header.MouseEnter += (_, _) => header.Background = (Brush)FindResource("Hover");
        header.MouseLeave += (_, _) => header.Background = Brushes.Transparent;
        void Toggle()
        {
            if (!_settings.CollapsedCategories.Remove(cat.Id)) _settings.CollapsedCategories.Add(cat.Id);
            _settings.Save();
            BuildLibrary(Search.Text.Trim());
            // Keep the keyboard on the same group after the list is rebuilt.
            LibraryList.Children.OfType<FrameworkElement>().FirstOrDefault(h => (string?)h.Tag == cat.Id)?.Focus();
        }
        header.Tag = cat.Id;
        header.Focusable = true;
        header.FocusVisualStyle = (Style)FindResource("FocusRing");
        System.Windows.Automation.AutomationProperties.SetHelpText(header, open ? L.Collapse : L.Expand);
        header.MouseLeftButtonUp += (_, _) => Toggle();
        header.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Space) { Toggle(); e.Handled = true; } };
        return header;
    }

    FrameworkElement LibraryItem(ActionDef a)
    {
        var row = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 7, 8, 7), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = L.DragOrDoubleClick,
                               Focusable = true, FocusVisualStyle = (Style)FindResource("FocusRing") };
        AutomationPropertiesHelper.SetName(row, a.Name);
        System.Windows.Automation.AutomationProperties.SetHelpText(row, L.EnterAssigns);
        // Keyboard: Enter puts the action on the selected key, as a double-click does.
        row.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            if (_selected is int k) Assign(k, a); else ShowToast(L.SelectKeyFirst, true);
            e.Handled = true;
        };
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
}
