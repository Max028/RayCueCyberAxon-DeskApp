using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace CyberAxonDesk.Keys;

/// <summary>
/// Passwords kept in profile.json and settings.json are encrypted with Windows' DPAPI for the current user: only this
/// Windows account on this PC can read them back (a copied profile shows nothing). Crypt32 through P/Invoke, no packages.
/// </summary>
public static class Secret
{
    const string Prefix = "dpapi:";

    public static string Protect(string plain)
    {
        if (plain.Length == 0) return "";
        return Prefix + Convert.ToBase64String(Transform(Encoding.UTF8.GetBytes(plain), protect: true));
    }

    /// <summary>The clear text, or "" when empty. Throws CryptographicException when made by another account or PC.</summary>
    public static string Unprotect(string stored)
    {
        if (!stored.StartsWith(Prefix, StringComparison.Ordinal)) return "";
        return Encoding.UTF8.GetString(Transform(Convert.FromBase64String(stored[Prefix.Length..]), protect: false));
    }

    static byte[] Transform(byte[] data, bool protect)
    {
        var input = new DATA_BLOB { cbData = data.Length, pbData = Marshal.AllocHGlobal(data.Length) };
        var output = new DATA_BLOB();
        try
        {
            Marshal.Copy(data, 0, input.pbData, data.Length);
            bool ok = protect
                ? CryptProtectData(ref input, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref output)
                : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref output);
            if (!ok) throw new CryptographicException(Marshal.GetLastWin32Error());
            var result = new byte[output.cbData];
            Marshal.Copy(output.pbData, result, 0, output.cbData);
            return result;
        }
        finally
        {
            Marshal.FreeHGlobal(input.pbData);
            if (output.pbData != IntPtr.Zero) LocalFree(output.pbData);
        }
    }

    const int CRYPTPROTECT_UI_FORBIDDEN = 1;

    [StructLayout(LayoutKind.Sequential)]
    struct DATA_BLOB { public int cbData; public IntPtr pbData; }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CryptProtectData(ref DATA_BLOB data, string? description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, ref DATA_BLOB output);

    [DllImport("crypt32.dll", SetLastError = true)]
    static extern bool CryptUnprotectData(ref DATA_BLOB data, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, ref DATA_BLOB output);

    [DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr mem);
}
