using System.IO;

namespace CyberAxonDesk;

/// <summary>
/// A small local log for bug reports: CyberAxonData\logs\cyberaxon.log, at most ~512 KB plus one older file (.1).
/// It records what the app and the D3 did (start, connection, uploads, failed actions, unexpected errors), never
/// passwords, typed text or picture names, so it can be attached to an issue as it is. Writing it never throws.
/// Before this existed, a failed start with Windows had to be reconstructed from Windows' own event logs.
/// </summary>
public static class Log
{
    const long MaxBytes = 512 * 1024;
    static readonly object Gate = new();

    public static string Folder => Path.Combine(AppSettings.DataFolder, "logs");
    static string FilePath => Path.Combine(Folder, "cyberaxon.log");

    public static void Info(string message) => Write("INFO ", message);
    public static void Warn(string message) => Write("WARN ", message);

    /// <summary>Logs an error. Returns false so it can sit in an exception filter: catch (Exception e) when (Log.Error(..., e)).</summary>
    public static bool Error(string message, Exception? e = null)
    {
        Write("ERROR", e == null ? message : $"{message}: {e.GetType().Name}: {e.Message}{Environment.NewLine}{e.StackTrace}");
        return false;
    }

    static readonly string Profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>Error messages can carry paths ("Could not find file 'C:\Users\name\…'"): the user folder becomes %USERPROFILE%.</summary>
    static string Scrub(string text) =>
        Profile.Length > 3 ? text.Replace(Profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase) : text;

    static void Write(string level, string message)
    {
        message = Scrub(message);
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                var file = new FileInfo(FilePath);
                if (file.Exists && file.Length > MaxBytes) File.Move(FilePath, FilePath + ".1", overwrite: true);
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} [{Environment.CurrentManagedThreadId}] {message}{Environment.NewLine}");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
