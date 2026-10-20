namespace CSharpV.Adpt.Core.Test;

using System;
using System.Text.Json;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal sealed class ContractDeserializationTests
{
    [Test]
    public void TestNotJson()
    {
        const string NotJson = "not a contract";

        using TestConversion Conversion = TestConversion.FromContractText(NotJson, ConverterOptions.Empty, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Has.One.Items.And.All.StartsWith("The code contract cannot be deserialized: "));
    }

    [Test]
    public void TestEmptyContractStream()
    {
        using TestConversion Conversion = TestConversion.FromContractText(string.Empty, ConverterOptions.Empty, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Has.One.Items.And.All.StartsWith("The code contract cannot be deserialized: "));
    }

    [Test]
    public void TestNullJson()
    {
        const string Null = "null";

        using TestConversion Conversion = TestConversion.FromContractText(Null, ConverterOptions.Empty, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["The code contract cannot be deserialized: The stream does not contain a code contract."]));
    }

    [Test]
    public void TestNullCollectionInJson()
    {
        const string Null = "null";
        const string Json = $$"""{"Namespaces":{{Null}}}""";

        using TestConversion Conversion = TestConversion.FromContractText(Json, ConverterOptions.Empty, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Has.One.Items.And.All.StartsWith("The code contract cannot be deserialized: "));
    }

    [Test]
    public void TestInvalidContract()
    {
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace("1Ns"));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["The code contract is not valid."]));
    }

    [Test]
    public void TestDuplicateNamespaces()
    {
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace), ContractBuilder.Namespace(SampleMembers.Namespace));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["The code contract is not valid."]));
    }

    [Test]
    public void TestContractWithExtendedParameters()
    {
        const string Signature = "Bar(System.String[]@,System.Int32*[])";
        const string InheritedSignature = "Bar(System.String[0:,0:]@)";

        MethodContract Inherited = ContractBuilder.InheritedMethod(Signature, new FullMethodName("Ns", "IBase", InheritedSignature));
        AssemblyContract Contract = SampleMembers.FooContract(Inherited);
        string Method = DocumentationBuilder.MethodMember($"{SampleMembers.TypeFullName}.{Signature}", DocumentationBuilder.InheritDocTag($"M:Ns.IBase.{InheritedSignature}"));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [Test]
    public void TestConditionWithoutSourceIsManual()
    {
        const string Condition = "text.Length > 0";
        const string Description = "Hand made.";
        const string PostCondition = "Result is not null";
        const string Exception = $$"""{"Namespace":"System","TypeName":"{{nameof(ArgumentException)}}"}""";
        const string Method = $$"""{"Signature":"{{SampleMembers.MethodSignature}}","Preconditions":[{"Condition":"{{Condition}}","Exception":{{Exception}},"Description":"{{Description}}"}],"Postconditions":[{"Condition":"{{PostCondition}}","Description":"{{Description}}"}]}""";
        const string Json = $$"""{"Namespaces":[{"Namespace":"{{SampleMembers.Namespace}}","Types":[{"Signature":"{{SampleMembers.TypeFullName}}","Methods":[{{Method}}]}]}]}""";

        MethodContract Expected = new(SampleMembers.MethodSignature,
                                      InheritDoc: null,
                                      [ContractBuilder.ManualPrecondition(Condition, nameof(ArgumentException), Description)],
                                      [ContractBuilder.ManualPostcondition(PostCondition, Description)],
                                      Exceptions: [],
                                      NoThrow: false);

        using TestConversion Conversion = TestConversion.FromContractText(Json, ConverterOptions.Empty, SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = Conversion.Convert();
        string OutputText = Conversion.ReadOutputText();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(SampleMembers.FooContract(Expected).Namespaces));
        Assert.That(OutputText, Does.Contain($"\"{nameof(Precondition.Source)}\":\"{nameof(ConditionSource.Manual)}\""));
    }

    [Test]
    public void TestSourceWrittenAsName()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();
        string OutputText = Conversion.ReadOutputText();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(OutputText, Does.Contain($"\"{nameof(Precondition.Source)}\":\"{nameof(ConditionSource.Inferred)}\""));
    }

    [Test]
    public void TestUndefinedSourceInvalid()
    {
        Precondition Undefined = SampleMembers.NullPrecondition with { Source = (ConditionSource)7 };
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, Undefined));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, SampleMembers.BarMethod);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["The code contract is not valid."]));
    }

    [Test]
    public void TestJsonOptionsUsedForInputAndOutput()
    {
        JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        ConverterOptions Options = new() { JsonOptions = JsonOptions };
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();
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
    public void TestFailingReadConverter()
    {
        JsonSerializerOptions JsonOptions = new() { Converters = { new FaultyContractConverter(new NotSupportedException("Read failure.")) } };
        ConverterOptions Options = new() { JsonOptions = JsonOptions };

        using TestConversion Conversion = TestConversion.FromContractText(ContractBuilder.ToText(SampleMembers.FooContract()), Options, SampleMembers.FooType);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Has.One.Items.And.All.StartsWith("The code contract cannot be deserialized: Read failure."));
    }

    [Test]
    public void TestOutOfMemoryDuringDeserialization()
    {
        JsonSerializerOptions JsonOptions = new() { Converters = { new FaultyContractConverter(new InsufficientMemoryException()) } };
        ConverterOptions Options = new() { JsonOptions = JsonOptions };

        using TestConversion Conversion = TestConversion.FromContractText(ContractBuilder.ToText(SampleMembers.FooContract()), Options, SampleMembers.FooType);

        Assert.That(Conversion.Convert, Throws.TypeOf<InsufficientMemoryException>());
    }

    [Test]
    public void TestFailingWriteConverter()
    {
        JsonSerializerOptions JsonOptions = new() { Converters = { new FaultyContractConverter(readException: null) } };
        ConverterOptions Options = new() { JsonOptions = JsonOptions };

        using TestConversion Conversion = TestConversion.FromContractText(ContractBuilder.ToText(SampleMembers.FooContract()), Options, SampleMembers.FooType);

        Assert.That(Conversion.Convert, Throws.TypeOf<NotSupportedException>().With.Message.StartsWith("Write failure."));
    }

    [Test]
    public void TestJsonOptionsNotModified()
    {
        JsonSerializerOptions JsonOptions = new();
        ConverterOptions Options = new() { JsonOptions = JsonOptions };

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(JsonOptions.IsReadOnly, Is.False);
        Assert.That(JsonOptions.TypeInfoResolverChain, Is.Empty);
    }

    [Test]
    public void TestReadOnlyJsonOptions()
    {
        ConverterOptions Options = new() { JsonOptions = DataModelJsonContext.Default.Options };
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }
}
