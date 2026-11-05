namespace CSharpV.Adpt.Core.Test;

using System;
using NUnit.Framework;

[TestFixture]
internal sealed class MemberDocumentationTests
{
    [Test]
    public void TestDefaults()
    {
        MemberDocumentation Documentation = new();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Documentation.GeneratedPreconditions, Is.Empty);
        Assert.That(Documentation.DeclaredPostconditions, Is.Empty);
        Assert.That(Documentation.IsDeclaredNotToThrow, Is.False);
        Assert.That(Documentation.IsDeclaredToThrow, Is.False);
        Assert.That(MemberDocumentation.Empty, Is.EqualTo(Documentation));
    }
}
