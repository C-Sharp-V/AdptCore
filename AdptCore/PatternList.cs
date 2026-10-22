namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>
/// Represents a checked list of patterns, each associated to a condition.
/// </summary>
public sealed class PatternList
{
    #region Init
    /// <summary>
    /// Gets the list with no entry.
    /// </summary>
    public static PatternList Empty { get; } = new();

    // Only TryCreate creates a list, so that a list is always valid.
    private PatternList()
    {
    }

    /// <summary>
    /// Creates a pattern list from the content of a pattern file, normalizing and checking each entry.
    /// </summary>
    /// <param name="file">The content of the pattern file.</param>
    /// <param name="reportProblem">The callback called with a message for each problem found.</param>
    /// <param name="list">The created list if no problem is found; otherwise, <see cref="Empty"/>.</param>
    /// <returns><see langword="true"/> if no problem is found; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> or <paramref name="reportProblem"/> is <see langword="null"/>.</exception>
    public static bool TryCreate(PatternFile file, Action<string> reportProblem, out PatternList list)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(reportProblem);

        Dictionary<string, (int FirstIndex, string Condition)> EntryTable = new(StringComparer.Ordinal);
        bool HasProblems = false;

        for (int i = 0; i < file.Patterns.Length; i++)
            CheckEntry(file.Patterns[i], i, EntryTable, reportProblem, ref HasProblems);

        list = HasProblems ? Empty : new() { ConditionTable = EntryTable.ToFrozenDictionary(p => p.Key, p => p.Value.Condition, StringComparer.Ordinal) };
        return !HasProblems;
    }
    #endregion

    #region Properties
    /// <summary>
    /// Gets the number of entries.
    /// </summary>
    public int Count => ConditionTable.Count;

    /// <summary>
    /// Gets the table of conditions, with normalized patterns as keys. The default is an empty table.
    /// </summary>
    internal FrozenDictionary<string, string> ConditionTable { get; private init; } = FrozenDictionary<string, string>.Empty;
    #endregion

    /// <summary>
    /// Gets the message of a problem found in an entry.
    /// </summary>
    /// <param name="index">The index of the entry.</param>
    /// <param name="text">The text of the problem.</param>
    /// <returns>The message.</returns>
    internal static string ProblemMessage(int index, string text)
        => $"Patterns[{index.ToString(CultureInfo.InvariantCulture)}]: {text}";

    private static void CheckEntry(PatternEntry? entry, int index, Dictionary<string, (int FirstIndex, string Condition)> entryTable, Action<string> reportProblem, ref bool hasProblems)
    {
        if (entry is null)
        {
            Report(reportProblem, PatternFile.NullEntryMessage(index), ref hasProblems);
            return;
        }

        string Pattern = PatternNormalizer.ToPattern(entry.Pattern.Trim(), static p => PatternNormalizer.IsParameterPlaceholder(p), PatternNormalizer.ReceiverPlaceholder, out List<string> ReferencedParameterList);
        bool HasReceiver = Pattern.Contains(PatternNormalizer.ReceiverParamref, StringComparison.Ordinal);
        string Condition = RenumberCondition(entry.Condition.Trim(), ReferencedParameterList, HasReceiver, out List<string> UnknownPlaceholderList);

        if (Pattern.Length == 0)
            Report(reportProblem, ProblemMessage(index, "the pattern is empty."), ref hasProblems);

        if (Condition.Length == 0)
            Report(reportProblem, ProblemMessage(index, "the condition is empty."), ref hasProblems);

        if (Pattern.Length == 0)
            return;

        foreach (string Placeholder in UnknownPlaceholderList)
            Report(reportProblem, ProblemMessage(index, $"the condition uses '{Placeholder}', which is not in the pattern."), ref hasProblems);

        if (entryTable.TryGetValue(Pattern, out (int FirstIndex, string Condition) Existing))
            Report(reportProblem, ProblemMessage(index, $"the pattern is the same as in Patterns[{Existing.FirstIndex.ToString(CultureInfo.InvariantCulture)}]."), ref hasProblems);
        else
            entryTable.Add(Pattern, (index, Condition));
    }

    private static void Report(Action<string> reportProblem, string message, ref bool hasProblems)
    {
        reportProblem(message);
        hasProblems = true;
    }

    // All placeholders are replaced in a single pass, so that a placeholder written by a replacement is not replaced again.
    private static string RenumberCondition(string condition, List<string> referencedParameterList, bool hasReceiver, out List<string> unknownPlaceholderList)
    {
        StringBuilder Builder = new();
        List<string> UnknownPlaceholderList = [];
        int Position = 0;

        while (Position < condition.Length)
        {
            if (TryReadPlaceholder(condition, Position, out string Placeholder))
            {
                _ = Builder.Append(RenumberPlaceholder(Placeholder, referencedParameterList, hasReceiver, UnknownPlaceholderList));
                Position += Placeholder.Length;
            }
            else
            {
                _ = Builder.Append(condition[Position]);
                Position++;
            }
        }

        unknownPlaceholderList = UnknownPlaceholderList;
        return Builder.ToString();
    }

    private static bool TryReadPlaceholder(string text, int index, out string placeholder)
    {
        // Stryker disable once Conditional : a text that doesn't start with '|' is not a placeholder, the check only avoids a search at each character.
        int End = text[index] == '|' ? text.IndexOf('|', index + 1) : -1;

        // Stryker disable once Equality,String : End is either -1 or after index, and a text that is not a placeholder is rejected whatever its value.
        placeholder = End >= 0 ? text[index..(End + 1)] : string.Empty;
        return placeholder == PatternNormalizer.ReceiverPlaceholder || PatternNormalizer.IsParameterPlaceholder(placeholder);
    }

    private static string RenumberPlaceholder(string placeholder, List<string> referencedParameterList, bool hasReceiver, List<string> unknownPlaceholderList)
    {
        int Index = referencedParameterList.IndexOf(placeholder);

        if (Index >= 0)
            return PatternNormalizer.Placeholder(Index);

        bool IsKnownReceiver = hasReceiver && placeholder == PatternNormalizer.ReceiverPlaceholder;

        if (!IsKnownReceiver && !unknownPlaceholderList.Contains(placeholder))
            unknownPlaceholderList.Add(placeholder);

        return placeholder;
    }
}
