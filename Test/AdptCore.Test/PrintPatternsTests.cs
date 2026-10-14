namespace CSharpV.Adpt.Core.Test;

using System;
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
    public void TestNotConverted()
    {
        using TestConversion Conversion = CreateConversion();

        Assert.That(() => Conversion.Converter.PrintPatterns(maxPatternToDisplay: 1),
                    Throws.InvalidOperationException.With.Message.EqualTo("The conversion has not been performed successfully."));
    }

    [Test]
    public void TestNegativeMax()
    {
        using TestConversion Conversion = CreateConversion();
        Assert.That(Conversion.Convert(), Is.True);

        Assert.That(() => Conversion.Converter.PrintPatterns(maxPatternToDisplay: -1),
                    Throws.TypeOf<ArgumentOutOfRangeException>().With.Property(nameof(ArgumentOutOfRangeException.ParamName)).EqualTo("maxPatternToDisplay"));
    }

    [Test]
    public void TestNegativeMaxCheckedBeforeState()
    {
        using TestConversion Conversion = CreateConversion();

        Assert.That(() => Conversion.Converter.PrintPatterns(maxPatternToDisplay: -1), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void TestOrder()
        => Assert.That(Print(maxPatternToDisplay: 10), Is.EqualTo([UnknownMessage, WrongMessage, BadMessage]));

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void TestClip(int maxPatternToDisplay)
    {
        string[] AllMessages = [UnknownMessage, WrongMessage, BadMessage];

        Assert.That(Print(maxPatternToDisplay), Is.EqualTo(AllMessages[..maxPatternToDisplay]));
    }

    [Test]
    public void TestPrintTwice()
    {
        using TestConversion Conversion = CreateConversion();
        Assert.That(Conversion.Convert(), Is.True);
        Conversion.Recorder.Clear();

        Conversion.Converter.PrintPatterns(maxPatternToDisplay: 1);
        Conversion.Converter.PrintPatterns(maxPatternToDisplay: 1);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([UnknownMessage, UnknownMessage]));
    }

    [Test]
    public void TestCallbackThrows()
    {
        using TestConversion Conversion = CreateConversion();
        Assert.That(Conversion.Convert(), Is.True);
        Conversion.Recorder.IsThrowing = true;

        Assert.That(() => Conversion.Converter.PrintPatterns(maxPatternToDisplay: 1),
                    Throws.TypeOf<CallbackException>().With.Message.EqualTo($"Callback failed on: {UnknownMessage}"));
    }

    private static TestConversion CreateConversion()
        => TestConversion.Create(ContractBuilder.Assembly(),
                                 SampleMembers.FooType,
                                 SampleMembers.TextMethod("Bar1", SampleMembers.UnknownDescription),
                                 SampleMembers.TextMethod("Bar2", SampleMembers.UnknownDescription, Wrong),
                                 SampleMembers.TextMethod("Bar3", Bad));

    private static string[] Print(int maxPatternToDisplay)
    {
        using TestConversion Conversion = CreateConversion();
        Assert.That(Conversion.Convert(), Is.True);
        Conversion.Recorder.Clear();

        Conversion.Converter.PrintPatterns(maxPatternToDisplay);

        return [.. Conversion.Recorder.InformationList];
    }
}
