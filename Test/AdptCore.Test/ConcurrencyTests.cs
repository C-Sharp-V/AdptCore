namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal sealed class ConcurrencyTests
{
    private const int ConversionCount = 16;

    [Test]
    public async Task TestParallelConversions()
    {
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);
        bool[] SuccessList = new bool[ConversionCount];
        ImmutableArray<NamespaceContract>[] OutputList = new ImmutableArray<NamespaceContract>[ConversionCount];

        await Parallel.ForAsync(0, ConversionCount, async (i, token) =>
        {
            using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
            SuccessList[i] = await Conversion.ConvertAsync(token).ConfigureAwait(false);
            OutputList[i] = Conversion.ReadOutput().Namespaces;
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(SuccessList, Is.All.True);
        Assert.That(OutputList, Is.All.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestSharedCallback()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };
        RecordingCallback Recorder = new();
        bool[] SuccessList = new bool[ConversionCount];

        await Parallel.ForAsync(0, ConversionCount, async (i, token) =>
        {
            using MemoryStream Documentation = DocumentationBuilder.CreateStream(SampleMembers.FooType, SampleMembers.BarMethod);
            using MemoryStream Contract = ContractBuilder.ToStream(ContractBuilder.Assembly());
            using Converter Instance = ConverterFactory.Create(Documentation, Contract, Options, Recorder.Callback);
            SuccessList[i] = await Instance.ConvertAsync(token).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(SuccessList, Is.All.True);
        Assert.That(Recorder.InformationList.Count(p => p == $"{SampleMembers.MethodFullName}."), Is.EqualTo(ConversionCount));
    }
}
