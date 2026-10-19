namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class PatternConversionTests
{
    private const string CopySignature = "Copy(System.String,System.Int32,System.Int32)";

    [TestCase("""<paramref name="buffer" /> is null.""",
              "buffer is not null")]
    [TestCase("""<paramref name="offset" /> is null.""",
              "offset is not null")]
    [TestCase("""<paramref name="offset" /> was outside the bounds of <paramref name="buffer" />, or <paramref name="count" /> was negative, or the range specified by the combination of <paramref name="offset" /> and <paramref name="count" /> exceed the length of <paramref name="buffer" />.""",
              "offset >= 0 && count >= 0 && offset + count <= buffer.Length")]
    [TestCase("""<paramref name="offset" /> is outside the bounds of <paramref name="buffer" />. -or- <paramref name="count" /> is negative. -or- The range specified by the combination of <paramref name="offset" /> and <paramref name="count" /> exceeds the length of <paramref name="buffer" />.""",
              "offset >= 0 && count >= 0 && offset + count <= buffer.Length")]
    [TestCase("""The sum of <paramref name="offset" /> and <paramref name="count" /> is larger than the <paramref name="buffer" /> length.""",
              "offset + count <= buffer.Length")]
    [TestCase("""<paramref name="offset" /> or <paramref name="count" /> is negative.""",
              "offset >= 0 && count >= 0")]
    [TestCase("""<paramref name="buffer" /> is negative or zero.""",
              "buffer > 0")]
    [TestCase("""<paramref name="offset" /> is negative, or is greater than the length of <paramref name="buffer" />.""",
              "offset >= 0 && offset <= buffer.Length")]
    public void TestKnownPattern(string description, string condition)
    {
        Precondition Expected = ContractBuilder.Precondition(condition, nameof(ArgumentOutOfRangeException), description);

        Assert.That(ConvertCopy(["buffer", "offset", "count"], ExceptionTag(ArgumentOutOfRangeCref, description)), Is.EqualTo([Expected]));
    }

    [Test]
    public void TestParameterNumberedByPosition()
    {
        const string Description = """<paramref name="buffer" /> is null.""";

        Precondition Expected = ContractBuilder.Precondition("buffer is not null", nameof(ArgumentNullException), Description);

        Assert.That(ConvertCopy(["count", "buffer", "offset"], ExceptionTag(ArgumentNullCref, Description)), Is.EqualTo([Expected]));
    }

    [Test]
    public void TestSeveralExceptionsSameType()
    {
        const string Negative = """<paramref name="offset" /> or <paramref name="count" /> is negative.""";
        const string Sum = """The sum of <paramref name="offset" /> and <paramref name="count" /> is larger than the <paramref name="buffer" /> length.""";

        Precondition FirstExpected = ContractBuilder.Precondition("offset >= 0 && count >= 0", nameof(ArgumentOutOfRangeException), Negative);
        Precondition SecondExpected = ContractBuilder.Precondition("offset + count <= buffer.Length", nameof(ArgumentOutOfRangeException), Sum);

        Assert.That(ConvertCopy(["buffer", "offset", "count"], ExceptionTag(ArgumentOutOfRangeCref, Negative), ExceptionTag(ArgumentOutOfRangeCref, Sum)),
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
    public void TestNormalizedPattern(string description)
        => Assert.That(ConvertBarConditions(description), Is.EqualTo([SampleMembers.NullCondition]));

    [TestCase("""<paramref name="other" /> is null.""")]
    [TestCase("""<paramref name="text">text</paramref> is null.""")]
    [TestCase("""<paramref name="text" /> is <see langword="void" />.""")]
    [TestCase("""<paramref name="text" /> is Null.""")]
    public void TestUnmatchedPattern(string description)
    {
        string Method = SampleMembers.TextMethod("Bar", description);
        AssemblyContract Expected = SampleMembers.FooContract();

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase("class", "@class is not null")]
    [TestCase("int", "@int is not null")]
    [TestCase("this", "@this is not null")]
    [TestCase("var", "var is not null")]
    [TestCase("value", "value is not null")]
    [TestCase("nameof", "nameof is not null")]
    public void TestKeywordParameter(string name, string condition)
    {
        string Description = $"""<paramref name="{name}" /> is null.""";
        string Method = MethodMember(SampleMembers.MethodFullName, Param(name), ExceptionTag(ArgumentNullCref, Description));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Preconditions.Select(p => p.Condition), Is.EqualTo([condition]));
    }

    [Test]
    public void TestLangwordReplacedInPattern()
    {
        const string Description = """<paramref name="text" /> is <see langword="true" />, <see langword="false" /> or <see langword="null" />.""";
        const string Pattern = """<paramref name="|P1|"/> is true, false or null.""";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", Description));
        bool IsSuccess = Conversion.Convert();
        Conversion.Recorder.Clear();
        Conversion.Converter.PrintPatterns(maxPatternToDisplay: 10);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{Pattern}' found 1 time(s)."]));
    }

    [Test]
    public void TestAllOccurrencesReplacedInPattern()
    {
        const string Description = """<paramref name="text" /> and <paramref name="text" /> are <see langword="null" /> or <see langword="null" />.""";
        const string Pattern = """<paramref name="|P1|"/> and <paramref name="|P1|"/> are null or null.""";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", Description));
        bool IsSuccess = Conversion.Convert();
        Conversion.Recorder.Clear();
        Conversion.Converter.PrintPatterns(maxPatternToDisplay: 10);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{Pattern}' found 1 time(s)."]));
    }

    [Test]
    public void TestOnlyOccurrencesReplacedInPattern()
    {
        const string Description = """<notparamref name="text" /> and <paramref name="text" /> are <notsee langword="null" /> or <see langword="null" />.""";
        const string Pattern = """<notparamref name="text" /> and <paramref name="|P1|"/> are <notsee langword="null" /> or null.""";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", Description));
        bool IsSuccess = Conversion.Convert();
        Conversion.Recorder.Clear();
        Conversion.Converter.PrintPatterns(maxPatternToDisplay: 10);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{Pattern}' found 1 time(s)."]));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void TestEmptyDescriptionIgnored(string description)
    {
        AssemblyContract Expected = SampleMembers.FooContract();

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", description));
        bool IsSuccess = Conversion.Convert();
        Conversion.Recorder.Clear();
        Conversion.Converter.PrintPatterns(maxPatternToDisplay: 10);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public void TestNonEmptyElementNotReplacedInPattern()
    {
        const string Description = """<paramref name="text">text</paramref> and <paramref name="text" /> are <see langword="null"></see> or <see langword="null" />.""";
        const string Pattern = """<paramref name="text">text</paramref> and <paramref name="|P1|"/> are <see langword="null"></see> or null.""";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", Description));
        bool IsSuccess = Conversion.Convert();
        Conversion.Recorder.Clear();
        Conversion.Converter.PrintPatterns(maxPatternToDisplay: 10);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{Pattern}' found 1 time(s)."]));
    }

    private static ImmutableArray<Precondition> ConvertCopy(IEnumerable<string> parameters, params IEnumerable<string> exceptions)
    {
        string Method = MethodMember($"{SampleMembers.TypeFullName}.{CopySignature}", [.. parameters.Select(Param), .. exceptions]);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        Assert.That(Conversion.Convert(), Is.True);

        return Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Preconditions;
    }

    private static IEnumerable<string> ConvertBarConditions(string description)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", description));
        Assert.That(Conversion.Convert(), Is.True);

        return [.. Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Preconditions.Select(p => p.Condition)];
    }
}
