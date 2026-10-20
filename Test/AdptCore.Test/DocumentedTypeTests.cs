namespace CSharpV.Adpt.Core.Test;

using System;
using NUnit.Framework;

[TestFixture]
internal sealed class DocumentedTypeTests
{
    [Test]
    public void TestDefaults()
    {
        DocumentedType Type = new();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Type.Namespace, Is.Empty);
        Assert.That(Type.TypeName, Is.Empty);
        Assert.That(Type.TypeParameterCount, Is.Zero);
    }
}
