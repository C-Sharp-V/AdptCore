namespace CSharpV.Adpt.Core.Test;

using System;
using NUnit.Framework;

[TestFixture]
internal sealed class DocumentedContentTests
{
    [Test]
    public void TestDefaults()
    {
        DocumentedContent Content = new();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Content.Parameters, Is.Empty);
        Assert.That(Content.Exceptions, Is.Empty);
        Assert.That(Content.DeclaredPreconditions, Is.Empty);
        Assert.That(Content.DeclaredPostconditions, Is.Empty);
        Assert.That(Content.NoThrowAccessors, Is.EqualTo(Accessors.None));
        Assert.That(Content.ThrowingAccessors, Is.EqualTo(Accessors.None));
        Assert.That(DocumentedContent.Empty, Is.EqualTo(Content));
    }

    [Test]
    public void TestConditionsOfAccessor()
    {
        DocumentedContent Content = new()
        {
            DeclaredPreconditions = [new(SampleProperties.ValuePrecondition, Accessors.Setter), new(SampleMembers.NullPrecondition, Accessors.Both)],
            DeclaredPostconditions = [new(SampleProperties.ResultPostcondition, Accessors.Getter)],
        };

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Content.GetDeclaredPreconditions(Accessors.Getter), Is.EqualTo([SampleMembers.NullPrecondition]));
        Assert.That(Content.GetDeclaredPreconditions(Accessors.Setter), Is.EqualTo([SampleProperties.ValuePrecondition, SampleMembers.NullPrecondition]));
        Assert.That(Content.GetDeclaredPostconditions(Accessors.Getter), Is.EqualTo([SampleProperties.ResultPostcondition]));
        Assert.That(Content.GetDeclaredPostconditions(Accessors.Setter), Is.Empty);
    }
}
