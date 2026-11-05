namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxPatternToDisplay"/> is negative.</exception>
    /// <exception cref="InvalidOperationException"><see cref="IsConverted"/> is <see langword="false"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
    public async Task PrintPatternsAsync(int maxPatternToDisplay, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxPatternToDisplay);
        ThrowIfNotConverted();

        List<string> PatternList = [.. EncounteredPatternTable.Keys];
        PatternList.Sort(ComparePatterns);

        foreach (string Pattern in PatternList.Take(maxPatternToDisplay))
            await PrintAsync(string.Create(Options.Culture, $"Pattern '{Pattern}' found {EncounteredPatternTable[Pattern]} time(s)."), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends statistics about the conversion to the client.
    /// </summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException"><see cref="IsConverted"/> is <see langword="false"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
    public async Task PrintStatsAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfNotConverted();

        int NonConvertedPatternCount = EncounteredPatternTable.Values.Sum() - ConvertedPatternCount;

        await PrintStatAsync("Number of methods", MethodCount, cancellationToken).ConfigureAwait(false);
        await PrintStatAsync("Number of properties", PropertyCount, cancellationToken).ConfigureAwait(false);
        await PrintStatAsync("Number of patterns converted", ConvertedPatternCount, cancellationToken).ConfigureAwait(false);
        await PrintStatAsync("Number of patterns not converted", NonConvertedPatternCount, cancellationToken).ConfigureAwait(false);
        await PrintStatAsync("Number of methods for which at least one pattern was converted", ConvertedMethodCount, cancellationToken).ConfigureAwait(false);
        await PrintStatAsync("Number of methods for which all patterns were converted", FullyConvertedMethodCount, cancellationToken).ConfigureAwait(false);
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

    private Task PrintStatAsync(string message, int value, CancellationToken cancellationToken)
        => PrintAsync(string.Create(Options.Culture, $"{message}: {value}."), cancellationToken);

    private Task PrintAsync(string message, CancellationToken cancellationToken)
        => MessageCallback(LogLevel.Information, message, cancellationToken);
}
