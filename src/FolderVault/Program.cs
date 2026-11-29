using FolderVault.Crypto;
using FolderVault.Shell;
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
    ///   FolderVault.exe -Embedding           started by COM for the Windows 11 context menu (MSIX only)
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        if (ExplorerCommandServer.IsEmbeddingRequest(args))
            return ExplorerCommandServer.Run();

        string command = args.Length > 0 ? args[0].ToLowerInvariant() : "";
        switch (command)
        {
            case "encrypt" when args.Length > 1:
                return Flows.Encrypt(args[1]);
            case "decrypt" when args.Length > 1:
                return Flows.Decrypt(args[1]);
            // The MSIX package declares its own menu entries; registry keys written from inside a
            // package would be virtualised and do nothing, so these are no-ops there.
            case "--register-menu":
                if (!PackageInfo.IsPackaged) ShellIntegration.Register();
                return Flows.Ok;
            case "--unregister-menu":
                if (!PackageInfo.IsPackaged) ShellIntegration.Unregister();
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
