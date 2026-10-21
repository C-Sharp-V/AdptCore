namespace CSharpV.Adpt.Core.Test;

using System.IO;

internal sealed class OverridingHashingStream(Stream inner) : HashingStream(inner)
{
    public bool IsCallingBase { get; init; }

    protected override void Dispose(bool disposing)
    {
        if (IsCallingBase)
            base.Dispose(disposing);
    }
}
