using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace FolderVault.Crypto;

/// <summary>
/// On-disk layout of a .fvault file (all integers little-endian):
///
///   Header (33 bytes)
///     magic        "FVLT"           4
///     version      1                1
///     iterations   PBKDF2 rounds    4
///     chunkSize    plaintext bytes  4
///     salt         random           16
///     noncePrefix  random           4
///
///   Chunks, repeated until one is marked final:
///     final        0 or 1           1
///     length       plaintext bytes  4
///     ciphertext                    length
///     tag          AES-GCM tag      16
///
/// Key  = PBKDF2-HMAC-SHA256(password, salt, iterations) -> 32 bytes (AES-256)
/// Nonce for chunk i = noncePrefix || i (8 bytes, big-endian)
/// AAD  for chunk i = header || i (8 bytes) || final flag
///
/// Binding the header, chunk index and final flag into every tag means the file
/// cannot be edited, reordered, truncated or extended without detection.
/// </summary>
internal static class VaultFormat
{
    public static ReadOnlySpan<byte> Magic => "FVLT"u8;
    public const byte Version = 1;

    public const int SaltSize = 16;
    public const int NoncePrefixSize = 4;
    public const int NonceSize = 12;
    public const int KeySize = 32;
    public const int TagSize = 16;
    public const int HeaderSize = 4 + 1 + 4 + 4 + SaltSize + NoncePrefixSize; // 33
    public const int AadSize = HeaderSize + 8 + 1;
    public const int ChunkPrefixSize = 1 + 4;

    public const int DefaultIterations = 600_000;
    public const int MinIterations = 100_000;
    public const int MaxIterations = 10_000_000;

    public const int DefaultChunkSize = 1024 * 1024;
    public const int MinChunkSize = 1024;
    public const int MaxChunkSize = 16 * 1024 * 1024;

    public const string Extension = ".fvault";

    public static byte[] DeriveKey(string password, byte[] salt, int iterations)
    {
        byte[] pw = Encoding.UTF8.GetBytes(password);
        try
        {
            return Rfc2898DeriveBytes.Pbkdf2(pw, salt, iterations, HashAlgorithmName.SHA256, KeySize);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pw);
        }
    }

    public static void BuildNonceAndAad(VaultHeader header, long index, bool final, Span<byte> nonce, Span<byte> aad)
    {
        header.NoncePrefix.CopyTo(nonce);
        BinaryPrimitives.WriteInt64BigEndian(nonce[NoncePrefixSize..], index);

        header.Raw.CopyTo(aad);
        BinaryPrimitives.WriteInt64BigEndian(aad.Slice(HeaderSize, 8), index);
        aad[HeaderSize + 8] = final ? (byte)1 : (byte)0;
    }
}

internal sealed class VaultHeader
{
    public required int Iterations { get; init; }
    public required int ChunkSize { get; init; }
    public required byte[] Salt { get; init; }
    public required byte[] NoncePrefix { get; init; }
    public required byte[] Raw { get; init; }

    public static VaultHeader CreateNew(int iterations, int chunkSize)
    {
        Validate(iterations, chunkSize);

        byte[] raw = new byte[VaultFormat.HeaderSize];
        VaultFormat.Magic.CopyTo(raw);
        raw[4] = VaultFormat.Version;
        BinaryPrimitives.WriteInt32LittleEndian(raw.AsSpan(5), iterations);
        BinaryPrimitives.WriteInt32LittleEndian(raw.AsSpan(9), chunkSize);
        RandomNumberGenerator.Fill(raw.AsSpan(13, VaultFormat.SaltSize + VaultFormat.NoncePrefixSize));

        return FromRaw(raw);
    }

    public static VaultHeader Read(Stream stream)
    {
        byte[] raw = new byte[VaultFormat.HeaderSize];
        int read = stream.ReadAtLeast(raw, raw.Length, throwOnEndOfStream: false);
        if (read != raw.Length || !raw.AsSpan(0, 4).SequenceEqual(VaultFormat.Magic))
            throw new VaultException("This is not a FolderVault file.");
        if (raw[4] != VaultFormat.Version)
            throw new VaultException($"This file was made by a newer version of FolderVault (format {raw[4]}). Please update FolderVault.");

        var header = FromRaw(raw);
        try
        {
            Validate(header.Iterations, header.ChunkSize);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new VaultException("The file header is damaged.");
        }
        return header;
    }

    private static VaultHeader FromRaw(byte[] raw) => new()
    {
        Raw = raw,
        Iterations = BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(5)),
        ChunkSize = BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(9)),
        Salt = raw.AsSpan(13, VaultFormat.SaltSize).ToArray(),
        NoncePrefix = raw.AsSpan(13 + VaultFormat.SaltSize, VaultFormat.NoncePrefixSize).ToArray(),
    };

    private static void Validate(int iterations, int chunkSize)
    {
        if (iterations < VaultFormat.MinIterations || iterations > VaultFormat.MaxIterations)
            throw new ArgumentOutOfRangeException(nameof(iterations));
        if (chunkSize < VaultFormat.MinChunkSize || chunkSize > VaultFormat.MaxChunkSize)
            throw new ArgumentOutOfRangeException(nameof(chunkSize));
    }
}

/// <summary>A problem the user should see in plain words.</summary>
public class VaultException(string message) : Exception(message);

public sealed class WrongPasswordException()
    : VaultException("Wrong password, or the file is damaged.");
