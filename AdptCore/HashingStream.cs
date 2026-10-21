namespace CSharpV.Adpt.Core;

using System;
using System.Buffers.Text;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Reads a stream and computes the SHA256 hash of the bytes read. The stream belongs to the client and is not disposed.
/// </summary>
/// <param name="inner">The stream to read.</param>
/// <param name="defaultToken">The token used to read <paramref name="inner"/> asynchronously when the caller does not provide one that can be canceled.</param>
internal class HashingStream(Stream inner, CancellationToken defaultToken) : Stream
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

    /// <inheritdoc/>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateBufferArguments(buffer, offset, count);
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        // XmlReader reads its stream without a token: the token of the conversion is used instead.
        CancellationToken Token = cancellationToken.CanBeCanceled ? cancellationToken : defaultToken;
        int ReadCount = await inner.ReadAsync(buffer, Token).ConfigureAwait(false);

        Hash.AppendData(buffer.Span[..ReadCount]);
        return ReadCount;
    }

    /// <summary>
    /// Reads the stream to its end, and returns the hash of all bytes read.
    /// </summary>
    /// <returns>The hash in Base64URL format with no padding.</returns>
    /// <exception cref="OperationCanceledException">The token passed to the constructor is canceled.</exception>
    public async Task<string> ReadToEndAndGetHashAsync()
    {
        await CopyToAsync(Null, defaultToken).ConfigureAwait(false);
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
