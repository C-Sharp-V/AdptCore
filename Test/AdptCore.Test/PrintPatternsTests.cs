namespace CSharpV.Adpt.Core.Test;

using System;
using System.Threading.Tasks;
using NUnit.Framework;

[TestFixture]
internal sealed class PrintPatternsTests
{
    private const string Bad = """<paramref name="text" /> is bad.""";
    private const string Wrong = """<paramref name="text" /> is wrong.""";
    private const string UnknownMessage = $"Pattern '{SampleMembers.UnknownPattern}' found 2 time(s).";
    private const string WrongMessage = """Pattern '<paramref name="|P1|"/> is wrong.' found 1 time(s).""";
    private const string BadMessage = """Pattern '<paramref name="|P1|"/> is bad.' found 1 time(s).""";

    [Test]
    public async Task TestNotConverted()
    {
        using TestConversion Conversion = CreateConversion();

        await Assert.ThatAsync(() => Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 1),
                               Throws.InvalidOperationException.With.Message.EqualTo("The conversion has not been performed successfully.")).ConfigureAwait(false);
    }

    [Test]
    public async Task TestNegativeMax()
    {
        using TestConversion Conversion = CreateConversion();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        await Assert.ThatAsync(() => Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: -1),
                               Throws.TypeOf<ArgumentOutOfRangeException>().With.Property(nameof(ArgumentOutOfRangeException.ParamName)).EqualTo("maxPatternToDisplay")).ConfigureAwait(false);
    }

    [Test]
    public async Task TestNegativeMaxCheckedBeforeState()
    {
        using TestConversion Conversion = CreateConversion();

        await Assert.ThatAsync(() => Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: -1), Throws.TypeOf<ArgumentOutOfRangeException>()).ConfigureAwait(false);
    }

    [Test]
    public async Task TestOrder()
        => Assert.That(await PrintAsync(maxPatternToDisplay: 10).ConfigureAwait(false), Is.EqualTo([UnknownMessage, WrongMessage, BadMessage]));

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public async Task TestClip(int maxPatternToDisplay)
    {
        string[] AllMessages = [UnknownMessage, WrongMessage, BadMessage];

        Assert.That(await PrintAsync(maxPatternToDisplay).ConfigureAwait(false), Is.EqualTo(AllMessages[..maxPatternToDisplay]));
    }

    [Test]
    public async Task TestPrintTwice()
    {
        using TestConversion Conversion = CreateConversion();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 1).ConfigureAwait(false);
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 1).ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([UnknownMessage, UnknownMessage]));
    }

    [Test]
    public async Task TestCallbackThrows()
    {
        using TestConversion Conversion = CreateConversion();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.IsThrowing = true;

        await Assert.ThatAsync(() => Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 1),
                               Throws.TypeOf<CallbackException>().With.Message.EqualTo($"Callback failed on: {UnknownMessage}")).ConfigureAwait(false);
    }

    [Test]
    public async Task TestCulture()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, Culture = new MarkingCulture() };

        using TestConversion Conversion = CreateConversion(Options);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 1).ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{SampleMembers.UnknownPattern}' found <2> time(s)."]));
    }

    private static TestConversion CreateConversion()
        => CreateConversion(SamplePatterns.Options);

    private static TestConversion CreateConversion(ConverterOptions options)
        => TestConversion.Create(options,
                                 ContractBuilder.Assembly(),
                                 SampleMembers.FooType,
                                 SampleMembers.TextMethod("Bar1", SampleMembers.UnknownDescription),
                                 SampleMembers.TextMethod("Bar2", SampleMembers.UnknownDescription, Wrong),
                                 SampleMembers.TextMethod("Bar3", Bad));

    private static async Task<string[]> PrintAsync(int maxPatternToDisplay)
    {
        using TestConversion Conversion = CreateConversion();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay).ConfigureAwait(false);

        return [.. Conversion.Recorder.InformationList];
    }
}
