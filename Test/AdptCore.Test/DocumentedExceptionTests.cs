namespace CSharpV.Adpt.Core.Test;

using System;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal sealed class DocumentedExceptionTests
{
    [Test]
    public void TestDefaults()
    {
        DocumentedException Exception = new();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Exception.Type, Is.EqualTo(FullTypeName.Empty));
        Assert.That(Exception.Description, Is.Empty);
    }

    [Test]
    public void TestEmpty()
    {
        DocumentedException Exception = DocumentedException.Empty;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Exception.Type, Is.EqualTo(FullTypeName.Empty));
        Assert.That(Exception.Description, Is.Empty);
        Assert.That(Exception, Is.EqualTo(new DocumentedException()));
    }

    [Test]
    public void TestInit()
    {
        const string Namespace = "System";
        const string TypeName = nameof(ArgumentNullException);
        const string Description = "The value is null.";

        FullTypeName Type = new(Namespace, TypeName);
        DocumentedException Exception = new() { Type = Type, Description = Description };

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Exception.Type, Is.EqualTo(Type));
        Assert.That(Exception.Type.Namespace, Is.EqualTo(Namespace));
        Assert.That(Exception.Type.TypeName, Is.EqualTo(TypeName));
        Assert.That(Exception.Description, Is.EqualTo(Description));
    }

    [Test]
    public void TestEquality()
    {
        const string Description = "The value is null.";

        DocumentedException First = new() { Type = new FullTypeName("System", nameof(ArgumentNullException)), Description = Description };
        DocumentedException Second = new() { Type = new FullTypeName("System", nameof(ArgumentNullException)), Description = Description };

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(First, Is.EqualTo(Second));
        Assert.That(First.GetHashCode(), Is.EqualTo(Second.GetHashCode()));
    }

    [Test]
    public void TestInequality()
    {
        const string Description = "The value is null.";

        DocumentedException Original = new() { Type = new FullTypeName("System", nameof(ArgumentNullException)), Description = Description };
        DocumentedException OtherType = Original with { Type = new FullTypeName("System", nameof(ArgumentException)) };
        DocumentedException OtherDescription = Original with { Description = "Other." };

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(OtherType, Is.Not.EqualTo(Original));
        Assert.That(OtherDescription, Is.Not.EqualTo(Original));
        Assert.That(OtherType.Description, Is.EqualTo(Description));
        Assert.That(OtherDescription.Type, Is.EqualTo(Original.Type));
    }
}
