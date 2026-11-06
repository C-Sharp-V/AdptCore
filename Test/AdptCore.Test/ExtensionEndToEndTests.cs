namespace CSharpV.Adpt.Core.Test;

using System;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal sealed class ExtensionEndToEndTests
{
    private const string AssemblyName = "Sample.Extensions";
    private const string Namespace = "Sample.Extensions";
    private const string TypeName = "TextExtensions";
    private const string TypeFullName = $"{Namespace}.{TypeName}";

    [Test]
    public async Task TestExtensionsConversion()
    {
        const string PadSignature = "Pad(System.String)";
        const string TextNull = """<paramref name="text" /> is <see langword="null" />.""";
        const string ReceiverNull = """<paramref name="s" /> is <see langword="null" />.""";
        const string CountNegative = """<paramref name="count" /> is negative or zero.""";
        const string ValueNull = """<paramref name="value" /> is <see langword="null" />.""";
        const string BufferNull = """<paramref name="buffer" /> is <see langword="null" />.""";
        const string OffsetOutOfRange = """<paramref name="offset" /> is negative, or is greater than the length of <paramref name="buffer" />.""";
        const string ListNull = """<paramref name="list" /> is <see langword="null" />.""";
        const string ItemNull = """<paramref name="item" /> is <see langword="null" />.""";

        TypeContract Type = ContractBuilder.Type(
            TypeFullName,
            ContractBuilder.Method(PadSignature, NotNull("text", TextNull)),
            ContractBuilder.Method("Repeat(System.String,System.Int32)",
                                   NotNull("s", ReceiverNull),
                                   ContractBuilder.Precondition("count > 0", nameof(ArgumentOutOfRangeException), CountNegative)),
            ContractBuilder.Method("Make(System.String)", NotNull("value", ValueNull)),
            ContractBuilder.Method("CopyTo(System.String,System.Char[],System.Int32)",
                                   NotNull("buffer", BufferNull),
                                   ContractBuilder.Precondition("offset >= 0 && offset <= buffer.Length", nameof(ArgumentOutOfRangeException), OffsetOutOfRange)),
            ContractBuilder.InheritedMethod("Padded(System.String)", new FullMemberName(Namespace, TypeName, PadSignature)),
            ContractBuilder.Method("AddMany``2(System.Collections.Generic.List{``0},``1,System.Int32@)", NotNull("list", ListNull), NotNull("item", ItemNull)),
            ContractBuilder.Method("ParseText(System.String)", NotNull("text", TextNull)));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace, Type));

        using TestConversion Conversion = CreateExtensions();
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        AssemblyContract Output = Conversion.ReadOutput();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Output.Name, Is.EqualTo(AssemblyName));
        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
        Assert.That(Output.IsValid, Is.True);
    }

    [Test]
    public async Task TestExtensionsAlteredMethods()
    {
        string[] Expected =
        [
            $"{TypeFullName}.Pad(System.String).",
            $"{TypeFullName}.Repeat(System.String,System.Int32).",
            $"{TypeFullName}.Make(System.String).",
            $"{TypeFullName}.CopyTo(System.String,System.Char[],System.Int32).",
            $"{TypeFullName}.Padded(System.String).",
            $"{TypeFullName}.AddMany``2(System.Collections.Generic.List{{``0}},``1,System.Int32@).",
            $"{TypeFullName}.ParseText(System.String).",
        ];

        using TestConversion Conversion = CreateExtensions();
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestExtensionsStats()
    {
        string[] Expected =
        [
            "Number of methods: 7.",
            "Number of properties: 0.",
            "Number of patterns converted: 9.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 6.",
            "Number of methods for which all patterns were converted: 6.",
        ];

        using TestConversion Conversion = CreateExtensions();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestExtensionsPatterns()
    {
        string[] Expected =
        [
            """Pattern '<paramref name="|P1|"/> is null.' found 5 time(s).""",
            """Pattern '<paramref name="|R|"/> is null.' found 2 time(s).""",
            """Pattern '<paramref name="|P1|"/> is negative, or is greater than the length of <paramref name="|P2|"/>.' found 1 time(s).""",
            """Pattern '<paramref name="|P1|"/> is negative or zero.' found 1 time(s).""",
        ];

        using TestConversion Conversion = CreateExtensions();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    private static Precondition NotNull(string parameterName, string description)
        => ContractBuilder.Precondition($"{parameterName} is not null", nameof(ArgumentNullException), description);

    private static TestConversion CreateExtensions()
        => TestConversion.FromStreams(TestDataLoader.Load(TestDataLoader.ExtensionsDocumentation),
                                      ContractBuilder.ToStream(ContractBuilder.Assembly()),
                                      new ConverterOptions { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true });
}
