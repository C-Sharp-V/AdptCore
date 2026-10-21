namespace CSharpV.Adpt.Core.Test;

using System;
using System.Threading.Tasks;
using NUnit.Framework;

[TestFixture]
internal sealed class DisposeTests
{
    [Test]
    public async Task TestDisposeClosesOutput()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        Conversion.Converter.Dispose();

        Assert.That(Conversion.Converter.CodeContractOutputStream.CanRead, Is.False);
    }

    [Test]
    public void TestDisposeTwice()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly());

        Conversion.Converter.Dispose();

        Assert.That(Conversion.Converter.Dispose, Throws.Nothing);
    }

    [Test]
    public async Task TestDisposeKeepsInputsOpen()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        Conversion.Converter.Dispose();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.DocumentationStream.CanRead, Is.True);
        Assert.That(Conversion.ContractStream.CanRead, Is.True);
    }

    [Test]
    public async Task TestDisposeSendsNoMessage()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();
        Conversion.Recorder.IsThrowing = true;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Converter.Dispose, Throws.Nothing);
        Assert.That(Conversion.Recorder.MessageList, Is.Empty);
    }
}
