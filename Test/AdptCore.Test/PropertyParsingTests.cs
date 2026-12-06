namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;
using static CSharpV.Adpt.Core.Test.SampleProperties;

[TestFixture]
internal sealed class PropertyParsingTests
{
    [Test]
    public async Task TestTagWithoutAccessorCoversBothAccessors()
    {
        string Property = PropertyMember(CountFullName, ValuePreconditionTag);
        AssemblyContract Expected = FooContract(ContractBuilder.Property(CountSignature, ValueContract, ValueContract));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), Property).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestTagsWithAccessor()
    {
        string Property = PropertyMember(CountFullName, OnAccessor(Set, ValuePreconditionTag), OnAccessor(Get, ResultPostconditionTag));
        AssemblyContract Expected = FooContract(ContractBuilder.Property(CountSignature, ResultContract, ValueContract));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), Property).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestAccessorWithNothingHasNoContract()
    {
        string Property = PropertyMember(CountFullName, OnAccessor(Set, ValuePreconditionTag));
        AssemblyContract Expected = FooContract(ContractBuilder.Property(CountSignature, getterContract: null, ValueContract));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), Property).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestSpecificationExample()
    {
        string Count = PropertyMember(CountFullName,
                                      OnAccessor(Set, ValuePreconditionTag),
                                      OnAccessor(Get, ExceptionTag(InvalidOperationCref, "The count is not known.")),
                                      OnAccessor(Set, NoThrowTag));
        string Item = PropertyMember(ItemFullName, Param(KeyName), ExceptionTag(ArgumentNullCref, KeyNullDescription));
        MemberContract ItemContract = ContractBuilder.Contract(KeyNullPrecondition);
        AssemblyContract Expected = FooContract(ContractBuilder.Property(CountSignature, getterContract: null, ValueContract with { ThrowBehavior = ThrowBehavior.NoThrow }),
                                                ContractBuilder.Property(ItemSignature, ItemContract, ItemContract));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), Count, Item).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestExceptionConvertedOnce()
    {
        string Item = PropertyMember(ItemFullName, Param(KeyName), ExceptionTag(ArgumentNullCref, KeyNullDescription));
        string[] Expected =
        [
            "Number of methods: 0.",
            "Number of properties: 1.",
            "Number of patterns converted: 1.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 0.",
            "Number of methods for which all patterns were converted: 0.",
        ];

        using TestConversion Conversion = TestConversion.Create(SamplePatterns.Options, ContractBuilder.Assembly(), SampleMembers.FooType, Item);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestValueIsNotAParameter()
    {
        const string Description = """<paramref name="value" /> is null.""";

        string Property = PropertyMember(CountFullName, OnAccessor(Set, ExceptionTag(ArgumentNullCref, Description)));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), Property).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestPropertyWithoutContractElement()
    {
        string Property = PropertyMember(CountFullName);

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), Property).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestPropertyWithoutContractElementInTypeWithProperty()
    {
        PropertyContract Existing = ContractBuilder.Property(ItemSignature, NoThrowContract, NoThrowContract);

        AssemblyContract Output = await ConvertAsync(FooContract(Existing), PropertyMember(CountFullName), PropertyMember(ItemFullName, Param(KeyName), NoThrowTag)).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(FooContract(Existing).Namespaces));
    }

    [Test]
    public async Task TestReceiverPatternWithoutReceiver()
    {
        const string ReceiverPattern = "|R| is wrong.";
        const string ControlPattern = "The count is wrong.";
        const string ControlCondition = "true";

        PatternList Patterns = SamplePatterns.Create(new PatternFile { Patterns = [SamplePatterns.Entry(ReceiverPattern, "false"), SamplePatterns.Entry(ControlPattern, ControlCondition)] });
        ConverterOptions Options = new() { Patterns = Patterns };
        string Property = PropertyMember(CountFullName, ExceptionTag(ArgumentCref, ReceiverPattern), ExceptionTag(ArgumentCref, ControlPattern));

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, Property);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        PropertyContract Output = Conversion.ReadOutput().Namespaces[0].Types[0].Properties[0];

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Output.GetterContract?.Preconditions.Select(p => p.Condition), Is.EqualTo([ControlCondition]));
        Assert.That(Output.SetterContract?.Preconditions.Select(p => p.Condition), Is.EqualTo([ControlCondition]));
    }

    [Test]
    public async Task TestPropertyWithoutDocumentedType()
    {
        const string FullName = "Ns.Other.Count";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, PropertyMember(FullName, ValuePreconditionTag));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Undocumented declaring type in '{FullName}', the property is skipped."]));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [TestCase("Ns.Foo.")]
    [TestCase("Ns.Foo.Item()")]
    [TestCase("Ns.Foo.1Count")]
    public async Task TestUnsupportedPropertySignature(string fullName)
    {
        AssemblyContract Existing = FooContract(ContractBuilder.Property(CountSignature, ValueContract, setterContract: null));

        using TestConversion Conversion = TestConversion.Create(Existing, SampleMembers.FooType, PropertyMember(fullName, "<invalid/>", "<nothrow>Content.</nothrow>"), PropertyMember(CountFullName, ValuePreconditionTag));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Unsupported property signature in '{fullName}', the property is skipped."]));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(FooContract(ContractBuilder.Property(CountSignature, ValueContract, ValueContract)).Namespaces));
    }

    [Test]
    public async Task TestExtensionPropertyIgnored()
    {
        const string FullName = "Ns.Foo.<G>$34505F560D9EACF86A87F3ED1F85E448.Len";

        string Property = PropertyMember(FullName.Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal), "<nothrow>Content.</nothrow>");

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), Property).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestExplicitImplementationNameNormalized()
    {
        const string WrittenName = "Ns.Foo.System#Collections#Generic#IDictionary&lt;System#String@System#Int32&gt;#Item(System.String)";
        const string Signature = "System#Collections#Generic#IDictionary{System#String,System#Int32}#Item(System.String)";

        string Property = PropertyMember(WrittenName, OnAccessor(Set, ValuePreconditionTag));
        AssemblyContract Expected = FooContract(ContractBuilder.Property(Signature, getterContract: null, ValueContract));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), Property).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestPropertyOfNestedType()
    {
        const string NestedFullName = "Ns.Foo`1.Inner";
        const string PropertyFullName = "Ns.Foo`1.Inner.Item(`0)";

        string Property = PropertyMember(PropertyFullName, OnAccessor(Get, NoThrowTag));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace,
                                                                                       ContractBuilder.TypeWithProperties(NestedFullName,
                                                                                                                          ContractBuilder.Property("Item(`0)", NoThrowContract, setterContract: null))));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), TypeMember("Ns.Foo`1"), TypeMember(NestedFullName), Property);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestUndocumentedPropertyRemoved()
    {
        PropertyContract Removed = ContractBuilder.Property("Removed", NoThrowContract, setterContract: null);
        PropertyContract Kept = ContractBuilder.Property(CountSignature, ValueContract, ValueContract);
        AssemblyContract Existing = FooContract(Removed, Kept);

        AssemblyContract Output = await ConvertAsync(Existing, PropertyMember(CountFullName, ValuePreconditionTag)).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(FooContract(Kept).Namespaces));
    }

    [Test]
    public async Task TestPropertyRemovedWithItsType()
    {
        AssemblyContract Existing = ContractBuilder.Assembly(ContractBuilder.Namespace("Old", ContractBuilder.TypeWithProperties("Old.Gone", ContractBuilder.Property(CountSignature, NoThrowContract, setterContract: null))));

        AssemblyContract Output = await ConvertAsync(Existing).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestDocumentedPropertyKept()
    {
        PropertyContract Existing = ContractBuilder.Property(CountSignature, NoThrowContract, setterContract: null);

        AssemblyContract Output = await ConvertAsync(FooContract(Existing), PropertyMember(CountFullName)).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(FooContract(Existing).Namespaces));
    }

    [Test]
    public async Task TestAlteredPropertyDisplayed()
    {
        PropertyContract Unchanged = ContractBuilder.Property(ItemSignature, NoThrowContract, NoThrowContract);
        ConverterOptions Options = new() { DisplayAlteredContracts = true };
        List<string> Members = [SampleMembers.FooType, PropertyMember(CountFullName, ValuePreconditionTag), PropertyMember(ItemFullName, Param(KeyName), NoThrowTag)];

        using TestConversion Conversion = TestConversion.Create(Options, FooContract(Unchanged), Members);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Ns.Foo.{CountSignature}."]));
    }

    [Test]
    public async Task TestAlteredExistingPropertyDisplayed()
    {
        PropertyContract Existing = ContractBuilder.Property(CountSignature, NoThrowContract, setterContract: null);
        ConverterOptions Options = new() { DisplayAlteredContracts = true };

        using TestConversion Conversion = TestConversion.Create(Options, FooContract(Existing), SampleMembers.FooType, PropertyMember(CountFullName, ValuePreconditionTag));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Ns.Foo.{CountSignature}."]));
    }
}
