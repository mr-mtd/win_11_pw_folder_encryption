using System.Security.Cryptography;

namespace FolderVault.Crypto;

public sealed record OperationProgress(double Fraction, string Status);

/// <summary>The two things the app does, with all the safety steps around them.</summary>
public static class VaultOperations
{
    private const int IoBuffer = 1 << 16;

    /// <summary>
    /// Encrypts <paramref name="folder"/> into "&lt;folder&gt;.fvault" next to it.
    /// If <paramref name="deleteOriginal"/> is set, the new file is fully decrypted and checked
    /// before the original folder is removed.
    /// </summary>
    public static string EncryptFolder(string folder, string password, bool deleteOriginal,
        IProgress<OperationProgress>? progress, CancellationToken ct,
        int iterations = VaultFormat.DefaultIterations)
    {
        string full = Normalize(folder);
        EnsureFolderAllowed(full);
        var report = new Reporter(progress);

        report.Status(0, "Scanning folder…");
        var scan = FolderArchive.ScanFolder(full, ct);

        string parent = Path.GetDirectoryName(full)!;
        string output = UniquePath(Path.Combine(parent, scan.Root.Name + VaultFormat.Extension), isDirectory: false);
        // Pick a free name: a leftover ".partial" (or anyone else's file) must never be reused or deleted.
        string partial = UniquePath(output + ".partial", isDirectory: false);

        // Writing and (optionally) verifying each count for half the progress bar.
        double writeShare = deleteOriginal ? 0.5 : 1.0;

        try
        {
            using (var file = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, IoBuffer))
            {
                report.Status(0, "Preparing encryption key…");
                using (var enc = new EncryptingStream(file, password, iterations, leaveOpen: true))
                {
                    report.Status(0, "Encrypting…");
                    FolderArchive.Pack(scan, enc, done => report.Fraction(writeShare * Ratio(done, scan.TotalBytes)), ct);
                    enc.Finish();
                }
                file.Flush(flushToDisk: true);
            }

            if (deleteOriginal)
            {
                report.Status(writeShare, "Checking the encrypted file…");
                Verify(partial, password, f => report.Fraction(writeShare + (1 - writeShare) * f), ct);
            }

            File.Move(partial, output);
        }
        catch
        {
            TryDeleteFile(partial);
            throw;
        }

        if (deleteOriginal)
        {
            report.Status(1, "Removing the original folder…");
            try
            {
                DeleteDirectory(full);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new VaultException(
                    $"Your folder was encrypted and checked successfully:\n{output}\n\n" +
                    $"But part of the original folder couldn't be removed ({ex.Message}). " +
                    "Close any program using it and delete what's left yourself.");
            }
        }

        report.Status(1, "Done");
        return output;
    }

    /// <summary>
    /// Decrypts a .fvault file into a folder next to it and returns that folder's path.
    /// Files are extracted into a hidden temporary folder first, so a wrong password,
    /// damage or cancelling never leaves half a folder behind.
    /// </summary>
    public static string DecryptFile(string vaultFile, string password, bool deleteVault,
        IProgress<OperationProgress>? progress, CancellationToken ct)
    {
        string full = Normalize(vaultFile);
        if (!File.Exists(full)) throw new VaultException($"File not found: {full}");
        var report = new Reporter(progress);

        string parent = Path.GetDirectoryName(full)!;
        string temp = Path.Combine(parent, $".fvault-extract-{Convert.ToHexString(RandomNumberGenerator.GetBytes(4))}");
        string originalName;

        var tempDir = Directory.CreateDirectory(temp);
        tempDir.Attributes |= FileAttributes.Hidden;
        try
        {
            using var file = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, IoBuffer);
            report.Status(0, "Checking password…");
            using var dec = new DecryptingStream(file, password, leaveOpen: true);

            report.Status(0, "Decrypting…");
            long length = Math.Max(1, file.Length);
            originalName = FolderArchive.Unpack(dec, temp, () => report.Fraction((double)file.Position / length), ct);

            // Read past the end marker so the final chunk and end-of-file checks run.
            if (dec.Read(new byte[1]) != 0)
                throw new VaultException("The encrypted file has unexpected data at the end.");
        }
        catch
        {
            TryDeleteDirectory(temp);
            throw;
        }

        string target = UniquePath(Path.Combine(parent, originalName), isDirectory: true);
        Directory.Move(temp, target);
        new DirectoryInfo(target).Attributes &= ~FileAttributes.Hidden;

        if (deleteVault)
        {
            try
            {
                File.SetAttributes(full, FileAttributes.Normal);
                File.Delete(full);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new VaultException(
                    $"Your files were decrypted to:\n{target}\n\nBut the encrypted file couldn't be deleted ({ex.Message}).");
            }
        }

        report.Status(1, "Done");
        return target;
    }

    /// <summary>Decrypts the whole file without writing anything, to prove it opens with this password.</summary>
    public static void Verify(string vaultFile, string password, Action<double>? onFraction, CancellationToken ct)
    {
        using var file = new FileStream(vaultFile, FileMode.Open, FileAccess.Read, FileShare.Read, IoBuffer);
        using var dec = new DecryptingStream(file, password, leaveOpen: true);
        byte[] buffer = new byte[IoBuffer];
        long length = Math.Max(1, file.Length);
        while (dec.Read(buffer, 0, buffer.Length) > 0)
        {
            ct.ThrowIfCancellationRequested();
            onFraction?.Invoke((double)file.Position / length);
        }
    }

    /// <summary>Refuses drives and Windows system folders, where encrypting would break the PC.</summary>
    public static void EnsureFolderAllowed(string folder)
    {
        string full = Normalize(folder);
        if (!Directory.Exists(full)) throw new VaultException($"Folder not found: {full}");

        string? root = Path.GetPathRoot(full);
        if (root is not null && Same(Path.TrimEndingDirectorySeparator(root), full))
            throw new VaultException("A whole drive can't be encrypted. Choose a folder instead.");

        Environment.SpecialFolder[] exact =
        [
            Environment.SpecialFolder.UserProfile,
            Environment.SpecialFolder.ApplicationData,
            Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolder.CommonApplicationData,
            Environment.SpecialFolder.Desktop,
            Environment.SpecialFolder.MyDocuments,
        ];
        foreach (var sf in exact)
        {
            string p = Environment.GetFolderPath(sf);
            if (p.Length == 0) continue;
            string special = Normalize(p);
            if (Same(special, full))
                throw new VaultException("This is a special Windows folder and can't be encrypted. Choose a folder inside it instead.");
            // Also refuse parents of these folders, such as C:\Users, which would take whole profiles with them.
            if (IsInside(special, full))
                throw new VaultException("This folder contains a special Windows folder (such as your user profile) and can't be encrypted.");
        }

        Environment.SpecialFolder[] trees =
        [
            Environment.SpecialFolder.Windows,
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86,
        ];
        foreach (var sf in trees)
        {
            string p = Environment.GetFolderPath(sf);
            if (p.Length == 0) continue;
            string tree = Normalize(p);
            if (IsInside(full, tree))
                throw new VaultException("Folders inside Windows or Program Files can't be encrypted.");
            if (IsInside(tree, full))
                throw new VaultException("This folder contains Windows or Program Files and can't be encrypted.");
        }

        if (IsInside(Normalize(AppContext.BaseDirectory), full))
            throw new VaultException("This folder contains FolderVault itself, so it can't be encrypted.");
    }

    // ---- helpers ----

    private static string Normalize(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim().Trim('"')));

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static bool IsInside(string path, string folder) =>
        Same(path, folder) ||
        path.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static double Ratio(long done, long total) => total <= 0 ? 1 : (double)done / total;

    internal static string UniquePath(string path, bool isDirectory)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;

        string dir = Path.GetDirectoryName(path)!;
        string name = isDirectory ? Path.GetFileName(path) : Path.GetFileNameWithoutExtension(path);
        string ext = isDirectory ? "" : Path.GetExtension(path);
        for (int i = 2; ; i++)
        {
            string candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
        }
    }

    /// <summary>Deletes a folder tree, clearing read-only flags that would otherwise block it.</summary>
    internal static void DeleteDirectory(string path)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };
        foreach (var entry in new DirectoryInfo(path).EnumerateFileSystemInfos("*", options))
        {
            if ((entry.Attributes & FileAttributes.ReadOnly) != 0)
                entry.Attributes &= ~FileAttributes.ReadOnly;
        }
        var root = new DirectoryInfo(path);
        if ((root.Attributes & FileAttributes.ReadOnly) != 0) root.Attributes &= ~FileAttributes.ReadOnly;
        Directory.Delete(path, recursive: true);
    }

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { /* best effort */ }
    }

    private static void TryDeleteDirectory(string path)
    {
        try { if (Directory.Exists(path)) DeleteDirectory(path); } catch { /* best effort */ }
    }

    /// <summary>Throttles progress updates so the UI isn't flooded.</summary>
    private sealed class Reporter(IProgress<OperationProgress>? target)
    {
        private string _status = "";
        private double _last = -1;

        public void Status(double fraction, string status)
        {
            _status = status;
            _last = fraction;
            target?.Report(new OperationProgress(fraction, status));
        }

        public void Fraction(double fraction)
        {
            if (fraction - _last < 0.002 && fraction < 1) return;
            _last = fraction;
            target?.Report(new OperationProgress(fraction, _status));
        }
    }
}
