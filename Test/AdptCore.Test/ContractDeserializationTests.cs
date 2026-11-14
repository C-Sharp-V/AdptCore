namespace CSharpV.Adpt.Core.Test;

using System;
using System.Text.Json;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal sealed class ContractDeserializationTests
{
    [Test]
    public async Task TestNotJson()
    {
        const string NotJson = "not a contract";

        using TestConversion Conversion = TestConversion.FromContractText(NotJson, ConverterOptions.Empty, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Has.One.Items.And.All.StartsWith("The code contract cannot be deserialized: "));
    }

    [Test]
    public async Task TestEmptyContractStream()
    {
        using TestConversion Conversion = TestConversion.FromContractText(string.Empty, ConverterOptions.Empty, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Has.One.Items.And.All.StartsWith("The code contract cannot be deserialized: "));
    }

    [Test]
    public async Task TestNullJson()
    {
        const string Null = "null";

        using TestConversion Conversion = TestConversion.FromContractText(Null, ConverterOptions.Empty, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["The code contract cannot be deserialized: The stream does not contain a code contract."]));
    }

    [Test]
    public async Task TestNullCollectionInJson()
    {
        const string Null = "null";
        const string Json = $$"""{"Namespaces":{{Null}}}""";

        using TestConversion Conversion = TestConversion.FromContractText(Json, ConverterOptions.Empty, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Has.One.Items.And.All.StartsWith("The code contract cannot be deserialized: "));
    }

    [Test]
    public async Task TestInvalidContract()
    {
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace("1Ns"));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["The code contract is not valid."]));
    }

    [Test]
    public async Task TestDuplicateNamespaces()
    {
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace), ContractBuilder.Namespace(SampleMembers.Namespace));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["The code contract is not valid."]));
    }

    [Test]
    public async Task TestContractWithExtendedParameters()
    {
        const string Signature = "Bar(System.String[]@,System.Int32*[])";
        const string InheritedSignature = "Bar(System.String[0:,0:]@)";

        MethodContract Inherited = ContractBuilder.InheritedMethod(Signature, new FullMemberName("Ns", "IBase", InheritedSignature));
        AssemblyContract Contract = SampleMembers.FooContract(Inherited);
        string Method = DocumentationBuilder.MethodMember($"{SampleMembers.TypeFullName}.{Signature}", DocumentationBuilder.InheritDocTag($"M:Ns.IBase.{InheritedSignature}"));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [Test]
    public async Task TestConditionWithoutSourceIsManual()
    {
        const string Condition = "text.Length > 0";
        const string Description = "Hand made.";
        const string PostCondition = "Result is not null";
        const string Exception = $$"""{"Namespace":"System","TypeName":"{{nameof(ArgumentException)}}"}""";
        const string Contract = $$"""{"Preconditions":[{"Condition":"{{Condition}}","Exception":{{Exception}},"Description":"{{Description}}"}],"Postconditions":[{"Condition":"{{PostCondition}}","Description":"{{Description}}"}]}""";
        const string Method = $$$"""{"Signature":"{{{SampleMembers.MethodSignature}}}","Contract":{{{Contract}}}}""";
        const string Json = $$"""{"Namespaces":[{"Namespace":"{{SampleMembers.Namespace}}","Types":[{"Signature":"{{SampleMembers.TypeFullName}}","Methods":[{{Method}}]}]}]}""";

        MethodContract Expected = new(SampleMembers.MethodSignature,
                                      InheritDoc: null,
                                      new MemberContract([ContractBuilder.ManualPrecondition(Condition, nameof(ArgumentException), Description)],
                                                         [ContractBuilder.ManualPostcondition(PostCondition, Description)],
                                                         Exceptions: [],
                                                         ThrowBehavior.Unspecified));

        using TestConversion Conversion = TestConversion.FromContractText(Json, ConverterOptions.Empty, SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        string OutputText = Conversion.ReadOutputText();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(SampleMembers.FooContract(Expected).Namespaces));
        Assert.That(OutputText, Does.Contain($"\"{nameof(Precondition.Source)}\":\"{nameof(ConditionSource.Manual)}\""));
    }

    [Test]
    public async Task TestInvariantWithoutSourceIsManual()
    {
        const string Condition = "Count >= 0";
        const string Description = "Hand made.";
        const string Json = $$"""{"Namespaces":[{"Namespace":"{{SampleMembers.Namespace}}","Types":[{"Signature":"{{SampleMembers.TypeFullName}}","Invariants":[{"Condition":"{{Condition}}","Description":"{{Description}}"}]}]}]}""";

        TypeContract Expected = ContractBuilder.TypeWithInvariants(SampleMembers.TypeFullName, ContractBuilder.ManualInvariant(Condition, Description));

        using TestConversion Conversion = TestConversion.FromContractText(Json, ConverterOptions.Empty, SampleMembers.FooType);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Expected)).Namespaces));
    }

    [Test]
    public async Task TestUndefinedInvariantSourceInvalid()
    {
        Invariant Undefined = ContractBuilder.ManualInvariant("Count >= 0", "Hand made.") with { Source = (ConditionSource)7 };
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, ContractBuilder.TypeWithInvariants(SampleMembers.TypeFullName, Undefined)));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["The code contract is not valid."]));
    }

    [Test]
    public async Task TestSourceWrittenAsName()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        string OutputText = Conversion.ReadOutputText();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(OutputText, Does.Contain($"\"{nameof(Precondition.Source)}\":\"{nameof(ConditionSource.Inferred)}\""));
    }

    [Test]
    public async Task TestUndefinedSourceInvalid()
    {
        Precondition Undefined = SampleMembers.NullPrecondition with { Source = (ConditionSource)7 };
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, Undefined));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, SampleMembers.BarMethod);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["The code contract is not valid."]));
    }

    [Test]
    public async Task TestJsonOptionsUsedForInputAndOutput()
    {
        JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, JsonOptions = JsonOptions };
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        string OutputText = Conversion.ReadOutputText();
        AssemblyContract Output = Conversion.ReadOutput();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Output.Version, Is.EqualTo(ContractBuilder.AssemblyVersion));
        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
        Assert.That(OutputText, Does.Contain("\"namespaces\""));
        Assert.That(OutputText, Does.Contain("\n"));
    }

    [Test]
    public async Task TestFailingReadConverter()
    {
        JsonSerializerOptions JsonOptions = new() { Converters = { new FaultyContractConverter(new NotSupportedException("Read failure.")) } };
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, JsonOptions = JsonOptions };

        using TestConversion Conversion = TestConversion.FromContractText(ContractBuilder.ToText(SampleMembers.FooContract()), Options, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Has.One.Items.And.All.StartsWith("The code contract cannot be deserialized: Read failure."));
    }

    [Test]
    public async Task TestOutOfMemoryDuringDeserialization()
    {
        JsonSerializerOptions JsonOptions = new() { Converters = { new FaultyContractConverter(new InsufficientMemoryException()) } };
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, JsonOptions = JsonOptions };

        using TestConversion Conversion = TestConversion.FromContractText(ContractBuilder.ToText(SampleMembers.FooContract()), Options, SampleMembers.FooType);

        await Assert.ThatAsync(() => Conversion.ConvertAsync(), Throws.TypeOf<InsufficientMemoryException>()).ConfigureAwait(false);
    }

    [Test]
    public async Task TestFailingWriteConverter()
    {
        JsonSerializerOptions JsonOptions = new() { Converters = { new FaultyContractConverter(readException: null) } };
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, JsonOptions = JsonOptions };

        using TestConversion Conversion = TestConversion.FromContractText(ContractBuilder.ToText(SampleMembers.FooContract()), Options, SampleMembers.FooType);

        await Assert.ThatAsync(() => Conversion.ConvertAsync(), Throws.TypeOf<NotSupportedException>().With.Message.StartsWith("Write failure.")).ConfigureAwait(false);
    }

    [Test]
    public async Task TestJsonOptionsNotModified()
    {
        JsonSerializerOptions JsonOptions = new();
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, JsonOptions = JsonOptions };

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(JsonOptions.IsReadOnly, Is.False);
        Assert.That(JsonOptions.TypeInfoResolverChain, Is.Empty);
    }

    [Test]
    public async Task TestReadOnlyJsonOptions()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, JsonOptions = DataModelJsonContext.Default.Options };
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }
}
