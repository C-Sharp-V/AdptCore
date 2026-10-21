namespace CSharpV.Adpt.Core.Test;

using System;
using NUnit.Framework;

[TestFixture]
internal sealed class DocumentedMethodTests
{
    [Test]
    public void TestDefaults()
    {
        DocumentedMethod Method = new();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Method.Parameters, Is.Empty);
        Assert.That(Method.Exceptions, Is.Empty);
        Assert.That(Method.DeclaredPreconditions, Is.Empty);
        Assert.That(Method.DeclaredPostconditions, Is.Empty);
        Assert.That(Method.InheritDoc, Is.Null);
        Assert.That(Method.Receiver, Is.Empty);
        Assert.That(Method.ExtensionMemberName, Is.Empty);
        Assert.That(Method.IsExtensionPropertyAccessor, Is.False);
        Assert.That(Method.IsInheritedFromNonMethod, Is.False);
    }
}
