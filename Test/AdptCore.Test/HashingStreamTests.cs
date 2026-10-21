namespace CSharpV.Adpt.Core.Test;

using System;
using System.Buffers.Text;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

[TestFixture]
internal sealed class HashingStreamTests
{
    [Test]
    public void TestProperties()
    {
        using MemoryStream Inner = new([1, 2, 3]);
        using HashingStream Stream = new(Inner, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Stream.CanRead, Is.True);
        Assert.That(Stream.CanSeek, Is.False);
        Assert.That(Stream.CanWrite, Is.False);
    }

    [Test]
    public void TestUnsupportedMembers()
    {
        using MemoryStream Inner = new([1, 2, 3]);
        using HashingStream Stream = new(Inner, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => Stream.Length, Throws.TypeOf<NotSupportedException>());
        Assert.That(() => Stream.Position, Throws.TypeOf<NotSupportedException>());
        Assert.That(() => Stream.Position = 0, Throws.TypeOf<NotSupportedException>());
        Assert.That(() => Stream.Seek(0, SeekOrigin.Begin), Throws.TypeOf<NotSupportedException>());
        Assert.That(() => Stream.SetLength(0), Throws.TypeOf<NotSupportedException>());
        Assert.That(() => Stream.Write([1], 0, 1), Throws.TypeOf<NotSupportedException>());
        Assert.That(Stream.Flush, Throws.Nothing);
    }

    [Test]
    public async Task TestReadValidatesArguments()
    {
        using MemoryStream Inner = new([1, 2, 3]);
        using HashingStream Stream = new(Inner, CancellationToken.None);
        byte[] NullBuffer = Sample.CreateNull<byte[]>();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => Stream.Read(NullBuffer, 0, 1), Throws.ArgumentNullException);
        Assert.That(() => Stream.Read(new byte[2], 1, 2), Throws.InstanceOf<ArgumentException>());
        await Assert.ThatAsync(() => Stream.ReadAsync(NullBuffer, 0, 1, CancellationToken.None), Throws.ArgumentNullException).ConfigureAwait(false);
        await Assert.ThatAsync(() => Stream.ReadAsync(new byte[2], 1, 2, CancellationToken.None), Throws.InstanceOf<ArgumentException>()).ConfigureAwait(false);
    }

    [Test]
    public async Task TestHashOfBytesRead()
    {
        byte[] Content = [1, 2, 3, 4, 5, 6, 7, 8, 9];
        string Expected = Base64Url.EncodeToString(SHA256.HashData(Content));

        using ChunkedStream Inner = new(Content, chunkSize: 3);
        using HashingStream Stream = new(Inner, CancellationToken.None);
        byte[] Buffer = new byte[4];
        int FirstCount = ReadSynchronously(Stream, Buffer);
        int SecondCount = await ReadArrayAsync(Stream, Buffer).ConfigureAwait(false);
        string Hash = await Stream.ReadToEndAndGetHashAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(FirstCount, Is.EqualTo(3));
        Assert.That(SecondCount, Is.EqualTo(3));
        Assert.That(Hash, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestReadWithCallerToken()
    {
        using MemoryStream Inner = new([1, 2, 3]);
        using CancellationTokenSource Source = new();
        using HashingStream Stream = new(Inner, CancellationToken.None);

        await Source.CancelAsync().ConfigureAwait(false);

        await Assert.ThatAsync(() => Stream.ReadAsync(new byte[2], Source.Token).AsTask(), Throws.InstanceOf<OperationCanceledException>()).ConfigureAwait(false);
    }

    [Test]
    public async Task TestReadWithDefaultToken()
    {
        using MemoryStream Inner = new([1, 2, 3]);
        using CancellationTokenSource Source = new();
        using HashingStream Stream = new(Inner, Source.Token);

        await Source.CancelAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        await Assert.ThatAsync(() => Stream.ReadAsync(new byte[2], CancellationToken.None).AsTask(), Throws.InstanceOf<OperationCanceledException>()).ConfigureAwait(false);
        await Assert.ThatAsync(Stream.ReadToEndAndGetHashAsync, Throws.InstanceOf<OperationCanceledException>()).ConfigureAwait(false);
    }

    [Test]
    public async Task TestInnerStreamNotDisposed()
    {
        using MemoryStream Inner = new([1, 2, 3]);

        await ReadToEndAndDisposeAsync(Inner).ConfigureAwait(false);

        Assert.That(Inner.CanRead, Is.True);
    }

    [Test]
    public async Task TestDisposeCallingBase()
    {
        using MemoryStream Inner = new([1, 2, 3]);
        OverridingHashingStream Stream = new(Inner) { IsCallingBase = true };

        await Stream.DisposeAsync().ConfigureAwait(false);

        await Assert.ThatAsync(Stream.ReadToEndAndGetHashAsync, Throws.TypeOf<ObjectDisposedException>()).ConfigureAwait(false);
    }

    [Test]
    public async Task TestDisposeNotCallingBase()
    {
        byte[] Content = [1, 2, 3];
        string Expected = Base64Url.EncodeToString(SHA256.HashData(Content));

        using MemoryStream Inner = new(Content);
        OverridingHashingStream Stream = new(Inner);

        await Stream.DisposeAsync().ConfigureAwait(false);

        Assert.That(await Stream.ReadToEndAndGetHashAsync().ConfigureAwait(false), Is.EqualTo(Expected));
    }

    // The overloads that take an array are the ones under test.
    private static int ReadSynchronously(Stream stream, byte[] buffer)
        => stream.Read(buffer, 0, buffer.Length);

    private static Task<int> ReadArrayAsync(Stream stream, byte[] buffer)
        => stream.ReadAsync(buffer, 1, buffer.Length - 1, CancellationToken.None);

    private static async Task ReadToEndAndDisposeAsync(Stream inner)
    {
        using HashingStream Stream = new(inner, CancellationToken.None);
        _ = await Stream.ReadToEndAndGetHashAsync().ConfigureAwait(false);
    }
}
