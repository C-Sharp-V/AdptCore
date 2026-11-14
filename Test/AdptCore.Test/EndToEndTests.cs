namespace CSharpV.Adpt.Core.Test;

using System;
using System.Buffers.Text;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal sealed class EndToEndTests
{
    private const string Version = "1.0.0";

    [TestCase(TestDataLoader.RealisticContract)]
    [TestCase(TestDataLoader.RealisticExpected)]
    public void TestContractDataValid(string name)
    {
        using MemoryStream Stream = TestDataLoader.Load(name);

        Assert.That(ContractBuilder.FromStream(Stream).IsValid, Is.True);
    }

    [Test]
    public async Task TestRealisticConversion()
    {
        using MemoryStream ExpectedStream = TestDataLoader.Load(TestDataLoader.RealisticExpected);
        AssemblyContract Expected = ContractBuilder.FromStream(ExpectedStream);

        using TestConversion Conversion = CreateRealistic();
        string ExpectedHash = Base64Url.EncodeToString(SHA256.HashData(Conversion.DocumentationStream.ToArray()));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        AssemblyContract Output = Conversion.ReadOutput();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Output.Name, Is.EqualTo(Expected.Name));
        Assert.That(Output.Version, Is.EqualTo(Expected.Version));
        Assert.That(Output.Hash, Is.EqualTo(ExpectedHash));
        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
        Assert.That(Output.IsValid, Is.True);
    }

    [Test]
    public async Task TestRealisticNonSeekableConversion()
    {
        using MemoryStream ExpectedStream = TestDataLoader.Load(TestDataLoader.RealisticExpected);
        AssemblyContract Expected = ContractBuilder.FromStream(ExpectedStream);
        using MemoryStream Documentation = TestDataLoader.Load(TestDataLoader.RealisticDocumentation);
        string ExpectedHash = Base64Url.EncodeToString(SHA256.HashData(Documentation.ToArray()));

        using TestConversion Conversion = TestConversion.FromStreams(new ChunkedStream(Documentation.ToArray(), chunkSize: 100),
                                                                     TestDataLoader.Load(TestDataLoader.RealisticContract),
                                                                     new ConverterOptions { Patterns = SamplePatterns.Known, Version = Version });
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        AssemblyContract Output = Conversion.ReadOutput();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Output.Hash, Is.EqualTo(ExpectedHash));
        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestRealisticAlteredMethods()
    {
        string[] Expected =
        [
            "Sample.Text.TextBuffer.#ctor(System.String).",
            "Sample.Text.TextBuffer.Copy(System.String,System.Int32,System.Int32).",
            "Sample.Text.TextBuffer.Close.",
            "Sample.Text.TextBuffer.SetClass(System.String).",
            "Sample.Text.TextBuffer.op_Addition(Sample.Text.TextBuffer,Sample.Text.TextBuffer).",
            "Sample.Text.TextBuffer.Enumerator.Reset(System.Int32).",
            "Sample.Text.TextBuffer.Insert(System.Int32,System.String).",
            "Sample.Text.TextBuffer.op_Implicit(Sample.Text.TextBuffer)~System.String.",
            "Sample.Text.TextBuffer.System#IDisposable#Dispose.",
            "Sample.Text.TextBuffer.System#IComparable{Sample#Text#TextBuffer}#CompareTo(Sample.Text.TextBuffer).",
            "Sample.Text.Cache`1.GetOrAdd``1(`0,System.Func{`0,``0}).",
            "Sample.Text.Cache`1.Entry`1.Set(`0,`1).",
            "Sample.Text.Cache`1.Remove(Sample.Text.Cache{`0}.Entry{System.String}).",
            "Sample.Text.IReader.Read(System.Int32).",
            "Sample.Text.FileReader.Read(System.Int32).",
        ];

        using TestConversion Conversion = CreateRealistic();
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestRealisticSecondConversion()
    {
        using TestConversion First = CreateRealistic();
        Assert.That(await First.ConvertAsync().ConfigureAwait(false), Is.True);
        AssemblyContract FirstOutput = First.ReadOutput();

        using TestConversion Second = TestConversion.FromStreams(TestDataLoader.Load(TestDataLoader.RealisticDocumentation),
                                                                 ContractBuilder.ToStream(FirstOutput),
                                                                 new ConverterOptions { Patterns = SamplePatterns.Known, Version = Version, DisplayAlteredContracts = true });
        bool IsSuccess = await Second.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Second.ReadOutput(), Is.EqualTo(FirstOutput));
        Assert.That(Second.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public async Task TestRealisticStats()
    {
        string[] Expected =
        [
            "Number of methods: 17.",
            "Number of properties: 1.",
            "Number of patterns converted: 16.",
            "Number of patterns not converted: 1.",
            "Number of methods for which at least one pattern was converted: 12.",
            "Number of methods for which all patterns were converted: 12.",
        ];

        using TestConversion Conversion = CreateRealistic();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestRealisticPatterns()
    {
        string[] Expected =
        [
            """Pattern '<paramref name="|P1|"/> is null.' found 12 time(s).""",
            """Pattern '<paramref name="|P1|"/> is negative or zero.' found 2 time(s).""",
            """Pattern 'The sum of <paramref name="|P1|"/> and <paramref name="|P2|"/> is larger than the <paramref name="|P3|"/> length.' found 1 time(s).""",
            """Pattern '<paramref name="|P1|"/> or <paramref name="|P2|"/> is negative.' found 1 time(s).""",
            """Pattern '<paramref name="|P1|"/> must be a valid identifier.' found 1 time(s).""",
        ];

        using TestConversion Conversion = CreateRealistic();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    private static TestConversion CreateRealistic()
        => TestConversion.FromStreams(TestDataLoader.Load(TestDataLoader.RealisticDocumentation),
                                      TestDataLoader.Load(TestDataLoader.RealisticContract),
                                      new ConverterOptions { Patterns = SamplePatterns.Known, Version = Version, DisplayAlteredContracts = true });
}
