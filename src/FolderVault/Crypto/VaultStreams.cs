using System.Buffers.Binary;
using System.Security.Cryptography;

namespace FolderVault.Crypto;

/// <summary>
/// Write-only stream that encrypts everything written to it into the .fvault format.
/// Call <see cref="Finish"/> when done: disposing without finishing leaves an
/// unfinished file that will be rejected when decrypting (by design).
/// </summary>
internal sealed class EncryptingStream : Stream
{
    private readonly Stream _inner;
    private readonly bool _leaveOpen;
    private readonly VaultHeader _header;
    private readonly AesGcm _aes;
    private readonly byte[] _plain;
    private readonly byte[] _cipher;
    private readonly byte[] _tag = new byte[VaultFormat.TagSize];
    private int _count;
    private long _index;
    private bool _finished;
    private bool _disposed;

    public EncryptingStream(Stream inner, string password,
        int iterations = VaultFormat.DefaultIterations,
        int chunkSize = VaultFormat.DefaultChunkSize,
        bool leaveOpen = false)
    {
        _inner = inner;
        _leaveOpen = leaveOpen;
        _header = VaultHeader.CreateNew(iterations, chunkSize);

        byte[] key = VaultFormat.DeriveKey(password, _header.Salt, iterations);
        try { _aes = new AesGcm(key, VaultFormat.TagSize); }
        finally { CryptographicOperations.ZeroMemory(key); }

        _plain = new byte[chunkSize];
        _cipher = new byte[chunkSize];
        try
        {
            _inner.Write(_header.Raw);
        }
        catch
        {
            _aes.Dispose();
            throw;
        }
    }

    public override void Write(ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_finished) throw new InvalidOperationException("The stream has already been finished.");

        while (!data.IsEmpty)
        {
            // Only emit a full chunk once we know more data follows, so the
            // last chunk can always be marked final.
            if (_count == _plain.Length) WriteChunk(final: false);

            int n = Math.Min(data.Length, _plain.Length - _count);
            data[..n].CopyTo(_plain.AsSpan(_count));
            _count += n;
            data = data[n..];
        }
    }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void WriteByte(byte value) => Write([value]);

    /// <summary>Writes the final chunk. Nothing can be written afterwards.</summary>
    public void Finish()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_finished) return;
        WriteChunk(final: true);
        _finished = true;
        _inner.Flush();
    }

    private void WriteChunk(bool final)
    {
        Span<byte> nonce = stackalloc byte[VaultFormat.NonceSize];
        Span<byte> aad = stackalloc byte[VaultFormat.AadSize];
        VaultFormat.BuildNonceAndAad(_header, _index, final, nonce, aad);

        _aes.Encrypt(nonce, _plain.AsSpan(0, _count), _cipher.AsSpan(0, _count), _tag, aad);

        Span<byte> prefix = stackalloc byte[VaultFormat.ChunkPrefixSize];
        prefix[0] = final ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteInt32LittleEndian(prefix[1..], _count);

        _inner.Write(prefix);
        _inner.Write(_cipher, 0, _count);
        _inner.Write(_tag);

        _index++;
        _count = 0;
    }

    // Deliberately a no-op: a partial chunk is never written early.
    public override void Flush() { }

    protected override void Dispose(bool disposing)
    {
        if (!_disposed && disposing)
        {
            _disposed = true;
            _aes.Dispose();
            CryptographicOperations.ZeroMemory(_plain);
            if (!_leaveOpen) _inner.Dispose();
        }
        base.Dispose(disposing);
    }

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => !_disposed && !_finished;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}

/// <summary>
/// Read-only stream that decrypts a .fvault file. Every chunk is authenticated
/// before any of its bytes are returned. Reading to the end (Read returns 0)
/// guarantees the file was complete and unmodified.
/// </summary>
internal sealed class DecryptingStream : Stream
{
    private readonly Stream _inner;
    private readonly bool _leaveOpen;
    private readonly VaultHeader _header;
    private readonly AesGcm _aes;
    private readonly byte[] _plain;
    private readonly byte[] _cipher;
    private readonly byte[] _tag = new byte[VaultFormat.TagSize];
    private int _count;
    private int _pos;
    private long _index;
    private bool _sawFinal;
    private bool _disposed;

    public DecryptingStream(Stream inner, string password, bool leaveOpen = false)
    {
        _inner = inner;
        _leaveOpen = leaveOpen;
        _header = VaultHeader.Read(inner);

        byte[] key = VaultFormat.DeriveKey(password, _header.Salt, _header.Iterations);
        try { _aes = new AesGcm(key, VaultFormat.TagSize); }
        finally { CryptographicOperations.ZeroMemory(key); }

        _plain = new byte[_header.ChunkSize];
        _cipher = new byte[_header.ChunkSize];

        // Decrypt the first chunk now so a wrong password fails immediately.
        try
        {
            ReadChunk();
        }
        catch
        {
            _aes.Dispose();
            throw;
        }
    }

    public override int Read(Span<byte> destination)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (destination.IsEmpty) return 0;

        while (_pos == _count)
        {
            if (_sawFinal) return 0;
            ReadChunk();
        }

        int n = Math.Min(destination.Length, _count - _pos);
        _plain.AsSpan(_pos, n).CopyTo(destination);
        _pos += n;
        return n;
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    private void ReadChunk()
    {
        Span<byte> prefix = stackalloc byte[VaultFormat.ChunkPrefixSize];
        if (_inner.ReadAtLeast(prefix, prefix.Length, throwOnEndOfStream: false) != prefix.Length)
            throw Damaged("the file is incomplete");

        byte flag = prefix[0];
        int length = BinaryPrimitives.ReadInt32LittleEndian(prefix[1..]);
        if (flag > 1 || length < 0 || length > _header.ChunkSize || (flag == 0 && length != _header.ChunkSize))
            throw Damaged("a chunk header is invalid");

        try
        {
            _inner.ReadExactly(_cipher, 0, length);
            _inner.ReadExactly(_tag);
        }
        catch (EndOfStreamException)
        {
            throw Damaged("the file is incomplete");
        }

        bool final = flag == 1;
        Span<byte> nonce = stackalloc byte[VaultFormat.NonceSize];
        Span<byte> aad = stackalloc byte[VaultFormat.AadSize];
        VaultFormat.BuildNonceAndAad(_header, _index, final, nonce, aad);

        try
        {
            _aes.Decrypt(nonce, _cipher.AsSpan(0, length), _tag, _plain.AsSpan(0, length), aad);
        }
        catch (AuthenticationTagMismatchException)
        {
            if (_index == 0) throw new WrongPasswordException();
            throw Damaged("its contents were modified");
        }

        _count = length;
        _pos = 0;
        _index++;

        if (final)
        {
            _sawFinal = true;
            if (_inner.ReadByte() != -1) throw Damaged("there is extra data after the end");
        }
    }

    private static VaultException Damaged(string why) => new($"The encrypted file is damaged: {why}.");

    protected override void Dispose(bool disposing)
    {
        if (!_disposed && disposing)
        {
            _disposed = true;
            _aes.Dispose();
            CryptographicOperations.ZeroMemory(_plain);
            if (!_leaveOpen) _inner.Dispose();
        }
        base.Dispose(disposing);
    }

    public override bool CanRead => !_disposed;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
