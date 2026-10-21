namespace CSharpV.Adpt.Core.Test;

using System;
using System.IO;
using NUnit.Framework;

[TestFixture]
internal sealed class CallbackTests
{
    [Test]
    public void TestThrowingCallbackFailsConversion()
    {
        ConverterOptions Options = new() { DisplayAlteredMethods = true };

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        Conversion.Recorder.IsThrowing = true;
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.False);
        Assert.That(Conversion.Converter.IsConverted, Is.False);
    }

    [Test]
    public void TestThrowingCallbackOnWarningFailsConversion()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, DocumentationBuilder.MethodMember("Ns.Foo.Bar()"));
        Conversion.Recorder.IsThrowing = true;
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.False);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo(["Unsupported method signature in 'Ns.Foo.Bar()', the method is skipped."]));
        Assert.That(Conversion.Converter.IsConverted, Is.False);
    }

    [Test]
    public void TestThrowingCallbackOnErrorStillFails()
    {
        const string InvalidMember = """<member name="X"/>""";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), InvalidMember);
        Conversion.Recorder.IsThrowingOnError = true;
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.False);
        Assert.That(Conversion.Converter.IsConverted, Is.False);
    }

    [Test]
    public void TestOutOfMemoryInCallback()
    {
        ConverterOptions Options = new() { DisplayAlteredMethods = true };

        using MemoryStream Documentation = DocumentationBuilder.CreateStream(SampleMembers.FooType, SampleMembers.BarMethod);
        using MemoryStream Contract = ContractBuilder.ToStream(ContractBuilder.Assembly());
        using Converter Instance = ConverterFactory.Create(Documentation, Contract, Options, (_, _) => throw new InsufficientMemoryException());

        Assert.That(Instance.Convert, Throws.TypeOf<InsufficientMemoryException>());
    }

    [Test]
    public void TestThrowingCallbackOnDeserializationError()
    {
        const string NotJson = "not a contract";

        using TestConversion Conversion = TestConversion.FromContractText(NotJson, ConverterOptions.Empty, SampleMembers.FooType);
        Conversion.Recorder.IsThrowingOnError = true;

        Assert.That(Conversion.Convert(), Is.False);
    }
}
