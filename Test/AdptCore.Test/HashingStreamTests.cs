namespace CSharpV.Adpt.Core.Test;

using System;
using System.Buffers.Text;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;

[TestFixture]
internal sealed class HashingStreamTests
{
    [Test]
    public void TestProperties()
    {
        using MemoryStream Inner = new([1, 2, 3]);
        using HashingStream Stream = new(Inner);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Stream.CanRead, Is.True);
        Assert.That(Stream.CanSeek, Is.False);
        Assert.That(Stream.CanWrite, Is.False);
    }

    [Test]
    public void TestUnsupportedMembers()
    {
        using MemoryStream Inner = new([1, 2, 3]);
        using HashingStream Stream = new(Inner);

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
    public void TestReadValidatesArguments()
    {
        using MemoryStream Inner = new([1, 2, 3]);
        using HashingStream Stream = new(Inner);
        byte[] NullBuffer = Sample.CreateNull<byte[]>();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => Stream.Read(NullBuffer, 0, 1), Throws.ArgumentNullException);
        Assert.That(() => Stream.Read(new byte[2], 1, 2), Throws.InstanceOf<ArgumentException>());
    }

    [Test]
    public void TestHashOfBytesRead()
    {
        byte[] Content = [1, 2, 3, 4, 5, 6, 7];
        string Expected = Base64Url.EncodeToString(SHA256.HashData(Content));

        using ChunkedStream Inner = new(Content, chunkSize: 3);
        using HashingStream Stream = new(Inner);
        byte[] Buffer = new byte[4];
        int ReadCount = Stream.Read(Buffer, 0, Buffer.Length);
        string Hash = Stream.ReadToEndAndGetHash();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(ReadCount, Is.EqualTo(3));
        Assert.That(Hash, Is.EqualTo(Expected));
    }

    [Test]
    public void TestInnerStreamNotDisposed()
    {
        using MemoryStream Inner = new([1, 2, 3]);

        ReadToEndAndDispose(Inner);

        Assert.That(Inner.CanRead, Is.True);
    }

    [Test]
    public void TestDisposeCallingBase()
    {
        using MemoryStream Inner = new([1, 2, 3]);
        OverridingHashingStream Stream = new(Inner) { IsCallingBase = true };

        Stream.Dispose();

        Assert.That(() => Stream.ReadToEndAndGetHash(), Throws.TypeOf<ObjectDisposedException>());
    }

    [Test]
    public void TestDisposeNotCallingBase()
    {
        byte[] Content = [1, 2, 3];
        string Expected = Base64Url.EncodeToString(SHA256.HashData(Content));

        using MemoryStream Inner = new(Content);
        OverridingHashingStream Stream = new(Inner);

        Stream.Dispose();

        Assert.That(Stream.ReadToEndAndGetHash(), Is.EqualTo(Expected));
    }

    private static void ReadToEndAndDispose(Stream inner)
    {
        using HashingStream Stream = new(inner);
        _ = Stream.ReadToEndAndGetHash();
    }
}
