namespace CSharpV.Adpt.Core;

using System;
using System.Buffers.Text;
using System.IO;
using System.Security.Cryptography;

/// <summary>
/// Reads a stream and computes the SHA256 hash of the bytes read. The stream belongs to the client and is not disposed.
/// </summary>
/// <param name="inner">The stream to read.</param>
internal class HashingStream(Stream inner) : Stream
{
    #region Properties
    /// <inheritdoc/>
    public override bool CanRead => inner.CanRead;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }
    #endregion

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc/>
    public override int Read(Span<byte> buffer)
    {
        int ReadCount = inner.Read(buffer);

        Hash.AppendData(buffer[..ReadCount]);
        return ReadCount;
    }

    /// <summary>
    /// Reads the stream to its end, and returns the hash of all bytes read.
    /// </summary>
    /// <returns>The hash in Base64URL format with no padding.</returns>
    public string ReadToEndAndGetHash()
    {
        CopyTo(Null);
        return Base64Url.EncodeToString(Hash.GetHashAndReset());
    }

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin)
        => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void SetLength(long value)
        => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
        => throw new NotSupportedException();

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            Hash.Dispose();

        // Stryker disable once Statement : Stream.Dispose(bool) does nothing, but CA2215 requires the call.
        base.Dispose(disposing);
    }

    private readonly IncrementalHash Hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
}
