namespace CSharpV.Adpt.Core.Test;

using System;
using System.IO;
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
        Assert.That(Conversion.Recorder.HasErrors, Is.True);
    }

    [Test]
    public void TestConvertTwice()
    {
        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);

        Assert.That(Conversion.Convert(), Is.True);
        Assert.That(Conversion.Convert, Throws.InvalidOperationException);
    }

    [Test]
    public void TestRetryAfterFailure()
    {
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);
        ConverterOptions Options = new() { DisplayAlteredMethods = true };

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        Conversion.Recorder.IsThrowing = true;
        bool IsFirstSuccess = Conversion.Convert();
        Conversion.Recorder.IsThrowing = false;
        Conversion.ContractStream.Position = 0;
        bool IsSecondSuccess = Conversion.Convert();
        AssemblyContract Output = Conversion.ReadOutput();
        Conversion.Recorder.Clear();
        Conversion.Converter.PrintStats();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFirstSuccess, Is.False);
        Assert.That(IsSecondSuccess, Is.True);
        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
        Assert.That(Conversion.Recorder.InformationList, Has.Member("Number of methods: 1."));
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
    public void TestDocumentationPositionReset()
    {
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        Conversion.DocumentationStream.Position = Conversion.DocumentationStream.Length;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }
}
