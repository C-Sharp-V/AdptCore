namespace CSharpV.Adpt.Core.Test;

using System;
using NUnit.Framework;

[TestFixture]
internal sealed class MethodLocationTests
{
    [Test]
    public void TestDefaults()
    {
        MethodLocation Location = new();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Location.Namespace, Is.Empty);
        Assert.That(Location.TypeName, Is.Empty);
        Assert.That(Location.TypeFullName, Is.Empty);
        Assert.That(Location.Signature, Is.Empty);
    }
}
