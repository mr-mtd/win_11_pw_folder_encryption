using FolderVault.Crypto;
using FolderVault.UI;

namespace FolderVault;

internal static class Program
{
    /// <summary>
    ///   FolderVault.exe                      opens the main window
    ///   FolderVault.exe encrypt "C:\folder"  (used by the folder right-click menu)
    ///   FolderVault.exe decrypt "C:\x.fvault" (used when opening a .fvault file)
    ///   FolderVault.exe --register-menu / --unregister-menu
    ///   FolderVault.exe "path"               encrypts a folder or decrypts a .fvault file
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        string command = args.Length > 0 ? args[0].ToLowerInvariant() : "";
        switch (command)
        {
            case "encrypt" when args.Length > 1:
                return Flows.Encrypt(args[1]);
            case "decrypt" when args.Length > 1:
                return Flows.Decrypt(args[1]);
            case "--register-menu":
                ShellIntegration.Register();
                return Flows.Ok;
            case "--unregister-menu":
                ShellIntegration.Unregister();
                return Flows.Ok;
        }

        if (args.Length == 1)
        {
            string path = args[0].Trim('"');
            if (Directory.Exists(path)) return Flows.Encrypt(path);
            if (File.Exists(path) && path.EndsWith(VaultFormat.Extension, StringComparison.OrdinalIgnoreCase))
                return Flows.Decrypt(path);
        }

        Application.Run(new MainForm());
        return Flows.Ok;
    }
}
