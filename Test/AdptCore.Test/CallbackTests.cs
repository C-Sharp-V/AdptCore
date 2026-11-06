namespace CSharpV.Adpt.Core.Test;

using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;

[TestFixture]
internal sealed class CallbackTests
{
    [Test]
    public async Task TestThrowingCallbackFailsConversion()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        Conversion.Recorder.IsThrowing = true;
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.False);
        Assert.That(Conversion.Converter.IsConverted, Is.False);
    }

    [Test]
    public async Task TestFaultingCallbackFailsConversion()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        Conversion.Recorder.IsThrowing = true;
        Conversion.Recorder.IsFaulting = true;
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.False);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
        Assert.That(Conversion.Converter.IsConverted, Is.False);
    }

    [Test]
    public async Task TestThrowingCallbackOnWarningFailsConversion()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, DocumentationBuilder.MethodMember("Ns.Foo.Bar()"));
        Conversion.Recorder.IsThrowing = true;
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.False);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo(["Unsupported method signature in 'Ns.Foo.Bar()', the method is skipped."]));
        Assert.That(Conversion.Converter.IsConverted, Is.False);
    }

    [Test]
    public async Task TestThrowingCallbackOnErrorStillFails()
    {
        const string InvalidMember = """<member name="X"/>""";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), InvalidMember);
        Conversion.Recorder.IsThrowingOnError = true;
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.False);
        Assert.That(Conversion.Converter.IsConverted, Is.False);
    }

    [Test]
    public async Task TestOutOfMemoryInCallback()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };

        using MemoryStream Documentation = DocumentationBuilder.CreateStream(SampleMembers.FooType, SampleMembers.BarMethod);
        using MemoryStream Contract = ContractBuilder.ToStream(ContractBuilder.Assembly());
        using Converter Instance = ConverterFactory.Create(Documentation, Contract, Options, (_, _, _) => throw new InsufficientMemoryException());

        await Assert.ThatAsync(() => Instance.ConvertAsync(), Throws.TypeOf<InsufficientMemoryException>()).ConfigureAwait(false);
    }

    [Test]
    public async Task TestThrowingCallbackOnDeserializationError()
    {
        const string NotJson = "not a contract";

        using TestConversion Conversion = TestConversion.FromContractText(NotJson, ConverterOptions.Empty, SampleMembers.FooType);
        Conversion.Recorder.IsThrowingOnError = true;

        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
    }
}
