namespace CSharpV.Adpt.Core.Test;

using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class PrintStatsTests
{
    private const string NegativeDescription = """<paramref name="text" /> is negative or zero.""";

    [Test]
    public void TestNotConverted()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly());

        Assert.That(Conversion.Converter.PrintStats, Throws.InvalidOperationException.With.Message.EqualTo("The conversion has not been performed successfully."));
    }

    [Test]
    public void TestMessages()
    {
        string[] Expected =
        [
            "Number of methods: 5.",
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
        Assert.That(Conversion.Convert(), Is.True);
        Conversion.Recorder.Clear();

        Conversion.Converter.PrintStats();

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public void TestNonMethodInheritDocNotCounted()
    {
        string[] Expected =
        [
            "Number of methods: 1.",
            "Number of patterns converted: 1.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 1.",
            "Number of methods for which all patterns were converted: 1.",
        ];

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                SampleMembers.FooType,
                                                                MethodMember("Ns.Foo.GetText", InheritDocTag("P:Ns.Foo.Text")),
                                                                SampleMembers.BarMethod);
        Assert.That(Conversion.Convert(), Is.True);
        Conversion.Recorder.Clear();

        Conversion.Converter.PrintStats();

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public void TestUnsupportedSignatureNotCounted()
    {
        string[] Expected =
        [
            "Number of methods: 1.",
            "Number of patterns converted: 1.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 1.",
            "Number of methods for which all patterns were converted: 1.",
        ];

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                SampleMembers.FooType,
                                                                MethodMember("Ns.Foo.Bar1()", Param(SampleMembers.ParamName), ExceptionTag(ArgumentCref, SampleMembers.UnknownDescription)),
                                                                SampleMembers.BarMethod);
        Assert.That(Conversion.Convert(), Is.True);
        Conversion.Recorder.Clear();

        Conversion.Converter.PrintStats();

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public void TestEmptyDocumentation()
    {
        string[] Expected =
        [
            "Number of methods: 0.",
            "Number of patterns converted: 0.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 0.",
            "Number of methods for which all patterns were converted: 0.",
        ];

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly());
        Assert.That(Conversion.Convert(), Is.True);
        Conversion.Recorder.Clear();

        Conversion.Converter.PrintStats();
        Conversion.Converter.PrintStats();

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([.. Expected, .. Expected]));
    }

    [Test]
    public void TestCallbackThrows()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly());
        Assert.That(Conversion.Convert(), Is.True);
        Conversion.Recorder.IsThrowing = true;

        Assert.That(Conversion.Converter.PrintStats, Throws.TypeOf<CallbackException>().With.Message.EqualTo("Callback failed on: Number of methods: 0."));
    }
}
