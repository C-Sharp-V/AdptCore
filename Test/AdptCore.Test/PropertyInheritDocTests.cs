namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;
using static CSharpV.Adpt.Core.Test.SampleProperties;

[TestFixture]
internal sealed class PropertyInheritDocTests
{
    private const string EmptyInheritDocTag = "<inheritdoc/>";
    private const string ValueNullDescription = """<paramref name="value" /> is null.""";

    [Test]
    public async Task TestEmptyInheritDocCreatesBothAccessors()
    {
        AssemblyContract Expected = FooContract(new PropertyContract(CountSignature, FullMemberName.Empty, MemberContract.Empty, MemberContract.Empty));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), PropertyMember(CountFullName, EmptyInheritDocTag)).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestInheritDocKeepsExistingAccessors()
    {
        PropertyContract Existing = ContractBuilder.Property(CountSignature, ValueContract, setterContract: null);
        FullMemberName Inherited = new("Ns", "IBase", CountSignature);
        AssemblyContract Expected = FooContract(new PropertyContract(CountSignature, Inherited, MemberContract.Empty, SetterContract: null));

        AssemblyContract Output = await ConvertAsync(FooContract(Existing), PropertyMember(CountFullName, InheritDocTag("P:Ns.IBase.Count"))).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestInheritDocKeepsExistingSetterOnly()
    {
        PropertyContract Existing = ContractBuilder.Property(CountSignature, getterContract: null, ValueContract);
        AssemblyContract Expected = FooContract(new PropertyContract(CountSignature, FullMemberName.Empty, GetterContract: null, MemberContract.Empty));

        AssemblyContract Output = await ConvertAsync(FooContract(Existing), PropertyMember(CountFullName, EmptyInheritDocTag)).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestInheritDocOfExplicitImplementation()
    {
        const string Cref = "P:Ns.IBase.System#Collections#Generic#IList&lt;System#String&gt;#Item(System.Int32)";

        FullMemberName Inherited = new("Ns", "IBase", "System#Collections#Generic#IList{System#String}#Item(System.Int32)");
        AssemblyContract Expected = FooContract(new PropertyContract(CountSignature, Inherited, MemberContract.Empty, MemberContract.Empty));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), PropertyMember(CountFullName, InheritDocTag(Cref))).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase("M:Ns.IBase.GetCount")]
    [TestCase("T:Ns.IBase")]
    [TestCase("F:Ns.IBase.Count")]
    [TestCase("E:Ns.IBase.Changed")]
    public async Task TestInheritDocOfNonPropertySkipped(string cref)
    {
        PropertyContract Existing = ContractBuilder.Property(CountSignature, ValueContract, setterContract: null);
        string[] Expected =
        [
            "Number of methods: 0.",
            "Number of properties: 0.",
            "Number of patterns converted: 0.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 0.",
            "Number of methods for which all patterns were converted: 0.",
        ];

        using TestConversion Conversion = TestConversion.Create(FooContract(Existing), SampleMembers.FooType, PropertyMember(CountFullName, InheritDocTag(cref)));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(FooContract(Existing).Namespaces));
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [TestCase("P:Ns.Foo.&lt;G&gt;$34505F560D9EACF86A87F3ED1F85E448.Len")]
    [TestCase("M:Ns.Foo.&lt;G&gt;$34505F560D9EACF86A87F3ED1F85E448.Len")]
    [TestCase("P:Count")]
    [TestCase("P:")]
    [TestCase("N:Ns")]
    [TestCase("!:Count")]
    [TestCase("")]
    public async Task TestInvalidInheritDoc(string cref)
    {
        string Written = cref.Replace("&lt;", "<", StringComparison.Ordinal).Replace("&gt;", ">", StringComparison.Ordinal);

        IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), PropertyMember(CountFullName, InheritDocTag(cref))).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"Invalid <inheritdoc> cref '{Written}' in '{CountFullName}'."]));
    }

    [Test]
    public async Task TestInheritDocWithAccessorNoThrow()
    {
        AssemblyContract Expected = FooContract(new PropertyContract(CountSignature, FullMemberName.Empty, NoThrowContract, SetterContract: null));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), PropertyMember(CountFullName, OnAccessor(Get, NoThrowTag), EmptyInheritDocTag)).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestInheritDocWithThrowingGetter()
    {
        AssemblyContract Expected = FooContract(new PropertyContract(CountSignature, FullMemberName.Empty, MayThrowContract, SetterContract: null));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), PropertyMember(CountFullName, EmptyInheritDocTag, OnAccessor(Get, ExceptionTag(InvalidOperationCref, "Unknown.")))).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestInheritDocValueParamrefNotTrusted()
    {
        AssemblyContract Expected = FooContract(new PropertyContract(CountSignature, FullMemberName.Empty, MemberContract.Empty, MemberContract.Empty));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), PropertyMember(CountFullName, EmptyInheritDocTag, OnAccessor(Set, ExceptionTag(ArgumentNullCref, ValueNullDescription)))).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestInheritDocValueNamedByParam()
    {
        MemberContract ValueNull = ContractBuilder.Contract(ContractBuilder.Precondition("value is not null", nameof(ArgumentNullException), ValueNullDescription));
        AssemblyContract Expected = FooContract(new PropertyContract(ItemSignature, FullMemberName.Empty, ValueNull, ValueNull));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), PropertyMember(ItemFullName, EmptyInheritDocTag, Param("value"), ExceptionTag(ArgumentNullCref, ValueNullDescription))).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestInheritDocIndexerParamrefTrusted()
    {
        MemberContract KeyNull = ContractBuilder.Contract(KeyNullPrecondition);
        FullMemberName Inherited = new("Ns", "IBase", ItemSignature);
        AssemblyContract Expected = FooContract(new PropertyContract(ItemSignature, Inherited, KeyNull, KeyNull));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), PropertyMember(ItemFullName, InheritDocTag($"P:Ns.IBase.{ItemSignature}"), ExceptionTag(ArgumentNullCref, KeyNullDescription))).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestInheritDocKeepsHandWrittenCondition()
    {
        Precondition Manual = ContractBuilder.ManualPrecondition("value < 100", nameof(ArgumentOutOfRangeException), "Hand made.");
        PropertyContract Existing = ContractBuilder.Property(CountSignature, getterContract: null, ContractBuilder.Contract(Manual, ValuePrecondition));
        AssemblyContract Expected = FooContract(new PropertyContract(CountSignature, FullMemberName.Empty, GetterContract: null, ContractBuilder.Contract(Manual)));

        AssemblyContract Output = await ConvertAsync(FooContract(Existing), PropertyMember(CountFullName, EmptyInheritDocTag)).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestInheritDocOfNonPropertyWithLocalElement()
    {
        const string Cref = "M:Ns.IBase.GetCount";

        IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), PropertyMember(CountFullName, InheritDocTag(Cref), OnAccessor(Get, NoThrowTag))).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"<inheritdoc> cref '{Cref}' mixed with <param>, <exception>, <precondition>, <postcondition> or <nothrow> elements in '{CountFullName}'."]));
    }

    [Test]
    public async Task TestExplicitThrowingGetterCreatesNoContract()
    {
        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), PropertyMember(CountFullName, OnAccessor(Get, ExceptionTag(InvalidOperationCref, "Unknown.")))).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestDuplicateInheritDoc()
    {
        IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), PropertyMember(CountFullName, EmptyInheritDocTag, EmptyInheritDocTag)).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"More than one <inheritdoc> element in '{CountFullName}'."]));
    }
}
