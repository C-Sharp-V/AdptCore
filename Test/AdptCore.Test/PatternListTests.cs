namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class PatternListTests
{
    private const string NullPattern = """<paramref name="|P1|"/> is null.""";
    private const string NullCondition = "|P1| is not null";
    private const string WrongPattern = """<paramref name="|P1|"/> is wrong.""";
    private const string CompareSignature = "Compare(System.Int32,System.Int32)";

    [Test]
    public void TestEmpty()
        => Assert.That(PatternList.Empty.Count, Is.Zero);

    [Test]
    public void TestKnown()
        => Assert.That(SamplePatterns.Known.Count, Is.EqualTo(SamplePatterns.KnownFile.Patterns.Length));

    [Test]
    public void TestEmptyFile()
    {
        List<string> ProblemList = [];

        bool IsCreated = PatternList.TryCreate(PatternFile.Empty, ProblemList.Add, out PatternList List);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsCreated, Is.True);
        Assert.That(ProblemList, Is.Empty);
        Assert.That(List.Count, Is.Zero);
    }

    [TestCase("""<paramref name="|P1|"/> is null.""", "|P1| is not null")]
    [TestCase("""  <paramref name="|P1|"/>   is null.  """, "|P1| is not null")]
    [TestCase("""<paramref name="|P1|"   /> is null.""", "|P1| is not null")]
    [TestCase("""<paramref name="|P1|"/> is <see langword="null" />.""", "|P1| is not null")]
    [TestCase("""<paramref name="|P3|"/> is null.""", "|P3| is not null")]
    [TestCase("""
        <paramref name="|P12|"/>
            is null.
        """, "  |P12| is not null  ")]
    public async Task TestNormalizedPattern(string pattern, string condition)
    {
        PatternList List = SamplePatterns.Create(File(SamplePatterns.Entry(pattern, condition)));

        Assert.That(await ConvertBarAsync(List, SampleMembers.NullDescription).ConfigureAwait(false), Is.EqualTo([SampleMembers.NullCondition]));
    }

    [Test]
    public async Task TestRenumbered()
    {
        const string Pattern = """<paramref name="|P2|" /> is greater than <paramref name="|P1|"/>.""";
        const string Condition = "|P2| <= |P1|";
        const string Description = """<paramref name="b" /> is greater than <paramref name="a" />.""";

        PatternList List = SamplePatterns.Create(File(SamplePatterns.Entry(Pattern, Condition)));

        Assert.That(await ConvertCompareAsync(List, Description).ConfigureAwait(false), Is.EqualTo(["b <= a"]));
    }

    [Test]
    public async Task TestRenumberedWithOrOperator()
    {
        const string Pattern = """<paramref name="|P2|"/> or <paramref name="|P1|"/> is wrong.""";
        const string Condition = "|P1| is null || |P2| > 0";
        const string Description = """<paramref name="a" /> or <paramref name="b" /> is wrong.""";

        PatternList List = SamplePatterns.Create(File(SamplePatterns.Entry(Pattern, Condition)));

        Assert.That(await ConvertCompareAsync(List, Description).ConfigureAwait(false), Is.EqualTo(["b is null || a > 0"]));
    }

    [Test]
    public async Task TestConditionWhitespaceKept()
    {
        const string Condition = "  |P1|  is not \"  \"  ";

        PatternList List = SamplePatterns.Create(File(SamplePatterns.Entry(NullPattern, Condition)));

        Assert.That(await ConvertBarAsync(List, SampleMembers.NullDescription).ConfigureAwait(false), Is.EqualTo(["text  is not \"  \""]));
    }

    [Test]
    public async Task TestOtherTextNotPlaceholder()
    {
        const string Condition = "|P0| + |P01| + |P| + |Px| + |P1| | |r|";

        PatternList List = SamplePatterns.Create(File(SamplePatterns.Entry(NullPattern, Condition)));

        Assert.That(await ConvertBarAsync(List, SampleMembers.NullDescription).ConfigureAwait(false), Is.EqualTo(["|P0| + |P01| + |P| + |Px| + text | |r|"]));
    }

    [Test]
    public async Task TestOtherParamrefNameKept()
    {
        const string Pattern = """<paramref name="other" /> or <paramref name="|P1|"/> is null.""";
        const string Description = """<paramref name="other" /> or <paramref name="text" /> is null.""";

        PatternList List = SamplePatterns.Create(File(SamplePatterns.Entry(Pattern, NullCondition)));

        Assert.That(await ConvertBarAsync(List, Description).ConfigureAwait(false), Is.EqualTo([SampleMembers.NullCondition]));
    }

    [TestCase("", NullCondition, "Patterns[0]: the pattern is empty.")]
    [TestCase("   ", NullCondition, "Patterns[0]: the pattern is empty.")]
    [TestCase(NullPattern, "", "Patterns[0]: the condition is empty.")]
    [TestCase(NullPattern, "   ", "Patterns[0]: the condition is empty.")]
    [TestCase(WrongPattern, "|P2| > 0", "Patterns[0]: the condition uses '|P2|', which is not in the pattern.")]
    [TestCase(WrongPattern, "|R| is not null", "Patterns[0]: the condition uses '|R|', which is not in the pattern.")]
    [TestCase("|P1| is wrong.", "|P1| > 0", "Patterns[0]: the condition uses '|P1|', which is not in the pattern.")]
    [TestCase("""<paramref name="|P1|">x</paramref> is wrong.""", "|P1| > 0", "Patterns[0]: the condition uses '|P1|', which is not in the pattern.")]
    [TestCase("""Wrong <paramref name="|P1|""", "|P1| > 0", "Patterns[0]: the condition uses '|P1|', which is not in the pattern.")]
    [TestCase("""Wrong <paramref name="|P1|" """, "|P1| > 0", "Patterns[0]: the condition uses '|P1|', which is not in the pattern.")]
    public void TestProblem(string pattern, string condition, string message)
        => Assert.That(CheckProblems(SamplePatterns.Entry(pattern, condition)), Is.EqualTo([message]));

    [Test]
    public void TestEmptyPatternAndCondition()
    {
        string[] Expected =
        [
            "Patterns[0]: the pattern is empty.",
            "Patterns[0]: the condition is empty.",
        ];

        Assert.That(CheckProblems(SamplePatterns.Entry(string.Empty, string.Empty)), Is.EqualTo(Expected));
    }

    [Test]
    public void TestPlaceholdersNotCheckedWithEmptyPattern()
        => Assert.That(CheckProblems(SamplePatterns.Entry(string.Empty, "|P1| + |R|")), Is.EqualTo(["Patterns[0]: the pattern is empty."]));

    [Test]
    public void TestUnknownPlaceholdersReportedOnceInOrder()
    {
        string[] Expected =
        [
            "Patterns[0]: the condition uses '|P3|', which is not in the pattern.",
            "Patterns[0]: the condition uses '|R|', which is not in the pattern.",
        ];

        Assert.That(CheckProblems(SamplePatterns.Entry(WrongPattern, "|P3| + |R| + |P3| + |P1|")), Is.EqualTo(Expected));
    }

    [Test]
    public void TestDuplicatePattern()
    {
        const string RenumberedPattern = """<paramref name="|P2|" /> is null.""";

        string[] Expected =
        [
            "Patterns[1]: the pattern is the same as in Patterns[0].",
            "Patterns[2]: the pattern is the same as in Patterns[0].",
        ];

        Assert.That(CheckProblems(SamplePatterns.Entry(NullPattern, NullCondition),
                                  SamplePatterns.Entry(RenumberedPattern, "|P2| is not null"),
                                  SamplePatterns.Entry(NullPattern, "|P1| != null")),
                    Is.EqualTo(Expected));
    }

    [Test]
    public void TestDuplicateOfInvalidEntry()
    {
        string[] Expected =
        [
            "Patterns[0]: the condition is empty.",
            "Patterns[1]: the pattern is the same as in Patterns[0].",
        ];

        Assert.That(CheckProblems(SamplePatterns.Entry(NullPattern, string.Empty), SamplePatterns.Entry(NullPattern, NullCondition)), Is.EqualTo(Expected));
    }

    [Test]
    public void TestNullEntry()
    {
        PatternEntry NullEntry = Sample.CreateNull<PatternEntry>();

        string[] Expected =
        [
            "Patterns[0]: the entry is null.",
            "Patterns[2]: the pattern is empty.",
        ];

        Assert.That(CheckProblems(NullEntry, SamplePatterns.Entry(NullPattern, NullCondition), SamplePatterns.Entry(string.Empty, NullCondition)), Is.EqualTo(Expected));
    }

    [Test]
    public void TestFailureGivesEmptyList()
    {
        List<string> ProblemList = [];

        bool IsCreated = PatternList.TryCreate(File(SamplePatterns.Entry(NullPattern, NullCondition), SamplePatterns.Entry(string.Empty, NullCondition)),
                                               ProblemList.Add,
                                               out PatternList List);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsCreated, Is.False);
        Assert.That(ProblemList, Has.Count.EqualTo(1));
        Assert.That(List, Is.SameAs(PatternList.Empty));
    }

    [Test]
    public void TestFormatVersionNotChecked()
    {
        List<string> ProblemList = [];
        PatternFile Content = new() { FormatVersion = "2.0", Patterns = [SamplePatterns.Entry(NullPattern, NullCondition)] };

        bool IsCreated = PatternList.TryCreate(Content, ProblemList.Add, out PatternList List);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsCreated, Is.True);
        Assert.That(List.Count, Is.EqualTo(1));
    }

    [Test]
    public void TestCallbackExceptionNotCaught()
    {
        PatternFile Content = File(SamplePatterns.Entry(string.Empty, NullCondition));

        Assert.That(() => PatternList.TryCreate(Content, p => throw new CallbackException(p), out _), Throws.TypeOf<CallbackException>());
    }

    [Test]
    public void TestNullArguments()
    {
        PatternFile NullFile = Sample.CreateNull<PatternFile>();
        Action<string> NullCallback = Sample.CreateNull<Action<string>>();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => PatternList.TryCreate(NullFile, static p => { }, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("file"));
        Assert.That(() => PatternList.TryCreate(PatternFile.Empty, NullCallback, out _),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("reportProblem"));
    }

    private static PatternFile File(params ImmutableArray<PatternEntry> entries)
        => new() { FormatVersion = SamplePatterns.FormatVersion, Patterns = entries };

    private static List<string> CheckProblems(params ImmutableArray<PatternEntry> entries)
    {
        List<string> ProblemList = [];

        Assert.That(PatternList.TryCreate(File(entries), ProblemList.Add, out _), Is.False);
        return ProblemList;
    }

    private static async Task<IEnumerable<string>> ConvertBarAsync(PatternList list, string description)
    {
        ConverterOptions Options = new() { Patterns = list };

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", description));
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return [.. Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Contract.Preconditions.Select(p => p.Condition)];
    }

    private static async Task<IEnumerable<string>> ConvertCompareAsync(PatternList list, string description)
    {
        ConverterOptions Options = new() { Patterns = list };
        string Method = MethodMember($"{SampleMembers.TypeFullName}.{CompareSignature}", Param("a"), Param("b"), ExceptionTag(ArgumentCref, description));

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return [.. Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Contract.Preconditions.Select(p => p.Condition)];
    }
}
