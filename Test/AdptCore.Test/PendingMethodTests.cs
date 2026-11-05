namespace CSharpV.Adpt.Core.Test;

using System;
using NUnit.Framework;

[TestFixture]
internal sealed class PendingMethodTests
{
    [Test]
    public void TestDefaults()
    {
        PendingMethod Pending = new();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Pending.Location, Is.EqualTo(MemberLocation.Empty));
        Assert.That(Pending.ParameterCount, Is.Zero);
    }
}
