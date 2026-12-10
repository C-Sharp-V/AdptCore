namespace CSharpV.Adpt.Core.Test;

using System.Threading.Tasks;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class PrintStatsTests
{
    private const string NegativeDescription = """<paramref name="text" /> is negative or zero.""";

    [Test]
    public async Task TestNotConverted()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly());

        await Assert.ThatAsync(() => Conversion.Converter.PrintStatsAsync(), Throws.InvalidOperationException.With.Message.EqualTo("The conversion has not been performed successfully.")).ConfigureAwait(false);
    }

    [Test]
    public async Task TestMessages()
    {
        string[] Expected =
        [
            "Number of methods: 5.",
            "Number of properties: 0.",
            "Number of patterns converted: 3.",
            "Number of patterns not converted: 2.",
            "Number of methods for which at least one pattern was converted: 2.",
            "Number of methods for which all patterns were converted: 1.",
        ];

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                SampleMembers.FooType,
                                                                SampleMembers.TextMethod("Bar1", SampleMembers.NullDescription, NegativeDescription),
                                                                SampleMembers.TextMethod("Bar2", SampleMembers.NullDescription, SampleMembers.UnknownDescription),
                                                                SampleMembers.TextMethod("Bar3", SampleMembers.UnknownDescription),
                                                                MethodMember("Ns.Foo.Bar4(System.String)", InheritDocTag("M:Ns.IBase.Bar4(System.String)")),
                                                                SampleMembers.TextMethod("Bar5"));
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestNonMethodInheritDocNotCounted()
    {
        string[] Expected =
        [
            "Number of methods: 1.",
            "Number of properties: 0.",
            "Number of patterns converted: 1.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 1.",
            "Number of methods for which all patterns were converted: 1.",
        ];

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                SampleMembers.FooType,
                                                                MethodMember("Ns.Foo.GetText", InheritDocTag("P:Ns.Foo.Text")),
                                                                SampleMembers.BarMethod);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestUnsupportedSignatureNotCounted()
    {
        string[] Expected =
        [
            "Number of methods: 1.",
            "Number of properties: 0.",
            "Number of patterns converted: 1.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 1.",
            "Number of methods for which all patterns were converted: 1.",
        ];

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                SampleMembers.FooType,
                                                                MethodMember("Ns.Foo.Bar1()", Param(SampleMembers.ParamName), ExceptionTag(ArgumentCref, SampleMembers.UnknownDescription)),
                                                                SampleMembers.BarMethod);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestUnresolvedExceptionNotCounted()
    {
        string[] Expected =
        [
            "Number of methods: 1.",
            "Number of properties: 0.",
            "Number of patterns converted: 1.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 1.",
            "Number of methods for which all patterns were converted: 1.",
        ];

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                SampleMembers.FooType,
                                                                MethodMember(SampleMembers.MethodFullName,
                                                                             Param(SampleMembers.ParamName),
                                                                             ExceptionTag("!:IOException", SampleMembers.UnknownDescription),
                                                                             ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription)));
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestEmptyDocumentation()
    {
        string[] Expected =
        [
            "Number of methods: 0.",
            "Number of properties: 0.",
            "Number of patterns converted: 0.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 0.",
            "Number of methods for which all patterns were converted: 0.",
        ];

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly());
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);
        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([.. Expected, .. Expected]));
    }

    [Test]
    public async Task TestCulture()
    {
        string[] Expected =
        [
            "Number of methods: <0>.",
            "Number of properties: <0>.",
            "Number of patterns converted: <0>.",
            "Number of patterns not converted: <0>.",
            "Number of methods for which at least one pattern was converted: <0>.",
            "Number of methods for which all patterns were converted: <0>.",
        ];

        ConverterOptions Options = new() { Culture = new MarkingCulture() };

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly());
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestCallbackThrows()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly());
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.IsThrowing = true;

        await Assert.ThatAsync(() => Conversion.Converter.PrintStatsAsync(), Throws.TypeOf<CallbackException>().With.Message.EqualTo("Callback failed on: Number of methods: 0.")).ConfigureAwait(false);
    }
}
