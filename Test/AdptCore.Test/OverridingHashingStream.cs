namespace CSharpV.Adpt.Core.Test;

using System.IO;
using System.Threading;

internal sealed class OverridingHashingStream(Stream inner) : HashingStream(inner, CancellationToken.None)
{
    public bool IsCallingBase { get; init; }

    protected override void Dispose(bool disposing)
    {
        if (IsCallingBase)
            base.Dispose(disposing);
    }
}
