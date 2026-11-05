namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class PatternConversionTests
{
    private const string CopySignature = "Copy(System.String,System.Int32,System.Int32)";

    private static readonly object[] KnownPatternCaseList =
    [
        new object[]
        {
            """<paramref name="buffer" /> is null.""",
            "buffer is not null",
        },
        new object[]
        {
            """<paramref name="offset" /> is null.""",
            "offset is not null",
        },
        new object[]
        {
            """<paramref name="offset" /> was outside the bounds of <paramref name="buffer" />, or <paramref name="count" /> was negative, or the range specified by the combination of <paramref name="offset" /> and <paramref name="count" /> exceed the length of <paramref name="buffer" />.""",
            "offset >= 0 && count >= 0 && offset + count <= buffer.Length",
        },
        new object[]
        {
            """<paramref name="offset" /> is outside the bounds of <paramref name="buffer" />. -or- <paramref name="count" /> is negative. -or- The range specified by the combination of <paramref name="offset" /> and <paramref name="count" /> exceeds the length of <paramref name="buffer" />.""",
            "offset >= 0 && count >= 0 && offset + count <= buffer.Length",
        },
        new object[]
        {
            """The sum of <paramref name="offset" /> and <paramref name="count" /> is larger than the <paramref name="buffer" /> length.""",
            "offset + count <= buffer.Length",
        },
        new object[]
        {
            """<paramref name="offset" /> or <paramref name="count" /> is negative.""",
            "offset >= 0 && count >= 0",
        },
        new object[]
        {
            """<paramref name="buffer" /> is negative or zero.""",
            "buffer > 0",
        },
        new object[]
        {
            """<paramref name="offset" /> is negative, or is greater than the length of <paramref name="buffer" />.""",
            "offset >= 0 && offset <= buffer.Length",
        },
    ];

    private static readonly string[] KeywordList =
    [
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum",
        "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto",
        "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace",
        "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public",
        "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
        "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked",
        "unsafe", "ushort", "using", "virtual", "void", "volatile", "while",
    ];

    [TestCaseSource(nameof(KnownPatternCaseList))]
    public async Task TestKnownPattern(string description, string condition)
    {
        Precondition Expected = ContractBuilder.Precondition(condition, nameof(ArgumentOutOfRangeException), description);

        Assert.That(await ConvertCopyAsync(["buffer", "offset", "count"], ExceptionTag(ArgumentOutOfRangeCref, description)).ConfigureAwait(false), Is.EqualTo([Expected]));
    }

    [TestCaseSource(nameof(KnownPatternCaseList))]
    public async Task TestKnownPatternOtherParameterOrder(string description, string condition)
    {
        Precondition Expected = ContractBuilder.Precondition(condition, nameof(ArgumentOutOfRangeException), description);

        Assert.That(await ConvertCopyAsync(["count", "offset", "buffer"], ExceptionTag(ArgumentOutOfRangeCref, description)).ConfigureAwait(false), Is.EqualTo([Expected]));
    }

    [TestCase("buffer")]
    [TestCase("offset")]
    [TestCase("count")]
    public async Task TestNullCheckOnAnyParameter(string name)
    {
        string Description = $"""<paramref name="{name}" /> is null.""";

        Precondition Expected = ContractBuilder.Precondition($"{name} is not null", nameof(ArgumentNullException), Description);

        Assert.That(await ConvertCopyAsync(["buffer", "offset", "count"], ExceptionTag(ArgumentNullCref, Description)).ConfigureAwait(false), Is.EqualTo([Expected]));
    }

    [Test]
    public async Task TestSameSentenceOnDifferentParametersIsOnePattern()
    {
        const string BufferDescription = """<paramref name="buffer" /> is null.""";
        const string CountDescription = """<paramref name="count" /> is null.""";
        const string Pattern = """<paramref name="|P1|"/> is null.""";

        string Method = MethodMember($"{SampleMembers.TypeFullName}.{CopySignature}",
                                     Param("buffer"),
                                     Param("offset"),
                                     Param("count"),
                                     ExceptionTag(ArgumentNullCref, BufferDescription),
                                     ExceptionTag(ArgumentNullCref, CountDescription));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{Pattern}' found 2 time(s)."]));
    }

    [TestCase("""<paramref name="other" /> or <paramref name="text" /> is negative.""",
              """<paramref name="other" /> or <paramref name="|P1|"/> is negative.""")]
    [TestCase("""<paramref name="" /> or <paramref name="text" /> is negative.""",
              """<paramref name="" /> or <paramref name="|P1|"/> is negative.""")]
    public async Task TestUnknownNameNotNumberedInPattern(string description, string pattern)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", description));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{pattern}' found 1 time(s)."]));
    }

    [Test]
    public async Task TestSeveralExceptionsSameType()
    {
        const string Negative = """<paramref name="offset" /> or <paramref name="count" /> is negative.""";
        const string Sum = """The sum of <paramref name="offset" /> and <paramref name="count" /> is larger than the <paramref name="buffer" /> length.""";

        Precondition FirstExpected = ContractBuilder.Precondition("offset >= 0 && count >= 0", nameof(ArgumentOutOfRangeException), Negative);
        Precondition SecondExpected = ContractBuilder.Precondition("offset + count <= buffer.Length", nameof(ArgumentOutOfRangeException), Sum);

        Assert.That(await ConvertCopyAsync(["buffer", "offset", "count"], ExceptionTag(ArgumentOutOfRangeCref, Negative), ExceptionTag(ArgumentOutOfRangeCref, Sum)).ConfigureAwait(false),
                    Is.EqualTo([FirstExpected, SecondExpected]));
    }

    [TestCase("""<paramref name="text"/> is null.""")]
    [TestCase("""<paramref name="text"   /> is null.""")]
    [TestCase("""<paramref name="text" /> is <see langword="null" />.""")]
    [TestCase("""<paramref name="text" /> is <see langword="null"/>.""")]
    [TestCase("""<paramref name="text" /> is <see langword="null"   />.""")]
    [TestCase("""  <paramref name="text" />   is    null.  """)]
    [TestCase("""
        <paramref name="text" />
            is null.
        """)]
    public async Task TestNormalizedPattern(string description)
        => Assert.That(await ConvertBarConditionsAsync(description).ConfigureAwait(false), Is.EqualTo([SampleMembers.NullCondition]));

    [TestCase("""<paramref name="other" /> is null.""")]
    [TestCase("""<paramref name="text">text</paramref> is null.""")]
    [TestCase("""<paramref name="text" /> is <see langword="void" />.""")]
    [TestCase("""<paramref name="text" /> is Null.""")]
    public async Task TestUnmatchedPattern(string description)
    {
        string Method = SampleMembers.TextMethod("Bar", description);
        AssemblyContract Expected = SampleMembers.FooContract();

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    // Placeholders are written as text, since a <paramref> element is written back with a space before "/>" and would never match.
    [Test]
    public async Task TestUnassignedPlaceholderNotConsidered()
    {
        const string NoParameterPattern = "|P1| is wrong.";
        const string OneParameterPattern = """<paramref name="|P1|"/> or |P2| is wrong.""";
        const string OneParameterDescription = """<paramref name="text" /> or |P2| is wrong.""";
        const string ControlPattern = "The text is wrong.";

        PatternList Patterns = SamplePatterns.Create(new PatternFile
        {
            Patterns =
            [
                SamplePatterns.Entry(NoParameterPattern, "false"),
                SamplePatterns.Entry(OneParameterPattern, "false"),
                SamplePatterns.Entry(ControlPattern, "true"),
            ],
        });
        ConverterOptions Options = new() { Patterns = Patterns };
        string Method = SampleMembers.TextMethod("Bar", NoParameterPattern, OneParameterDescription, ControlPattern);

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Contract.Preconditions.Select(p => p.Condition), Is.EqualTo(["true"]));
    }

    [TestCaseSource(nameof(KeywordList))]
    public Task TestKeywordParameter(string name)
        => AssertParameterConditionAsync(name, $"@{name} is not null");

    [TestCase("var")]
    [TestCase("value")]
    [TestCase("nameof")]
    public Task TestContextualKeywordParameter(string name)
        => AssertParameterConditionAsync(name, $"{name} is not null");

    private static async Task AssertParameterConditionAsync(string name, string condition)
    {
        string Description = $"""<paramref name="{name}" /> is null.""";
        string Method = MethodMember(SampleMembers.MethodFullName, Param(name), ExceptionTag(ArgumentNullCref, Description));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Contract.Preconditions.Select(p => p.Condition), Is.EqualTo([condition]));
    }

    [Test]
    public async Task TestLangwordReplacedInPattern()
    {
        const string Description = """<paramref name="text" /> is <see langword="true" />, <see langword="false" /> or <see langword="null" />.""";
        const string Pattern = """<paramref name="|P1|"/> is true, false or null.""";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", Description));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{Pattern}' found 1 time(s)."]));
    }

    [TestCase("""<paramref name="text" /> is <see langword="void" />.""",
              """<paramref name="|P1|"/> is <see langword="void" />.""")]
    [TestCase("""<paramref name="text" /> is <see langword="" />.""",
              """<paramref name="|P1|"/> is <see langword="" />.""")]
    public async Task TestUnsupportedLangwordNotReplacedInPattern(string description, string pattern)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", description));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{pattern}' found 1 time(s)."]));
    }

    [Test]
    public async Task TestAllOccurrencesReplacedInPattern()
    {
        const string Description = """<paramref name="text" /> and <paramref name="text" /> are <see langword="null" /> or <see langword="null" />.""";
        const string Pattern = """<paramref name="|P1|"/> and <paramref name="|P1|"/> are null or null.""";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", Description));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{Pattern}' found 1 time(s)."]));
    }

    [Test]
    public async Task TestOnlyOccurrencesReplacedInPattern()
    {
        const string Description = """<notparamref name="text" /> and <paramref name="text" /> are <notsee langword="null" /> or <see langword="null" />.""";
        const string Pattern = """<notparamref name="text" /> and <paramref name="|P1|"/> are <notsee langword="null" /> or null.""";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", Description));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{Pattern}' found 1 time(s)."]));
    }

    [Test]
    public async Task TestNoKnownPatternByDefault()
    {
        AssemblyContract Expected = SampleMembers.FooContract();

        using TestConversion Conversion = TestConversion.Create(ConverterOptions.Empty, SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
        Assert.That(Conversion.Recorder.InformationList, Does.Contain("Number of patterns not converted: 1."));
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task TestEmptyDescriptionIgnored(string description)
    {
        AssemblyContract Expected = SampleMembers.FooContract();

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", description));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public async Task TestNonEmptyElementNotReplacedInPattern()
    {
        const string Description = """<paramref name="text">text</paramref> and <paramref name="text" /> are <see langword="null"></see> or <see langword="null" />.""";
        const string Pattern = """<paramref name="text">text</paramref> and <paramref name="|P1|"/> are <see langword="null"></see> or null.""";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", Description));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{Pattern}' found 1 time(s)."]));
    }

    private static async Task<ImmutableArray<Precondition>> ConvertCopyAsync(IEnumerable<string> parameters, params IEnumerable<string> exceptions)
    {
        string Method = MethodMember($"{SampleMembers.TypeFullName}.{CopySignature}", [.. parameters.Select(Param), .. exceptions]);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Contract.Preconditions;
    }

    private static async Task<IEnumerable<string>> ConvertBarConditionsAsync(string description)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", description));
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return [.. Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Contract.Preconditions.Select(p => p.Condition)];
    }
}
