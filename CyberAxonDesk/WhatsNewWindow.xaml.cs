using System.Diagnostics;
using System.Windows;

namespace CyberAxonDesk;

/// <summary>
/// Shown once, the first time a new version opens its window after an update: what changed, in the app's language.
/// A fresh install does not show it (nothing to compare with); see <see cref="ShouldShow"/>.
/// </summary>
public partial class WhatsNewWindow : Window
{
    public WhatsNewWindow(Version version, IReadOnlyList<string> notes)
    {
        InitializeComponent();
        if (L.RightToLeft) FlowDirection = FlowDirection.RightToLeft;
        Themes.AttachGlass(this);
        Heading.Text = L.F(L.WhatsNewIn, version.ToString(3));
        Notes.ItemsSource = notes;
    }

    /// <summary>
    /// True when the app was updated since the window was last opened and this version has notes to show.
    /// <paramref name="lastSeen"/> is empty for settings written before 0.9.5 (an update from 0.6) and set at first start.
    /// </summary>
    public static bool ShouldShow(string lastSeen, Version current) =>
        lastSeen != current.ToString(3) && L.NotesSince(lastSeen, current).Count > 0;

    void AllNotes_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(UpdateCheck.Repository + "/releases") { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { Log.Warn("Could not open the release page: " + ex.Message); }
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();
}
