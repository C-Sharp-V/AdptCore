namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Immutable;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class PreconditionMergeTests
{
    [TestCase(ConditionSource.Inferred)]
    [TestCase(ConditionSource.Declared)]
    public async Task TestGeneratedPreconditionRemoved(ConditionSource source)
    {
        Precondition Generated = new("text.Length > 0", new FullTypeName(ContractBuilder.SystemNamespace, nameof(ArgumentException)), "Generated.", source);

        Assert.That(await MergeBarAsync(Generated).ConfigureAwait(false), Is.EqualTo([SampleMembers.NullPrecondition]));
    }

    [Test]
    public async Task TestGeneratedPreconditionWithSameDescriptionRemoved()
    {
        Precondition Old = ContractBuilder.Precondition("old condition", nameof(ArgumentNullException), SampleMembers.NullDescription);

        Assert.That(await MergeBarAsync(Old).ConfigureAwait(false), Is.EqualTo([SampleMembers.NullPrecondition]));
    }

    [Test]
    public async Task TestEditedManualPreconditionKept()
    {
        Precondition Edited = ContractBuilder.ManualPrecondition("old condition", nameof(ArgumentNullException), SampleMembers.NullDescription);

        Assert.That(await MergeBarAsync(Edited).ConfigureAwait(false), Is.EqualTo([Edited, SampleMembers.NullPrecondition]));
    }

    [Test]
    public async Task TestExactCopyReplaced()
    {
        Precondition Copy = ContractBuilder.ManualPrecondition(SampleMembers.NullCondition, nameof(ArgumentNullException), SampleMembers.NullDescription);

        Assert.That(await MergeBarAsync(Copy).ConfigureAwait(false), Is.EqualTo([SampleMembers.NullPrecondition]));
    }

    [Test]
    public async Task TestAllExactCopiesReplaced()
    {
        Precondition Copy = ContractBuilder.ManualPrecondition(SampleMembers.NullCondition, nameof(ArgumentNullException), SampleMembers.NullDescription);

        Assert.That(await MergeBarAsync(Copy, Copy).ConfigureAwait(false), Is.EqualTo([SampleMembers.NullPrecondition]));
    }

    [TestCase("text.Length > 0", nameof(ArgumentNullException), SampleMembers.NullDescription)]
    [TestCase(SampleMembers.NullCondition, nameof(ArgumentException), SampleMembers.NullDescription)]
    [TestCase(SampleMembers.NullCondition, nameof(ArgumentNullException), "Other description.")]
    public async Task TestCopyMatchesAllMembers(string condition, string exceptionTypeName, string description)
    {
        Precondition HandMade = ContractBuilder.ManualPrecondition(condition, exceptionTypeName, description);

        Assert.That(await MergeBarAsync(HandMade).ConfigureAwait(false), Has.Length.EqualTo(2).And.Contains(HandMade));
    }

    [Test]
    public async Task TestCopyMatchesExceptionNamespace()
    {
        Precondition HandMade = new(SampleMembers.NullCondition, new FullTypeName("Other", nameof(ArgumentNullException)), SampleMembers.NullDescription, ConditionSource.Manual);

        Assert.That(await MergeBarAsync(HandMade).ConfigureAwait(false), Is.EqualTo([SampleMembers.NullPrecondition, HandMade]));
    }

    [Test]
    public async Task TestManualCopyOfDeclaredPreconditionReplaced()
    {
        const string Condition = "text.Length > 0";
        const string Description = "The text is not empty.";

        Precondition Copy = ContractBuilder.ManualPrecondition(Condition, nameof(ArgumentException), Description);
        Precondition Declared = ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentException), Description);
        string Method = MethodMember(SampleMembers.MethodFullName, PreconditionTag(ArgumentCref, Condition, Description));

        Assert.That(await MergeBarAsync(Method, Copy).ConfigureAwait(false), Is.EqualTo([Declared]));
    }

    [Test]
    public async Task TestNonMatchingDescriptionKept()
    {
        Precondition HandMade = ContractBuilder.ManualPrecondition("text.Length > 0", nameof(ArgumentNullException), "Other description.");

        Assert.That(await MergeBarAsync(HandMade).ConfigureAwait(false), Is.EqualTo([HandMade, SampleMembers.NullPrecondition]));
    }

    [Test]
    public async Task TestNonMatchingTypeNameKept()
    {
        Precondition HandMade = ContractBuilder.ManualPrecondition("old condition", nameof(ArgumentException), SampleMembers.NullDescription);

        Assert.That(await MergeBarAsync(HandMade).ConfigureAwait(false), Is.EqualTo([SampleMembers.NullPrecondition, HandMade]));
    }

    [Test]
    public async Task TestDeclaredAndInferredBothKept()
    {
        const string Description = "Text is required.";

        Precondition Declared = ContractBuilder.DeclaredPrecondition(SampleMembers.NullCondition, nameof(ArgumentNullException), Description);
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     Param(SampleMembers.ParamName),
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription),
                                     PreconditionTag(ArgumentNullCref, SampleMembers.NullCondition, Description));

        Assert.That(await MergeBarAsync(Method).ConfigureAwait(false), Is.EqualTo([Declared, SampleMembers.NullPrecondition]));
    }

    [Test]
    public async Task TestDeclaredSortedWithKept()
    {
        Precondition HandMade = ContractBuilder.ManualPrecondition("text.Length > 0", nameof(ArgumentException), "Hand made.");
        Precondition Declared = ContractBuilder.DeclaredPrecondition("count > 0", nameof(ArgumentOutOfRangeException), "Count is positive.");
        Precondition EmptyDescription = ContractBuilder.DeclaredPrecondition("text.Length < 10", nameof(ArgumentException), string.Empty);
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     PreconditionTag(ArgumentCref, EmptyDescription.Condition, EmptyDescription.Description),
                                     PreconditionTag(ArgumentOutOfRangeCref, Declared.Condition, Declared.Description));

        Assert.That(await MergeBarAsync(Method, HandMade).ConfigureAwait(false), Is.EqualTo([Declared, HandMade, EmptyDescription]));
    }

    [Test]
    public async Task TestSortByException()
    {
        Precondition Argument = ContractBuilder.ManualPrecondition("a", nameof(ArgumentException), "A.");
        Precondition LastNamespace = new("z", new FullTypeName("Zz", "AException"), "Z.", ConditionSource.Manual);
        Precondition SecondType = new("b", new FullTypeName("Aa", "ZException"), "B.", ConditionSource.Manual);
        Precondition FirstType = new("c", new FullTypeName("Aa", "BException"), "C.", ConditionSource.Manual);
        Precondition OutOfRange = ContractBuilder.ManualPrecondition("r", nameof(ArgumentOutOfRangeException), "R.");
        Precondition OtherSystem = ContractBuilder.ManualPrecondition("f", nameof(FormatException), "F.");

        Assert.That(await MergeBarAsync(Argument, LastNamespace, OtherSystem, SecondType, FirstType, OutOfRange).ConfigureAwait(false),
                    Is.EqualTo([SampleMembers.NullPrecondition, OutOfRange, Argument, FirstType, SecondType, OtherSystem, LastNamespace]));
    }

    [Test]
    public async Task TestSortEmptyDescriptionLast()
    {
        Precondition Empty = ContractBuilder.ManualPrecondition("c1", nameof(ArgumentException), string.Empty);
        Precondition SecondByText = ContractBuilder.ManualPrecondition("c2", nameof(ArgumentException), "B.");
        Precondition FirstByText = ContractBuilder.ManualPrecondition("c3", nameof(ArgumentException), "A.");

        Assert.That(await MergeBarAsync(Empty, SecondByText, FirstByText).ConfigureAwait(false), Is.EqualTo([SampleMembers.NullPrecondition, SecondByText, FirstByText, Empty]));
    }

    [Test]
    public async Task TestNoConditionRemovesGeneratedPreconditions()
    {
        Precondition HandMade = ContractBuilder.ManualPrecondition("text.Length > 0", nameof(ArgumentException), "Hand made.");
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, SampleMembers.NullPrecondition, HandMade));
        AssemblyContract Expected = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, HandMade));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestNoExceptionRemovesGeneratedPreconditions()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName));
        AssemblyContract Expected = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature));

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(SampleMembers.BarContract), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestOtherMembersKept()
    {
        Postcondition Post = ContractBuilder.ManualPostcondition("result is not null", "Post.");
        FullTypeName Thrown = new("System", nameof(InvalidOperationException));
        MethodContract Existing = new(SampleMembers.MethodSignature, InheritDoc: null, new MemberContract(Preconditions: [], [Post], [Thrown], ThrowBehavior.Unspecified));
        AssemblyContract Expected = SampleMembers.FooContract(Existing with { Contract = Existing.Contract with { Preconditions = [SampleMembers.NullPrecondition] } });

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Existing), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestNoThrowKept()
    {
        MethodContract Existing = new(SampleMembers.MethodSignature, InheritDoc: null, new MemberContract(Preconditions: [], Postconditions: [], Exceptions: [], ThrowBehavior.NoThrow));
        AssemblyContract Expected = SampleMembers.FooContract(Existing with { Contract = Existing.Contract with { Preconditions = [SampleMembers.NullPrecondition] } });

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Existing), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestPartialConversion()
    {
        string Method = SampleMembers.TextMethod("Bar", SampleMembers.UnknownDescription, SampleMembers.NullDescription);
        Precondition NotNull = ContractBuilder.Precondition(SampleMembers.NullCondition, nameof(ArgumentException), SampleMembers.NullDescription);
        AssemblyContract Expected = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, NotNull));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestDeclaredPreconditionsNotCounted()
    {
        string[] Expected =
        [
            "Number of methods: 2.",
            "Number of properties: 0.",
            "Number of patterns converted: 1.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 1.",
            "Number of methods for which all patterns were converted: 1.",
        ];

        string Declared = MethodMember($"{SampleMembers.TypeFullName}.Baz(System.String)", PreconditionTag(ArgumentNullCref, SampleMembers.NullCondition, "Declared."));
        string Both = MethodMember(SampleMembers.MethodFullName,
                                   Param(SampleMembers.ParamName),
                                   ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription),
                                   PreconditionTag(ArgumentCref, "text.Length > 0", "Declared."));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Declared, Both);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    private static async Task<ImmutableArray<Precondition>> MergeBarAsync(params ImmutableArray<Precondition> existing)
        => await MergeBarAsync(SampleMembers.BarMethod, existing).ConfigureAwait(false);

    private static async Task<ImmutableArray<Precondition>> MergeBarAsync(string method, params ImmutableArray<Precondition> existing)
    {
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, existing));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, method);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Contract.Preconditions;
    }
}
