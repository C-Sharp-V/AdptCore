namespace CSharpV.Adpt.Core.Test;

using System;
using System.IO;

internal sealed class ChunkedStream(byte[] buffer, int chunkSize) : MemoryStream(buffer)
{
    public override bool CanSeek => false;

    public override int Read(byte[] buffer, int offset, int count)
        => base.Read(buffer, offset, Math.Min(count, chunkSize));

    public override int Read(Span<byte> buffer)
        => base.Read(buffer[..Math.Min(buffer.Length, chunkSize)]);
}
