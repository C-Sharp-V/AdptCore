namespace CSharpV.Adpt.Core.Test;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

internal sealed class CancelingStream(byte[] buffer, CancellationTokenSource source) : MemoryStream(buffer)
{
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await source.CancelAsync().ConfigureAwait(false);
        return await base.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
    }
}
