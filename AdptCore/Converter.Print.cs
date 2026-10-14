namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Extensions.Logging;

/// <content>
/// Contains the printing of patterns and statistics.
/// </content>
public sealed partial class Converter
{
    /// <summary>
    /// Sends the patterns encountered during the conversion to the client, the most frequent first.
    /// </summary>
    /// <param name="maxPatternToDisplay">The maximum number of patterns to send.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxPatternToDisplay"/> is negative.</exception>
    /// <exception cref="InvalidOperationException"><see cref="IsConverted"/> is <see langword="false"/>.</exception>
    public void PrintPatterns(int maxPatternToDisplay)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxPatternToDisplay);
        ThrowIfNotConverted();

        List<string> PatternList = [.. EncounteredPatternTable.Keys];
        PatternList.Sort(ComparePatterns);

        foreach (string Pattern in PatternList.Take(maxPatternToDisplay))
            MessageCallback(LogLevel.Information, string.Create(CultureInfo.CurrentCulture, $"Pattern '{Pattern}' found {EncounteredPatternTable[Pattern]} time(s)."));
    }

    /// <summary>
    /// Sends statistics about the conversion to the client.
    /// </summary>
    /// <exception cref="InvalidOperationException"><see cref="IsConverted"/> is <see langword="false"/>.</exception>
    public void PrintStats()
    {
        ThrowIfNotConverted();

        int NonConvertedPatternCount = EncounteredPatternTable.Values.Sum() - ConvertedPatternCount;

        PrintStat("Number of methods", MethodCount);
        PrintStat("Number of patterns converted", ConvertedPatternCount);
        PrintStat("Number of patterns not converted", NonConvertedPatternCount);
        PrintStat("Number of methods for which at least one pattern was converted", ConvertedMethodCount);
        PrintStat("Number of methods for which all patterns were converted", FullyConvertedMethodCount);
    }

    private void ThrowIfNotConverted()
    {
        if (!IsConverted)
            throw new InvalidOperationException("The conversion has not been performed successfully.");
    }

    // Highest count first, then descending ordinal order of the patterns themselves.
    private int ComparePatterns(string x, string y)
    {
        int CountComparison = EncounteredPatternTable[y].CompareTo(EncounteredPatternTable[x]);

        return CountComparison != 0 ? CountComparison : string.CompareOrdinal(y, x);
    }

    private void PrintStat(string message, int value)
        => MessageCallback(LogLevel.Information, string.Create(CultureInfo.CurrentCulture, $"{message}: {value}."));
}
