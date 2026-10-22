namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;

internal static class SamplePatterns
{
    public const string FormatVersion = "1.0";

    public static PatternFile KnownFile => new()
    {
        FormatVersion = FormatVersion,
        Patterns =
        [
            Entry("""<paramref name="|P1|"/> is null.""", "|P1| is not null"),
            Entry("""<paramref name="|R|"/> is null.""", "|R| is not null"),
            Entry("""<paramref name="|P1|"/> was outside the bounds of <paramref name="|P2|"/>, or <paramref name="|P3|"/> was negative, or the range specified by the combination of <paramref name="|P1|"/> and <paramref name="|P3|"/> exceed the length of <paramref name="|P2|"/>.""", "|P1| >= 0 && |P3| >= 0 && |P1| + |P3| <= |P2|.Length"),
            Entry("""<paramref name="|P1|"/> is outside the bounds of <paramref name="|P2|"/>. -or- <paramref name="|P3|"/> is negative. -or- The range specified by the combination of <paramref name="|P1|"/> and <paramref name="|P3|"/> exceeds the length of <paramref name="|P2|"/>.""", "|P1| >= 0 && |P3| >= 0 && |P1| + |P3| <= |P2|.Length"),
            Entry("""The sum of <paramref name="|P1|"/> and <paramref name="|P2|"/> is larger than the <paramref name="|P3|"/> length.""", "|P1| + |P2| <= |P3|.Length"),
            Entry("""<paramref name="|P1|"/> or <paramref name="|P2|"/> is negative.""", "|P1| >= 0 && |P2| >= 0"),
            Entry("""<paramref name="|P1|"/> is negative or zero.""", "|P1| > 0"),
            Entry("""<paramref name="|P1|"/> is negative, or is greater than the length of <paramref name="|P2|"/>.""", "|P1| >= 0 && |P1| <= |P2|.Length"),
        ],
    };

    public static PatternList Known { get; } = Create(KnownFile);

    public static ConverterOptions Options { get; } = new() { Patterns = Known };

    public static PatternEntry Entry(string pattern, string condition)
        => new() { Pattern = pattern, Condition = condition };

    public static PatternList Create(PatternFile file)
    {
        List<string> ProblemList = [];

        return PatternList.TryCreate(file, ProblemList.Add, out PatternList Result)
            ? Result
            : throw new InvalidOperationException(string.Join(Environment.NewLine, ProblemList));
    }
}
