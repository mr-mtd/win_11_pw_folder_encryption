using System.Diagnostics;
using FolderVault.Crypto;

namespace FolderVault.UI;

internal static class AppIcon
{
    private static Icon? _icon;

    public static Icon? Get()
    {
        try { return _icon ??= Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath); }
        catch { return null; }
    }
}

/// <summary>The encrypt and decrypt flows: ask for a password, run with progress, report the result.</summary>
internal static class Flows
{
    public const int Ok = 0, Cancelled = 1, Failed = 2;

    public static int Encrypt(string folder, IWin32Window? owner = null)
    {
        folder = Clean(folder);
        try
        {
            VaultOperations.EnsureFolderAllowed(folder);
        }
        catch (Exception ex)
        {
            ShowError(owner, Describe(ex));
            return Failed;
        }

        using var ask = new PasswordForm(encrypt: true, Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)));
        if (ask.ShowDialog(owner) != DialogResult.OK) return Cancelled;
        string password = ask.Password;
        bool deleteOriginal = ask.DeleteSource;

        using var run = new ProgressForm("Encrypting — FolderVault",
            (progress, ct) => VaultOperations.EncryptFolder(folder, password, deleteOriginal, progress, ct));
        run.ShowDialog(owner);

        if (run.Error is OperationCanceledException) return Cancelled;
        if (run.Error is not null)
        {
            ShowError(owner, Describe(run.Error));
            return Failed;
        }

        ShowInExplorer(run.Result!, select: true);
        MessageBox.Show(owner,
            $"Encrypted to:\n{run.Result}\n\n" +
            (deleteOriginal ? "The original folder was removed. " : "The original folder was kept — delete it yourself when you're ready. ") +
            "Double-click the .fvault file to decrypt it.",
            "FolderVault", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return Ok;
    }

    public static int Decrypt(string file, IWin32Window? owner = null)
    {
        file = Clean(file);
        if (!File.Exists(file))
        {
            ShowError(owner, $"File not found:\n{file}");
            return Failed;
        }

        string? error = null;
        while (true)
        {
            using var ask = new PasswordForm(encrypt: false, Path.GetFileName(file), error);
            if (ask.ShowDialog(owner) != DialogResult.OK) return Cancelled;
            string password = ask.Password;
            bool deleteVault = ask.DeleteSource;

            using var run = new ProgressForm("Decrypting — FolderVault",
                (progress, ct) => VaultOperations.DecryptFile(file, password, deleteVault, progress, ct));
            run.ShowDialog(owner);

            switch (run.Error)
            {
                case null:
                    ShowInExplorer(run.Result!, select: false);
                    return Ok;
                case OperationCanceledException:
                    return Cancelled;
                case WrongPasswordException:
                    error = "Wrong password. Try again.";
                    continue;
                default:
                    ShowError(owner, Describe(run.Error));
                    return Failed;
            }
        }
    }

    private static string Clean(string path) => path.Trim().Trim('"');

    internal static string Describe(Exception ex) => ex switch
    {
        VaultException => ex.Message,
        UnauthorizedAccessException => $"Windows denied access to a file or folder.\n\n{ex.Message}\n\nClose any program using it, or check its permissions, and try again.",
        PathTooLongException => $"A file path is too long.\n\n{ex.Message}",
        IOException => $"A file couldn't be read or written.\n\n{ex.Message}\n\nIt may be open in another program, or the disk may be full.",
        _ => $"Something went wrong.\n\n{ex.GetType().Name}: {ex.Message}",
    };

    private static void ShowError(IWin32Window? owner, string message) =>
        MessageBox.Show(owner, message, "FolderVault", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    private static void ShowInExplorer(string path, bool select)
    {
        try
        {
            var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
            psi.Arguments = select ? $"/select,\"{path}\"" : $"\"{path}\"";
            Process.Start(psi);
        }
        catch
        {
            // Opening Explorer is a convenience only.
        }
    }
}
