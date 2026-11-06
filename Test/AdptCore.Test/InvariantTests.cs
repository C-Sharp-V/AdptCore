namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Immutable;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class InvariantTests
{
    private const string Condition = "Count >= 0";
    private const string Description = "The count is not negative.";
    private const string TypeMessage = $"{SampleMembers.TypeFullName}.";

    [Test]
    public async Task TestTypeContractCreated()
    {
        AssemblyContract Expected = FooContract(ContractBuilder.DeclaredInvariant(Condition, Description));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), FooWithInvariant());
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestTypeWithoutInvariantNotAdded()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestInvariantsInDocumentationOrder()
    {
        const string FirstCondition = "Count >= 0";
        const string SecondCondition = "Name is not null";

        string Foo = TypeMember(SampleMembers.TypeFullName, InvariantTag(FirstCondition, "Z."), InvariantTag(SecondCondition, string.Empty));

        Assert.That(await MergeFooAsync(Foo).ConfigureAwait(false),
                    Is.EqualTo([ContractBuilder.DeclaredInvariant(FirstCondition, "Z."), ContractBuilder.DeclaredInvariant(SecondCondition, string.Empty)]));
    }

    [Test]
    public async Task TestConditionAndDescriptionTrimmed()
    {
        const string Foo = $"""<member name="T:{SampleMembers.TypeFullName}"><invariant condition="  Count &gt;= 0 ">  <see cref="T:Ns.Foo"/> is valid.  </invariant></member>""";

        Assert.That(await MergeFooAsync(Foo).ConfigureAwait(false), Is.EqualTo([ContractBuilder.DeclaredInvariant(Condition, """<see cref="T:Ns.Foo" /> is valid.""")]));
    }

    [Test]
    public async Task TestOtherAttributesIgnored()
    {
        const string Foo = $"""<member name="T:{SampleMembers.TypeFullName}"><invariant condition="Count &gt;= 0" cref="T:System.ArgumentException">{Description}</invariant></member>""";

        Assert.That(await MergeFooAsync(Foo).ConfigureAwait(false), Is.EqualTo([ContractBuilder.DeclaredInvariant(Condition, Description)]));
    }

    [Test]
    public async Task TestManualInvariantKept()
    {
        Invariant HandMade = ContractBuilder.ManualInvariant("Name is not null", "Hand made.");

        Assert.That(await MergeFooAsync(FooWithInvariant(), HandMade).ConfigureAwait(false), Is.EqualTo([HandMade, ContractBuilder.DeclaredInvariant(Condition, Description)]));
    }

    [TestCase(ConditionSource.Declared)]
    [TestCase(ConditionSource.Inferred)]
    public async Task TestGeneratedInvariantRemoved(ConditionSource source)
    {
        Invariant Generated = new("Name is not null", "Generated.", source);

        Assert.That(await MergeFooAsync(SampleMembers.FooType, Generated).ConfigureAwait(false), Is.Empty);
    }

    [Test]
    public async Task TestExactCopyReplaced()
    {
        Invariant Copy = ContractBuilder.ManualInvariant(Condition, Description);

        Assert.That(await MergeFooAsync(FooWithInvariant(), Copy).ConfigureAwait(false), Is.EqualTo([ContractBuilder.DeclaredInvariant(Condition, Description)]));
    }

    [TestCase("Count > 0", Description)]
    [TestCase(Condition, "Other description.")]
    public async Task TestCopyMatchesConditionAndDescription(string condition, string description)
    {
        Invariant HandMade = ContractBuilder.ManualInvariant(condition, description);

        Assert.That(await MergeFooAsync(FooWithInvariant(), HandMade).ConfigureAwait(false), Is.EqualTo([HandMade, ContractBuilder.DeclaredInvariant(Condition, Description)]));
    }

    [Test]
    public async Task TestTypeContractKeptWithoutInvariant()
    {
        AssemblyContract Existing = FooContract(ContractBuilder.DeclaredInvariant(Condition, Description));
        AssemblyContract Expected = FooContract();

        using TestConversion Conversion = TestConversion.Create(Existing, SampleMembers.FooType);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMembersOfTypeContractKept()
    {
        Invariant Declared = ContractBuilder.DeclaredInvariant(Condition, Description);
        AssemblyContract Existing = SampleMembers.FooContract(SampleMembers.BarContract);
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace,
                                                                                       new TypeContract(SampleMembers.TypeFullName, [Declared], [SampleMembers.BarContract], [])));

        using TestConversion Conversion = TestConversion.Create(Existing, FooWithInvariant(), SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMethodAddedToTypeWithInvariants()
    {
        Invariant Declared = ContractBuilder.DeclaredInvariant(Condition, Description);
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace,
                                                                                       new TypeContract(SampleMembers.TypeFullName, [Declared], [SampleMembers.BarContract], [])));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), FooWithInvariant(), SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestTypeDocumentedTwice()
    {
        const string OtherCondition = "Name is not null";

        string Second = TypeMember(SampleMembers.TypeFullName, InvariantTag(OtherCondition, Description));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), FooWithInvariant(), Second);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces[0].Types[0].Invariants, Is.EqualTo([ContractBuilder.DeclaredInvariant(OtherCondition, Description)]));
    }

    [Test]
    public async Task TestNestedType()
    {
        const string TypeFullName = "Ns.Outer`1.Inner";

        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace,
                                                                                       ContractBuilder.TypeWithInvariants(TypeFullName, ContractBuilder.DeclaredInvariant(Condition, Description))));

        using TestConversion Conversion = TestConversion.Create(DisplayOptions, ContractBuilder.Assembly(), TypeMember(TypeFullName, InvariantTag(Condition, Description)));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(["Ns.Outer`1.Inner."]));
    }

    [Test]
    public async Task TestUndocumentedTypeRemoved()
    {
        const string OtherTypeFullName = "Ns.Other";

        AssemblyContract Existing = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace,
                                                                                       ContractBuilder.TypeWithInvariants(OtherTypeFullName, ContractBuilder.ManualInvariant(Condition, Description))));

        using TestConversion Conversion = TestConversion.Create(Existing, SampleMembers.FooType);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestMissingCondition()
    {
        const string Tag = $"<invariant>{Description}</invariant>";

        string[] ErrorList = await ConvertWithErrorsAsync(TypeMember(SampleMembers.TypeFullName, Tag)).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"Invalid <invariant> condition '' in '{SampleMembers.TypeFullName}'."]));
    }

    [TestCase(" ")]
    [TestCase("  ")]
    public async Task TestBlankCondition(string value)
    {
        string Tag = $"""<invariant condition="{value}">{Description}</invariant>""";

        string[] ErrorList = await ConvertWithErrorsAsync(TypeMember(SampleMembers.TypeFullName, Tag)).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"Invalid <invariant> condition '{value}' in '{SampleMembers.TypeFullName}'."]));
    }

    [Test]
    public async Task TestEmptyCondition()
    {
        string Tag = $"""<invariant condition="{string.Empty}">{Description}</invariant>""";

        string[] ErrorList = await ConvertWithErrorsAsync(TypeMember(SampleMembers.TypeFullName, Tag)).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"Invalid <invariant> condition '' in '{SampleMembers.TypeFullName}'."]));
    }

    [TestCase("get")]
    [TestCase("set")]
    [TestCase("none")]
    public async Task TestAccessorAttributeInvalid(string accessor)
    {
        string Foo = TypeMember(SampleMembers.TypeFullName, OnAccessor(accessor, InvariantTag(Condition, Description)));

        string[] ErrorList = await ConvertWithErrorsAsync(Foo).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"Attribute 'accessor' in '{SampleMembers.TypeFullName}' is only valid in a property."]));
    }

    [Test]
    public async Task TestAccessorAttributeCheckedFirst()
    {
        const string Foo = $"""<member name="T:{SampleMembers.TypeFullName}"><invariant condition="Count &gt;= 0">{Description}</invariant><invariant accessor="get"/></member>""";

        string[] ErrorList = await ConvertWithErrorsAsync(Foo).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"Attribute 'accessor' in '{SampleMembers.TypeFullName}' is only valid in a property."]));
    }

    [Test]
    public async Task TestInvariantIgnoredInMethod()
    {
        const string InvalidTag = """<invariant accessor="get"/>""";

        string Bar = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription), InvalidTag);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Bar);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(SampleMembers.FooContract(SampleMembers.BarContract).Namespaces));
    }

    [Test]
    public async Task TestPrimaryConstructorInvariantConvertedOnce()
    {
        const string ConstructorFullName = $"{SampleMembers.TypeFullName}.#ctor(System.Int32)";

        string Constructor = MethodMember(ConstructorFullName, Param("count"), InvariantTag(Condition, Description));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), FooWithInvariant(), Constructor);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(FooContract(ContractBuilder.DeclaredInvariant(Condition, Description)).Namespaces));
    }

    [Test]
    public async Task TestInvariantIgnoredInProperty()
    {
        const string InvalidTag = """<invariant accessor="none"/>""";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, PropertyMember($"{SampleMembers.TypeFullName}.Count", InvalidTag));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestInvariantIgnoredInMarkerAndSkeleton()
    {
        const string InvalidTag = """<invariant accessor="get"/>""";

        string Marker = SampleExtensions.MarkerMember(SampleExtensions.MarkerFullName, Param(SampleExtensions.ReceiverName), InvalidTag);
        string Skeleton = SampleExtensions.SkeletonMember(SampleExtensions.RepeatSkeletonName,
                                                          Param(SampleExtensions.CountName),
                                                          ExceptionTag(ArgumentNullCref, SampleExtensions.ReceiverNullDescription),
                                                          ExceptionTag(ArgumentOutOfRangeCref, SampleExtensions.CountDescription),
                                                          InvalidTag);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleExtensions.EType, SampleExtensions.RepeatImplementation, Marker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(SampleExtensions.EContract(SampleExtensions.RepeatContract).Namespaces));
    }

    [Test]
    public async Task TestDisplayAddedTypeContract()
        => Assert.That(await ConvertWithDisplayAsync(ContractBuilder.Assembly(), FooWithInvariant()).ConfigureAwait(false), Is.EqualTo([TypeMessage]));

    [Test]
    public async Task TestDisplayAlteredTypeContract()
    {
        AssemblyContract Existing = FooContract(ContractBuilder.DeclaredInvariant("Name is not null", Description));

        Assert.That(await ConvertWithDisplayAsync(Existing, FooWithInvariant()).ConfigureAwait(false), Is.EqualTo([TypeMessage]));
    }

    [Test]
    public async Task TestDisplayRemovedInvariants()
    {
        AssemblyContract Existing = FooContract(ContractBuilder.DeclaredInvariant(Condition, Description));

        Assert.That(await ConvertWithDisplayAsync(Existing, SampleMembers.FooType).ConfigureAwait(false), Is.EqualTo([TypeMessage]));
    }

    [Test]
    public async Task TestNoDisplayForUnchangedTypeContract()
    {
        AssemblyContract Existing = FooContract(ContractBuilder.DeclaredInvariant(Condition, Description));

        Assert.That(await ConvertWithDisplayAsync(Existing, FooWithInvariant()).ConfigureAwait(false), Is.Empty);
    }

    [Test]
    public async Task TestNoDisplayForTypeWithoutInvariant()
    {
        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await ConvertWithDisplayAsync(ContractBuilder.Assembly(), SampleMembers.FooType).ConfigureAwait(false), Is.Empty);
        Assert.That(await ConvertWithDisplayAsync(SampleMembers.FooContract(SampleMembers.BarContract), SampleMembers.FooType).ConfigureAwait(false), Is.Empty);
    }

    [Test]
    public async Task TestNoDisplayWhenOptionNotSet()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), FooWithInvariant());
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    private static ConverterOptions DisplayOptions => new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };

    private static string FooWithInvariant()
        => TypeMember(SampleMembers.TypeFullName, InvariantTag(Condition, Description));

    private static AssemblyContract FooContract(params ImmutableArray<Invariant> invariants)
        => ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, ContractBuilder.TypeWithInvariants(SampleMembers.TypeFullName, invariants)));

    private static async Task<ImmutableArray<Invariant>> MergeFooAsync(string type, params ImmutableArray<Invariant> existing)
    {
        using TestConversion Conversion = TestConversion.Create(FooContract(existing), type);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return Conversion.ReadOutput().Namespaces[0].Types[0].Invariants;
    }

    private static async Task<string[]> ConvertWithDisplayAsync(AssemblyContract existing, string type)
    {
        using TestConversion Conversion = TestConversion.Create(DisplayOptions, existing, type);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return [.. Conversion.Recorder.InformationList];
    }

    private static async Task<string[]> ConvertWithErrorsAsync(string type)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), type);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);

        return [.. Conversion.Recorder.ErrorList];
    }
}
