namespace CSharpV.Adpt.Core.Test;

using System;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;
using static CSharpV.Adpt.Core.Test.SampleExtensions;

[TestFixture]
internal sealed class UndocumentedDeclaringTypeTests
{
    [Test]
    public async Task TestMethodContractKept()
    {
        const string OtherNamespace = "Other";

        TypeContract Foo = ContractBuilder.Type(SampleMembers.TypeFullName, SampleMembers.BarContract, ContractBuilder.Method("Baz", SampleMembers.NullPrecondition));
        NamespaceContract Other = ContractBuilder.Namespace(OtherNamespace, ContractBuilder.Type($"{OtherNamespace}.Foo", SampleMembers.BarContract));
        AssemblyContract Existing = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Foo), Other);
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(Existing, MethodMember(SampleMembers.MethodFullName));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Undocumented declaring type in '{SampleMembers.MethodFullName}', the method is skipped."]));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestPropertyContractKept()
    {
        AssemblyContract Existing = SampleProperties.FooContract(ContractBuilder.Property(SampleProperties.CountSignature, SampleProperties.ValueContract, setterContract: null));

        using TestConversion Conversion = TestConversion.Create(Existing, PropertyMember(SampleProperties.CountFullName));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Undocumented declaring type in '{SampleProperties.CountFullName}', the property is skipped."]));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Existing.Namespaces));
    }

    [Test]
    public async Task TestNormalizedSignatureKept()
    {
        const string WrittenFullName = $"{SampleMembers.TypeFullName}.Ns#IFoo{{System#String@System#Int32}}#Bar(System.String)";
        const string NormalizedSignature = "Ns#IFoo{System#String,System#Int32}#Bar(System.String)";

        AssemblyContract Existing = SampleMembers.FooContract(ContractBuilder.Method(NormalizedSignature, SampleMembers.NullPrecondition));

        using TestConversion Conversion = TestConversion.Create(Existing, MethodMember(WrittenFullName));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Undocumented declaring type in '{WrittenFullName}', the method is skipped."]));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Existing.Namespaces));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task TestLongestUndocumentedTypeKept(bool isInnerFirst)
    {
        const string InnerNamespace = "Ns.Foo";
        const string InnerFullName = "Ns.Foo.Inner";

        NamespaceContract Inner = ContractBuilder.Namespace(InnerNamespace, ContractBuilder.Type(InnerFullName, SampleMembers.BarContract));
        NamespaceContract Outer = ContractBuilder.Namespace(SampleMembers.Namespace, ContractBuilder.Type(SampleMembers.TypeFullName, SampleMembers.BarContract));
        AssemblyContract Existing = isInnerFirst ? ContractBuilder.Assembly(Inner, Outer) : ContractBuilder.Assembly(Outer, Inner);

        using TestConversion Conversion = TestConversion.Create(Existing, MethodMember($"{InnerFullName}.{SampleMembers.MethodSignature}"));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo([Inner]));
    }

    [Test]
    public async Task TestExtensionBlockSkipped()
    {
        AssemblyContract Existing = EContract(RepeatContract);
        string[] ExpectedWarningList =
        [
            $"Undocumented declaring type in '{RepeatFullName}', the method is skipped.",
            $"Undocumented declaring type in '{MarkerFullName}', the marker type is skipped.",
            $"Undocumented declaring type in '{RepeatSkeletonName}', the method is skipped.",
        ];

        using TestConversion Conversion = TestConversion.Create(Existing, RepeatImplementation, ReceiverMarker, RepeatSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.ErrorList, Is.Empty);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo(ExpectedWarningList));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Existing.Namespaces));
    }

    [Test]
    public async Task TestSkippedMarkerResetsReceiver()
    {
        string OtherMarker = MarkerMember($"Ns.Other.{Grouping}.{Marker}", Param(ReceiverName));
        AssemblyContract Expected = EContract(ContractBuilder.Method(RepeatSignature, CountPrecondition));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, OtherMarker, RepeatSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }
}
