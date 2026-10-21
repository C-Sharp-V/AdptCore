namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal sealed class ConvertStateTests
{
    [Test]
    public void TestIsConvertedAfterSuccess()
    {
        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.True);
        Assert.That(Conversion.Converter.IsConverted, Is.True);
    }

    [Test]
    public void TestIsConvertedAfterFailure()
    {
        const string InvalidMember = """<member name="X"/>""";

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), InvalidMember);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Converter.IsConverted, Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["Invalid member name 'X'."]));
    }

    [Test]
    public void TestConvertTwice()
    {
        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);

        Assert.That(Conversion.Convert(), Is.True);
        Assert.That(Conversion.Convert, Throws.InvalidOperationException.With.Message.EqualTo("The conversion has already been performed."));
    }

    [Test]
    public void TestRetryAfterFailure()
    {
        const string BazSignature = "Baz(System.String)";
        const string BazFullName = $"{SampleMembers.TypeFullName}.{BazSignature}";

        string BazMethod = DocumentationBuilder.MethodMember(BazFullName,
                                                             DocumentationBuilder.Param(SampleMembers.ParamName),
                                                             DocumentationBuilder.ExceptionTag(DocumentationBuilder.ArgumentNullCref, SampleMembers.NullDescription));
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract, ContractBuilder.Method(BazSignature, SampleMembers.NullPrecondition));
        ConverterOptions Options = new() { DisplayAlteredMethods = true };

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod, BazMethod);
        Conversion.Recorder.IsThrowing = true;
        Conversion.Recorder.CallCountBeforeThrowing = 1;
        bool IsFirstSuccess = Conversion.Convert();
        IReadOnlyList<string> FirstInformationList = Conversion.Recorder.InformationList;
        Conversion.Recorder.IsThrowing = false;
        Conversion.ContractStream.Position = 0;
        Conversion.DocumentationStream.Position = 0;
        bool IsSecondSuccess = Conversion.Convert();
        AssemblyContract Output = Conversion.ReadOutput();
        Conversion.Recorder.Clear();
        Conversion.Converter.PrintStats();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFirstSuccess, Is.False);
        Assert.That(FirstInformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}.", $"{BazFullName}."]));
        Assert.That(IsSecondSuccess, Is.True);
        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
        Assert.That(Conversion.Recorder.InformationList, Has.Member("Number of methods: 2."));
        Assert.That(Conversion.Recorder.InformationList, Has.Member("Number of patterns not converted: 0."));
    }

    [Test]
    public void TestOutputStreamTruncated()
    {
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);
        byte[] Garbage = new byte[100_000];

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        Stream Output = Conversion.Converter.CodeContractOutputStream;
        Array.Fill(Garbage, (byte)' ');
        Output.Write(Garbage);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.True);
        Assert.That(Output.Length, Is.LessThan(Garbage.Length));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestDocumentationPositionNotReset()
    {
        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        Conversion.DocumentationStream.Position = Conversion.DocumentationStream.Length;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert, Throws.TypeOf<XmlException>());
        Assert.That(Conversion.Recorder.ErrorList, Has.Count.EqualTo(1));
        Assert.That(Conversion.Recorder.ErrorList[0], Does.StartWith("The documentation cannot be read: "));
    }

    [Test]
    public void TestRetryWithoutRewindFails()
    {
        const string InvalidMember = """<member name="X"/>""";

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), InvalidMember);
        bool IsFirstSuccess = Conversion.Convert();
        Conversion.ContractStream.Position = 0;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFirstSuccess, Is.False);
        Assert.That(Conversion.Convert, Throws.TypeOf<XmlException>());
    }
}
