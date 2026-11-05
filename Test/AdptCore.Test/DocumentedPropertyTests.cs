namespace CSharpV.Adpt.Core.Test;

using System;
using NUnit.Framework;

[TestFixture]
internal sealed class DocumentedPropertyTests
{
    [Test]
    public void TestDefaults()
    {
        DocumentedProperty Property = new();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Property.Content, Is.SameAs(DocumentedContent.Empty));
        Assert.That(Property.InheritDoc, Is.Null);
        Assert.That(Property.IsInheritedFromNonProperty, Is.False);
        Assert.That(DocumentedProperty.Empty, Is.EqualTo(Property));
    }
}
