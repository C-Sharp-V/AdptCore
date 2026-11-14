namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Immutable;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class PostconditionMergeTests
{
    private const string Condition = "Result.Length > 0";
    private const string Description = "The result is not empty.";

    [Test]
    public async Task TestDeclaredPostconditionAdded()
        => Assert.That(await MergeBarAsync(BarWithPostcondition()).ConfigureAwait(false), Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, Description)]));

    [Test]
    public async Task TestManualPostconditionKept()
    {
        Postcondition HandMade = ContractBuilder.ManualPostcondition("Result is not null", "Hand made.");

        Assert.That(await MergeBarAsync(BarWithPostcondition(), HandMade).ConfigureAwait(false), Is.EqualTo([HandMade, ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [TestCase(ConditionSource.Declared)]
    [TestCase(ConditionSource.Inferred)]
    public async Task TestGeneratedPostconditionRemoved(ConditionSource source)
    {
        Postcondition Generated = new("Result is not null", "Generated.", source);

        Assert.That(await MergeBarAsync(SampleMembers.BarMethod, Generated).ConfigureAwait(false), Is.Empty);
    }

    [Test]
    public async Task TestExactCopyReplaced()
    {
        Postcondition Copy = ContractBuilder.ManualPostcondition(Condition, Description);

        Assert.That(await MergeBarAsync(BarWithPostcondition(), Copy).ConfigureAwait(false), Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [TestCase("Result.Length >= 0", Description)]
    [TestCase(Condition, "Other description.")]
    public async Task TestCopyMatchesConditionAndDescription(string condition, string description)
    {
        Postcondition HandMade = ContractBuilder.ManualPostcondition(condition, description);

        Assert.That(await MergeBarAsync(BarWithPostcondition(), HandMade).ConfigureAwait(false), Is.EqualTo([HandMade, ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [Test]
    public async Task TestPostconditionsNotSorted()
    {
        const string FirstCondition = "Result is not null";
        const string SecondCondition = "Result.Length > 0";

        Postcondition HandMade = ContractBuilder.ManualPostcondition("Result.Length < 100", string.Empty);
        string Method = MethodMember(SampleMembers.MethodFullName, PostconditionTag(FirstCondition, "Z."), PostconditionTag(SecondCondition, string.Empty));

        Assert.That(await MergeBarAsync(Method, HandMade).ConfigureAwait(false),
                    Is.EqualTo([HandMade, ContractBuilder.DeclaredPostcondition(FirstCondition, "Z."), ContractBuilder.DeclaredPostcondition(SecondCondition, string.Empty)]));
    }

    [Test]
    public async Task TestPreconditionsAndPostconditionsMerged()
    {
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     Param(SampleMembers.ParamName),
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription),
                                     PostconditionTag(Condition, Description));
        MethodContract Bar = new(SampleMembers.MethodSignature,
                                 InheritDoc: null,
                                 new MemberContract([SampleMembers.NullPrecondition],
                                                    [ContractBuilder.DeclaredPostcondition(Condition, Description)],
                                                    Exceptions: [],
                                                    ThrowBehavior.Unspecified));
        AssemblyContract Expected = SampleMembers.FooContract(Bar);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMethodWithOnlyPostconditionAdded()
    {
        MethodContract Bar = new(SampleMembers.MethodSignature,
                                 InheritDoc: null,
                                 new MemberContract(Preconditions: [],
                                                    [ContractBuilder.DeclaredPostcondition(Condition, Description)],
                                                    Exceptions: [],
                                                    ThrowBehavior.Unspecified));
        AssemblyContract Expected = SampleMembers.FooContract(Bar);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, BarWithPostcondition());
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    private static string BarWithPostcondition()
        => MethodMember(SampleMembers.MethodFullName, PostconditionTag(Condition, Description));

    private static async Task<ImmutableArray<Postcondition>> MergeBarAsync(string method, params ImmutableArray<Postcondition> existing)
    {
        MethodContract Bar = new(SampleMembers.MethodSignature, InheritDoc: null, new MemberContract(Preconditions: [], existing, Exceptions: [], ThrowBehavior.Unspecified));

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Bar), SampleMembers.FooType, method);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Contract.Postconditions;
    }
}
