using System.Security.Cryptography;
using System.Text;
using FolderVault.Crypto;
using Xunit;

namespace FolderVault.Tests;

public sealed class StreamTests
{
    private const int Iter = VaultFormat.MinIterations; // keep tests fast
    private const int Chunk = 1024;

    private static byte[] Encrypt(byte[] data, string password = "correct horse")
    {
        var ms = new MemoryStream();
        using (var enc = new EncryptingStream(ms, password, Iter, Chunk, leaveOpen: true))
        {
            // Write in odd-sized pieces to exercise the buffering.
            for (int i = 0; i < data.Length; i += 333)
                enc.Write(data, i, Math.Min(333, data.Length - i));
            enc.Finish();
        }
        return ms.ToArray();
    }

    private static byte[] Decrypt(byte[] vault, string password = "correct horse")
    {
        using var dec = new DecryptingStream(new MemoryStream(vault), password);
        var output = new MemoryStream();
        dec.CopyTo(output);
        return output.ToArray();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(Chunk - 1)]
    [InlineData(Chunk)]
    [InlineData(Chunk + 1)]
    [InlineData(Chunk * 3)]
    [InlineData(Chunk * 5 + 17)]
    public void RoundTrips(int size)
    {
        byte[] data = RandomNumberGenerator.GetBytes(size);
        Assert.Equal(data, Decrypt(Encrypt(data)));
    }

    [Fact]
    public void SameInputEncryptsDifferentlyEachTime()
    {
        byte[] data = Encoding.UTF8.GetBytes("hello");
        Assert.NotEqual(Encrypt(data), Encrypt(data));
    }

    [Fact]
    public void WrongPasswordIsRejected()
    {
        byte[] vault = Encrypt(RandomNumberGenerator.GetBytes(5000));
        Assert.Throws<WrongPasswordException>(() => Decrypt(vault, "wrong password"));
    }

    [Fact]
    public void TamperingIsDetected()
    {
        byte[] vault = Encrypt(RandomNumberGenerator.GetBytes(Chunk * 4));
        vault[vault.Length / 2] ^= 0x01;
        Assert.ThrowsAny<VaultException>(() => Decrypt(vault));
    }

    [Fact]
    public void TamperedHeaderIsDetected()
    {
        byte[] vault = Encrypt(RandomNumberGenerator.GetBytes(100));
        vault[20] ^= 0x01; // inside the salt
        Assert.ThrowsAny<VaultException>(() => Decrypt(vault));
    }

    [Fact]
    public void TruncationAtChunkBoundaryIsDetected()
    {
        byte[] vault = Encrypt(RandomNumberGenerator.GetBytes(Chunk * 3));
        int chunkOnDisk = VaultFormat.ChunkPrefixSize + Chunk + VaultFormat.TagSize;
        // Keep the header and exactly the first two (non-final) chunks.
        byte[] cut = vault[..(VaultFormat.HeaderSize + 2 * chunkOnDisk)];
        Assert.ThrowsAny<VaultException>(() => Decrypt(cut));
    }

    [Fact]
    public void TruncationMidChunkIsDetected()
    {
        byte[] vault = Encrypt(RandomNumberGenerator.GetBytes(Chunk * 3));
        Assert.ThrowsAny<VaultException>(() => Decrypt(vault[..^10]));
    }

    [Fact]
    public void ExtraDataIsDetected()
    {
        byte[] vault = Encrypt(RandomNumberGenerator.GetBytes(10));
        Assert.ThrowsAny<VaultException>(() => Decrypt([.. vault, 0x00]));
    }

    [Fact]
    public void UnfinishedStreamIsRejected()
    {
        var ms = new MemoryStream();
        using (var enc = new EncryptingStream(ms, "pw", Iter, Chunk, leaveOpen: true))
            enc.Write(RandomNumberGenerator.GetBytes(Chunk * 2 + 5));
        // Disposed without Finish(): must not decrypt as if complete.
        Assert.ThrowsAny<VaultException>(() => Decrypt(ms.ToArray(), "pw"));
    }

    [Fact]
    public void NonVaultFileIsRejected()
    {
        Assert.ThrowsAny<VaultException>(() => Decrypt(Encoding.UTF8.GetBytes("just some text file contents here")));
    }
}

public sealed class FolderTests : IDisposable
{
    private readonly string _work = Path.Combine(Path.GetTempPath(), "fv-tests-" + Guid.NewGuid().ToString("N"));
    private const string Password = "a long test password";
    private const int Iter = VaultFormat.MinIterations;

    public FolderTests() => Directory.CreateDirectory(_work);

    public void Dispose()
    {
        try { VaultOperations.DeleteDirectory(_work); } catch { }
    }

    private string MakeSampleFolder(string name = "My Stuff")
    {
        string root = Path.Combine(_work, name);
        Directory.CreateDirectory(Path.Combine(root, "sub", "deeper"));
        Directory.CreateDirectory(Path.Combine(root, "empty dir"));
        File.WriteAllText(Path.Combine(root, "readme.txt"), "hello world");
        File.WriteAllBytes(Path.Combine(root, "empty.bin"), Array.Empty<byte>());
        File.WriteAllBytes(Path.Combine(root, "sub", "big.bin"), RandomNumberGenerator.GetBytes(3 * 1024 * 1024 + 123));
        File.WriteAllText(Path.Combine(root, "sub", "deeper", "ünïcødé 文件.txt"), "unicode ✓");
        string hidden = Path.Combine(root, ".hidden");
        File.WriteAllText(hidden, "secret");
        File.SetAttributes(hidden, FileAttributes.Hidden);
        string ro = Path.Combine(root, "readonly.txt");
        File.WriteAllText(ro, "can't touch this");
        File.SetAttributes(ro, FileAttributes.ReadOnly);
        return root;
    }

    private static Dictionary<string, byte[]> Snapshot(string root) =>
        Directory.EnumerateFileSystemEntries(root, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 })
            .ToDictionary(
                p => Path.GetRelativePath(root, p),
                p => File.Exists(p) ? File.ReadAllBytes(p) : Array.Empty<byte>());

    [Fact]
    public void FolderRoundTripRemovesOriginalAndRestoresEverything()
    {
        string folder = MakeSampleFolder();
        var before = Snapshot(folder);
        var readOnlyTime = File.GetLastWriteTimeUtc(Path.Combine(folder, "readonly.txt"));

        string vault = VaultOperations.EncryptFolder(folder, Password, deleteOriginal: true, null, default, Iter);

        Assert.Equal(Path.Combine(_work, "My Stuff.fvault"), vault);
        Assert.False(Directory.Exists(folder));
        Assert.False(File.Exists(vault + ".partial"));

        string restored = VaultOperations.DecryptFile(vault, Password, deleteVault: true, null, default);

        Assert.Equal(folder, restored);
        Assert.False(File.Exists(vault));
        var after = Snapshot(restored);
        Assert.Equal(before.Keys.Order(), after.Keys.Order());
        foreach (var (key, bytes) in before) Assert.Equal(bytes, after[key]);

        string ro = Path.Combine(restored, "readonly.txt");
        Assert.True(File.GetAttributes(ro).HasFlag(FileAttributes.ReadOnly));
        Assert.Equal(readOnlyTime, File.GetLastWriteTimeUtc(ro));
        Assert.True(File.GetAttributes(Path.Combine(restored, ".hidden")).HasFlag(FileAttributes.Hidden));
        Assert.Empty(Directory.GetDirectories(_work, ".fvault-extract-*"));
    }

    [Fact]
    public void KeepsOriginalWhenAsked()
    {
        string folder = MakeSampleFolder();
        string vault = VaultOperations.EncryptFolder(folder, Password, deleteOriginal: false, null, default, Iter);
        Assert.True(Directory.Exists(folder));
        Assert.True(File.Exists(vault));

        // Decrypting next to the still-existing original must not overwrite it.
        string restored = VaultOperations.DecryptFile(vault, Password, deleteVault: false, null, default);
        Assert.Equal(Path.Combine(_work, "My Stuff (2)"), restored);
        Assert.True(File.Exists(vault));
    }

    [Fact]
    public void WrongPasswordLeavesNothingBehind()
    {
        string folder = MakeSampleFolder();
        string vault = VaultOperations.EncryptFolder(folder, Password, deleteOriginal: true, null, default, Iter);

        Assert.Throws<WrongPasswordException>(() =>
            VaultOperations.DecryptFile(vault, "not the password", deleteVault: true, null, default));

        Assert.True(File.Exists(vault));
        Assert.Equal(new[] { vault }, Directory.GetFileSystemEntries(_work));
    }

    [Fact]
    public void CancelDuringEncryptLeavesOriginalUntouched()
    {
        string folder = MakeSampleFolder();
        var before = Snapshot(folder);
        using var cts = new CancellationTokenSource();
        var progress = new SyncProgress(p => { if (p.Fraction > 0.05) cts.Cancel(); });

        Assert.ThrowsAny<OperationCanceledException>(() =>
            VaultOperations.EncryptFolder(folder, Password, deleteOriginal: true, progress, cts.Token, Iter));

        Assert.Equal(before.Keys.Order(), Snapshot(folder).Keys.Order());
        Assert.Equal(new[] { folder }, Directory.GetFileSystemEntries(_work));
    }

    [Fact]
    public void ExistingVaultNameIsNotOverwritten()
    {
        string folder = MakeSampleFolder();
        File.WriteAllText(Path.Combine(_work, "My Stuff.fvault"), "someone else's file");
        string vault = VaultOperations.EncryptFolder(folder, Password, deleteOriginal: false, null, default, Iter);
        Assert.Equal(Path.Combine(_work, "My Stuff (2).fvault"), vault);
        Assert.Equal("someone else's file", File.ReadAllText(Path.Combine(_work, "My Stuff.fvault")));
    }

    [Theory]
    [InlineData("../escape.txt")]
    [InlineData("a/../../escape.txt")]
    [InlineData("C:/Windows/evil.txt")]
    [InlineData("/rooted.txt")]
    [InlineData("a//b.txt")]
    public void UnpackRejectsUnsafePaths(string evilPath)
    {
        var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            w.Write("FVAR"u8);
            w.Write((byte)1);
            w.Write("root");
            w.Write((byte)2);
            w.Write(evilPath);
            w.Write(DateTime.UtcNow.Ticks);
            w.Write(0);
            w.Write(1L);
            w.Write((byte)'x');
            w.Write((byte)0);
        }
        ms.Position = 0;
        string target = Directory.CreateDirectory(Path.Combine(_work, "target")).FullName;

        Assert.ThrowsAny<VaultException>(() => FolderArchive.Unpack(ms, target, null, default));
        Assert.Empty(Directory.GetFileSystemEntries(target));
        Assert.False(File.Exists(Path.Combine(_work, "escape.txt")));
    }

    [Fact]
    public void DriveRootIsRefused()
    {
        string root = Path.GetPathRoot(_work)!;
        Assert.ThrowsAny<VaultException>(() => VaultOperations.EnsureFolderAllowed(root));
    }

    [Fact]
    public void ParentOfUserProfileIsRefused()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string? parent = Path.GetDirectoryName(profile);
        if (string.IsNullOrEmpty(parent) || Path.GetPathRoot(parent) == parent) return; // e.g. profile directly under a drive root
        Assert.ThrowsAny<VaultException>(() => VaultOperations.EnsureFolderAllowed(parent));
    }

    [Fact]
    public void LeftoverPartialFileIsNotTouched()
    {
        string folder = MakeSampleFolder();
        string leftover = Path.Combine(_work, "My Stuff.fvault.partial");
        File.WriteAllText(leftover, "not ours");

        string vault = VaultOperations.EncryptFolder(folder, Password, deleteOriginal: true, null, default, Iter);

        Assert.Equal(Path.Combine(_work, "My Stuff.fvault"), vault);
        Assert.Equal("not ours", File.ReadAllText(leftover));
    }

    [Theory]
    [InlineData("CON")]
    [InlineData("nul.txt")]
    [InlineData("COM1")]
    [InlineData("lpt9.log")]
    [InlineData("trailing.")]
    [InlineData("trailing ")]
    public void ReservedOrAmbiguousNamesAreUnsafe(string name) => Assert.False(FolderArchive.IsSafeName(name));

    [Theory]
    [InlineData("readme.txt")]
    [InlineData("CONTRACT.pdf")]
    [InlineData("COM10")]
    [InlineData(".hidden")]
    public void OrdinaryNamesAreSafe(string name) => Assert.True(FolderArchive.IsSafeName(name));

    [Fact]
    public void FolderWithLinkIsRefusedBeforeAnythingIsWritten()
    {
        string folder = MakeSampleFolder();
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(folder, "link"), Path.Combine(folder, "sub"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return; // creating symlinks needs Developer Mode or admin on Windows; skip if unavailable
        }

        Assert.ThrowsAny<VaultException>(() =>
            VaultOperations.EncryptFolder(folder, Password, deleteOriginal: true, null, default, Iter));
        Assert.True(Directory.Exists(folder));
        Assert.False(File.Exists(Path.Combine(_work, "My Stuff.fvault")));
    }

    /// <summary>Progress&lt;T&gt; posts asynchronously; tests need synchronous callbacks.</summary>
    private sealed class SyncProgress(Action<OperationProgress> onReport) : IProgress<OperationProgress>
    {
        public void Report(OperationProgress value) => onReport(value);
    }
}
