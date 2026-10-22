namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;

/// <summary>
/// Provides the normalization of descriptions and patterns.
/// </summary>
internal static class PatternNormalizer
{
    /// <summary>
    /// The placeholder of the receiver.
    /// </summary>
    public const string ReceiverPlaceholder = "|R|";

    /// <summary>
    /// The <c>&lt;paramref&gt;</c> element of the receiver placeholder.
    /// </summary>
    public const string ReceiverParamref = $"{ParamrefStart}{ReceiverPlaceholder}\"{EmptyElementEnd}";

    /// <summary>
    /// Converts a trimmed text to a pattern, numbering parameters in order of first appearance.
    /// </summary>
    /// <param name="text">The trimmed text.</param>
    /// <param name="isParameter">A function that tells whether a name is that of a parameter.</param>
    /// <param name="receiver">The name of the receiver, or the empty string if there is none.</param>
    /// <param name="referencedParameterList">The parameters referenced in the text, in order of first appearance.</param>
    /// <returns>The pattern.</returns>
    public static string ToPattern(string text, Func<string, bool> isParameter, string receiver, out List<string> referencedParameterList)
    {
        List<string> ReferencedParameterList = [];

        string Result = ReplaceEmptyElements(text, ParamrefStart, p => ToParamrefPlaceholder(p, isParameter, receiver, ReferencedParameterList));
        Result = ReplaceEmptyElements(Result, LangwordStart, static p => LangwordSet.Contains(p) ? p : null);

        referencedParameterList = ReferencedParameterList;
        return Normalize(Result);
    }

    /// <summary>
    /// Gets the placeholder of a parameter.
    /// </summary>
    /// <param name="parameterIndex">The index of the parameter, starting at zero.</param>
    /// <returns>The placeholder.</returns>
    public static string Placeholder(int parameterIndex)
        => $"|P{(parameterIndex + 1).ToString(CultureInfo.InvariantCulture)}|";

    /// <summary>
    /// Checks whether a text is a parameter placeholder: <c>|Pn|</c>, with <c>n</c> a decimal number greater than zero without leading zeros.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> if <paramref name="text"/> is a parameter placeholder; otherwise, <see langword="false"/>.</returns>
    public static bool IsParameterPlaceholder(ReadOnlySpan<char> text)
        => text.Length > 3 &&
           text.StartsWith(ParameterPlaceholderStart, StringComparison.Ordinal) &&
           text[^1] == PlaceholderDelimiter &&
           text[2] != '0' &&
           IsDecimal(text[2..^1]);

    private static bool IsDecimal(ReadOnlySpan<char> text)
    {
        foreach (char c in text)
            if (!char.IsAsciiDigit(c))
                return false;

        return true;
    }

    private static string? ToParamrefPlaceholder(string name, Func<string, bool> isParameter, string receiver, List<string> referencedParameterList)
    {
        if (isParameter(name))
        {
            int Index = referencedParameterList.IndexOf(name);

            if (Index < 0)
            {
                Index = referencedParameterList.Count;
                referencedParameterList.Add(name);
            }

            return $"{ParamrefStart}{Placeholder(Index)}\"{EmptyElementEnd}";
        }

        return receiver.Length > 0 && name == receiver
            ? ReceiverParamref
            : null;
    }

    // Replaces each element made of an element start, a name, a quote, optional whitespace and "/>", when the name has a replacement.
    private static string ReplaceEmptyElements(string text, string elementStart, Func<string, string?> getReplacement)
    {
        StringBuilder Builder = new();
        int Position = 0;
        int Index = text.IndexOf(elementStart, StringComparison.Ordinal);

        while (Index >= 0)
        {
            int NameStart = Index + elementStart.Length;
            int NameEnd = text.IndexOf('"', NameStart);

            // Stryker disable once Equality : NameEnd is either -1 or after the element start, which is not empty, so it is never zero.
            if (NameEnd < 0)
                break;

            int ElementEnd = SkipWhiteSpace(text, NameEnd);
            string? Replacement = text.AsSpan(ElementEnd).StartsWith(EmptyElementEnd, StringComparison.Ordinal)
                ? getReplacement(text[NameStart..NameEnd])
                : null;

            _ = Builder.Append(text, Position, Index - Position).Append(Replacement ?? elementStart);
            Position = Replacement is not null ? ElementEnd + EmptyElementEnd.Length : NameStart;
            Index = text.IndexOf(elementStart, Position, StringComparison.Ordinal);
        }

        return Builder.Append(text, Position, text.Length - Position).ToString();
    }

    private static int SkipWhiteSpace(string text, int index)
    {
        Debug.Assert(index >= 0);
        Debug.Assert(index < text.Length);
        Debug.Assert(text[index] == '"');

        int Result = index + 1;

        while (Result < text.Length && char.IsWhiteSpace(text[Result]))
            Result++;

        return Result;
    }

    // Replaces line breaks and runs of whitespace with a single space. The text is already trimmed.
    private static string Normalize(string text)
    {
        StringBuilder Builder = new();
        bool IsSpacePending = false;

        foreach (char c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                Debug.Assert(Builder.Length > 0, "The text is trimmed and each replacement starts with a non-whitespace character, so the text never starts with whitespace.");

                IsSpacePending = true;
            }
            else
            {
                if (IsSpacePending)
                    _ = Builder.Append(' ');

                _ = Builder.Append(c);
                IsSpacePending = false;
            }
        }

        return Builder.ToString();
    }

    private const char PlaceholderDelimiter = '|';
    private const string ParameterPlaceholderStart = "|P";
    private const string EmptyElementEnd = "/>";
    private const string LangwordStart = "<see langword=\"";
    private const string ParamrefStart = "<paramref name=\"";

    private static readonly FrozenSet<string> LangwordSet = new[] { "true", "false", "null" }.ToFrozenSet(StringComparer.Ordinal);
}
