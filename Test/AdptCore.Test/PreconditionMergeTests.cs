namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Immutable;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal sealed class PreconditionMergeTests
{
    [Test]
    public void TestMatchingPreconditionReplaced()
    {
        Precondition Old = ContractBuilder.Precondition("old condition", nameof(ArgumentNullException), SampleMembers.NullDescription);

        Assert.That(MergeBar(Old), Is.EqualTo([SampleMembers.NullPrecondition]));
    }

    [Test]
    public void TestOnlyFirstMatchReplaced()
    {
        Precondition First = ContractBuilder.Precondition("first", nameof(ArgumentNullException), SampleMembers.NullDescription);
        Precondition Second = ContractBuilder.Precondition("second", nameof(ArgumentNullException), SampleMembers.NullDescription);

        Assert.That(MergeBar(First, Second), Is.EqualTo([SampleMembers.NullPrecondition, Second]));
    }

    [Test]
    public void TestNonMatchingDescriptionKept()
    {
        Precondition HandMade = ContractBuilder.Precondition("text.Length > 0", nameof(ArgumentNullException), "Other description.");

        Assert.That(MergeBar(HandMade), Is.EqualTo([HandMade, SampleMembers.NullPrecondition]));
    }

    [Test]
    public void TestNonMatchingTypeNameKept()
    {
        Precondition HandMade = ContractBuilder.Precondition("old condition", nameof(ArgumentException), SampleMembers.NullDescription);

        Assert.That(MergeBar(HandMade), Is.EqualTo([SampleMembers.NullPrecondition, HandMade]));
    }

    [Test]
    public void TestNonMatchingNamespaceKept()
    {
        Precondition HandMade = new("old condition", new FullTypeName("Other", nameof(ArgumentNullException)), SampleMembers.NullDescription);

        Assert.That(MergeBar(HandMade), Is.EqualTo([SampleMembers.NullPrecondition, HandMade]));
    }

    [Test]
    public void TestSortByException()
    {
        Precondition Argument = ContractBuilder.Precondition("a", nameof(ArgumentException), "A.");
        Precondition LastNamespace = new("z", new FullTypeName("Zz", "AException"), "Z.");
        Precondition SecondType = new("b", new FullTypeName("Aa", "ZException"), "B.");
        Precondition FirstType = new("c", new FullTypeName("Aa", "BException"), "C.");
        Precondition OutOfRange = ContractBuilder.Precondition("r", nameof(ArgumentOutOfRangeException), "R.");
        Precondition OtherSystem = ContractBuilder.Precondition("f", nameof(FormatException), "F.");

        Assert.That(MergeBar(Argument, LastNamespace, OtherSystem, SecondType, FirstType, OutOfRange),
                    Is.EqualTo([SampleMembers.NullPrecondition, OutOfRange, Argument, FirstType, SecondType, OtherSystem, LastNamespace]));
    }

    [Test]
    public void TestSortEmptyDescriptionLast()
    {
        Precondition Empty = ContractBuilder.Precondition("c1", nameof(ArgumentException), string.Empty);
        Precondition SecondByText = ContractBuilder.Precondition("c2", nameof(ArgumentException), "B.");
        Precondition FirstByText = ContractBuilder.Precondition("c3", nameof(ArgumentException), "A.");

        Assert.That(MergeBar(Empty, SecondByText, FirstByText), Is.EqualTo([SampleMembers.NullPrecondition, SecondByText, FirstByText, Empty]));
    }

    [Test]
    public void TestOtherMembersKept()
    {
        Postcondition Post = new("result is not null", "Post.");
        FullTypeName Thrown = new("System", nameof(InvalidOperationException));
        MethodContract Existing = new(SampleMembers.MethodSignature, InheritDoc: null, Preconditions: [], [Post], [Thrown], NoThrow: false);
        AssemblyContract Expected = SampleMembers.FooContract(Existing with { Preconditions = [SampleMembers.NullPrecondition] });

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Existing), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestNoThrowKept()
    {
        MethodContract Existing = new(SampleMembers.MethodSignature, InheritDoc: null, Preconditions: [], Postconditions: [], Exceptions: [], NoThrow: true);
        AssemblyContract Expected = SampleMembers.FooContract(Existing with { Preconditions = [SampleMembers.NullPrecondition] });

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Existing), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestPartialConversion()
    {
        string Method = SampleMembers.TextMethod("Bar", SampleMembers.UnknownDescription, SampleMembers.NullDescription);
        Precondition NotNull = ContractBuilder.Precondition(SampleMembers.NullCondition, nameof(ArgumentException), SampleMembers.NullDescription);
        AssemblyContract Expected = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, NotNull));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    private static ImmutableArray<Precondition> MergeBar(params ImmutableArray<Precondition> existing)
    {
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, existing));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, SampleMembers.BarMethod);
        Assert.That(Conversion.Convert(), Is.True);

        return Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Preconditions;
    }
}
