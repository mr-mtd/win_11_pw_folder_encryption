using System.Text;

namespace FolderVault.Crypto;

/// <summary>
/// A minimal streaming archive for one folder tree. It is written straight into
/// the encrypting stream, so no unencrypted copy ever touches the disk.
///
///   "FVAR" version(1) rootName(string)
///   records:  type(byte) ...
///     1 = directory: path, lastWriteUtcTicks(int64), attributes(int32)
///     2 = file:      path, lastWriteUtcTicks(int64), attributes(int32), length(int64), bytes
///     0 = end
/// Paths are relative, '/'-separated. Strings use BinaryWriter's length-prefixed UTF-8.
/// </summary>
internal static class FolderArchive
{
    private static ReadOnlySpan<byte> Magic => "FVAR"u8;
    private const byte Version = 1;
    private const byte EndRecord = 0, DirectoryRecord = 1, FileRecord = 2;
    private const int CopyBufferSize = 128 * 1024;
    private const int MaxPathChars = 32_000;

    private const FileAttributes KeptAttributes =
        FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive;

    private static readonly char[] InvalidNameChars =
        Path.GetInvalidFileNameChars().Union(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }).ToArray();

    public sealed record Scan(DirectoryInfo Root, IReadOnlyList<FileSystemInfo> Entries, long TotalBytes);

    /// <summary>Lists everything in the folder up front so problems surface before any writing starts.</summary>
    public static Scan ScanFolder(string folder, CancellationToken ct = default)
    {
        var root = new DirectoryInfo(folder);
        if (!root.Exists) throw new VaultException($"Folder not found: {folder}");

        var entries = new List<FileSystemInfo>();
        long total = 0;
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = false,
            AttributesToSkip = 0,          // include hidden and system files
            IgnoreInaccessible = false,    // fail loudly rather than silently leave files out
            ReturnSpecialDirectories = false,
        };

        var pending = new Stack<DirectoryInfo>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var dir = pending.Pop();
            foreach (var entry in dir.EnumerateFileSystemInfos("*", options))
            {
                if (entry.LinkTarget is not null)
                    throw new VaultException(
                        $"\"{Path.GetRelativePath(root.FullName, entry.FullName)}\" is a shortcut link (symlink or junction). " +
                        "FolderVault doesn't encrypt folders that contain links, so nothing was changed.");

                entries.Add(entry);
                if (entry is DirectoryInfo sub) pending.Push(sub);
                else if (entry is FileInfo file) total += file.Length;
            }
        }
        return new Scan(root, entries, total);
    }

    public static void Pack(Scan scan, Stream output, Action<long>? onBytes, CancellationToken ct)
    {
        using var w = new BinaryWriter(output, Encoding.UTF8, leaveOpen: true);
        w.Write(Magic);
        w.Write(Version);
        w.Write(scan.Root.Name);

        byte[] buffer = new byte[CopyBufferSize];
        long done = 0;

        foreach (var entry in scan.Entries)
        {
            ct.ThrowIfCancellationRequested();
            string rel = Path.GetRelativePath(scan.Root.FullName, entry.FullName).Replace('\\', '/');
            entry.Refresh();

            if (entry is DirectoryInfo)
            {
                w.Write(DirectoryRecord);
                w.Write(rel);
                w.Write(entry.LastWriteTimeUtc.Ticks);
                w.Write((int)(entry.Attributes & KeptAttributes));
                continue;
            }

            using var input = new FileStream(entry.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, CopyBufferSize);
            long length = input.Length;

            w.Write(FileRecord);
            w.Write(rel);
            w.Write(entry.LastWriteTimeUtc.Ticks);
            w.Write((int)(entry.Attributes & KeptAttributes));
            w.Write(length);
            w.Flush();

            long remaining = length;
            while (remaining > 0)
            {
                ct.ThrowIfCancellationRequested();
                int n = input.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                if (n == 0)
                    throw new VaultException($"\"{rel}\" changed while it was being encrypted. Close any program using it and try again.");
                output.Write(buffer, 0, n);
                remaining -= n;
                done += n;
                onBytes?.Invoke(done);
            }
        }

        w.Write(EndRecord);
        w.Flush();
    }

    /// <summary>
    /// Extracts the archive's contents into <paramref name="targetDir"/> (which must exist and be empty)
    /// and returns the original folder name.
    /// </summary>
    public static string Unpack(Stream input, string targetDir, Action? onChunk, CancellationToken ct)
    {
        using var r = new BinaryReader(input, Encoding.UTF8, leaveOpen: true);
        try
        {
            Span<byte> magic = stackalloc byte[4];
            r.BaseStream.ReadExactly(magic);
            if (!magic.SequenceEqual(Magic) || r.ReadByte() != Version)
                throw new VaultException("The encrypted file has an unknown layout. Please update FolderVault.");

            string rootName = r.ReadString();
            string rootFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(targetDir)) + Path.DirectorySeparatorChar;
            byte[] buffer = new byte[CopyBufferSize];
            var dirs = new List<(string Path, DateTime Time, FileAttributes Attrs)>();

            while (true)
            {
                ct.ThrowIfCancellationRequested();
                byte type = r.ReadByte();
                if (type == EndRecord) break;
                if (type != DirectoryRecord && type != FileRecord) throw Damaged();

                string path = SafeCombine(rootFull, r.ReadString());
                var time = new DateTime(r.ReadInt64(), DateTimeKind.Utc);
                var attrs = (FileAttributes)r.ReadInt32() & KeptAttributes;

                if (type == DirectoryRecord)
                {
                    Directory.CreateDirectory(path);
                    dirs.Add((path, time, attrs));
                    continue;
                }

                long length = r.ReadInt64();
                if (length < 0) throw Damaged();
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);

                using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, CopyBufferSize))
                {
                    output.SetLength(length);
                    long remaining = length;
                    while (remaining > 0)
                    {
                        ct.ThrowIfCancellationRequested();
                        int n = input.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                        if (n == 0) throw Damaged();
                        output.Write(buffer, 0, n);
                        remaining -= n;
                        onChunk?.Invoke();
                    }
                }

                File.SetLastWriteTimeUtc(path, time);
                if (attrs != 0) File.SetAttributes(path, attrs);
            }

            // Directory times last (creating files inside them changes the time), deepest first.
            foreach (var (path, time, attrs) in dirs.OrderByDescending(d => d.Path.Length))
            {
                Directory.SetLastWriteTimeUtc(path, time);
                if (attrs != 0) new DirectoryInfo(path).Attributes = FileAttributes.Directory | attrs;
            }

            return IsSafeName(rootName) ? rootName : "Decrypted folder";
        }
        catch (EndOfStreamException)
        {
            throw Damaged();
        }
    }

    private static string SafeCombine(string rootFull, string relative)
    {
        if (relative.Length == 0 || relative.Length > MaxPathChars) throw Damaged();
        string[] parts = relative.Split('/');
        if (!parts.All(IsSafeName)) throw Damaged();

        string full = Path.GetFullPath(Path.Combine(rootFull, Path.Combine(parts)));
        if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)) throw Damaged();
        return full;
    }

    internal static bool IsSafeName(string name) =>
        name.Length > 0 && name.Length <= 255 && name != "." && name != ".." &&
        name.IndexOfAny(InvalidNameChars) < 0 && name.Trim().Length > 0 &&
        // Windows silently drops trailing dots and spaces, so "a." and "a" would be the same file.
        !name.EndsWith('.') && !name.EndsWith(' ') &&
        !IsReservedDeviceName(name);

    /// <summary>CON, NUL, COM1, LPT1.txt… open a device instead of a file on Windows.</summary>
    private static bool IsReservedDeviceName(string name)
    {
        int dot = name.IndexOf('.');
        string stem = (dot < 0 ? name : name[..dot]).TrimEnd().ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ||
               (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) &&
                (char.IsAsciiDigit(stem[3]) || stem[3] is '\u00B9' or '\u00B2' or '\u00B3'));
    }

    private static VaultException Damaged() => new("The encrypted file's contents are damaged.");
}
