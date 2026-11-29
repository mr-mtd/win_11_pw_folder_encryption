using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace FolderVault;

/// <summary>
/// Adds / removes the right-click menu entries for the current user (no admin needed).
/// The installer writes the same keys; this lets the portable .exe do it too.
///
/// On Windows 11 these appear under "Show more options" (or Shift + right-click).
/// </summary>
[SupportedOSPlatform("windows")]
internal static class ShellIntegration
{
    private const string FolderVerbKey = @"Software\Classes\Directory\shell\FolderVault.Encrypt";
    private const string ExtensionKey = @"Software\Classes\.fvault";
    private const string ProgId = "FolderVault.Encrypted";
    private const string ProgIdKey = @"Software\Classes\" + ProgId;

    public static bool IsRegistered()
    {
        using var key = Registry.CurrentUser.OpenSubKey(FolderVerbKey + @"\command");
        return key?.GetValue(null) is string;
    }

    public static void Register()
    {
        string exe = Environment.ProcessPath ?? throw new InvalidOperationException("Can't find FolderVault.exe.");

        using (var verb = Registry.CurrentUser.CreateSubKey(FolderVerbKey))
        {
            verb.SetValue(null, "Encrypt with FolderVault");
            verb.SetValue("Icon", $"\"{exe}\",0");
            using var cmd = verb.CreateSubKey("command");
            cmd.SetValue(null, $"\"{exe}\" encrypt \"%1\"");
        }

        using (var ext = Registry.CurrentUser.CreateSubKey(ExtensionKey))
            ext.SetValue(null, ProgId);

        using (var prog = Registry.CurrentUser.CreateSubKey(ProgIdKey))
        {
            prog.SetValue(null, "FolderVault encrypted folder");
            using (var icon = prog.CreateSubKey("DefaultIcon")) icon.SetValue(null, $"\"{exe}\",0");
            using var open = prog.CreateSubKey(@"shell\open");
            open.SetValue(null, "Decrypt with FolderVault");
            open.SetValue("Icon", $"\"{exe}\",0");
            using var cmd = open.CreateSubKey("command");
            cmd.SetValue(null, $"\"{exe}\" decrypt \"%1\"");
        }

        NotifyShell();
    }

    public static void Unregister()
    {
        Registry.CurrentUser.DeleteSubKeyTree(FolderVerbKey, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(ProgIdKey, throwOnMissingSubKey: false);
        bool extensionIsOurs;
        using (var ext = Registry.CurrentUser.OpenSubKey(ExtensionKey))
            extensionIsOurs = ext?.GetValue(null) as string == ProgId;
        if (extensionIsOurs)
            Registry.CurrentUser.DeleteSubKeyTree(ExtensionKey, throwOnMissingSubKey: false);
        NotifyShell();
    }

    private static void NotifyShell()
    {
        const int SHCNE_ASSOCCHANGED = 0x08000000;
        const uint SHCNF_IDLIST = 0;
        SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
    }

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
}
