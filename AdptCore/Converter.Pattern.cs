namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using CSharpV.Models;

/// <content>
/// Contains the conversion of exceptions to preconditions.
/// </content>
public sealed partial class Converter
{
    private bool TryConvertException(ImmutableArray<string> parameters, string receiver, DocumentedException exception, out Precondition precondition)
    {
        string Pattern = ToPattern(exception.Description, parameters, receiver);

        precondition = Precondition.Empty;
        RecordPattern(Pattern);

        // Without a receiver, only a description that contains the placeholder literally gives such a pattern.
        if (!KnownPatternTable.TryGetValue(Pattern, out string? Condition) ||
            (receiver.Length == 0 && Pattern.Contains(ReceiverPlaceholder, StringComparison.Ordinal)))
        {
            return false;
        }

        ConvertedPatternCount++;
        precondition = new Precondition(ToCondition(Condition, parameters, receiver), exception.Type, exception.Description, ConditionSource.Inferred);
        return true;
    }

    private void RecordPattern(string pattern)
    {
        _ = EncounteredPatternTable.TryGetValue(pattern, out int Count);
        EncounteredPatternTable[pattern] = Count + 1;
    }

    private static string ToPattern(string description, ImmutableArray<string> parameters, string receiver)
    {
        string Text = description;

        for (int i = 0; i < parameters.Length; i++)
            Text = ReplaceEmptyElement(Text, $"{ParamrefStart}{parameters[i]}\"", $"{ParamrefStart}{Placeholder(i)}\"/>");

        if (receiver.Length > 0)
            Text = ReplaceEmptyElement(Text, $"{ParamrefStart}{receiver}\"", $"{ParamrefStart}{ReceiverPlaceholder}\"/>");

        foreach (string Keyword in LangwordList)
            Text = ReplaceEmptyElement(Text, $"<see langword=\"{Keyword}\"", Keyword);

        return Normalize(Text);
    }

    // Replaces each occurrence of an element start followed by optional whitespace and "/>".
    private static string ReplaceEmptyElement(string text, string elementStart, string replacement)
    {
        Debug.Assert(elementStart != $"{ParamrefStart}\"", "The parameter or receiver name is never empty.");

        StringBuilder Builder = new();
        int Position = 0;
        int Index = text.IndexOf(elementStart, StringComparison.Ordinal);

        while (Index >= 0)
        {
            int ElementEnd = SkipWhiteSpace(text, Index + elementStart.Length);
            bool IsMatch = text.AsSpan(ElementEnd).StartsWith(EmptyElementEnd, StringComparison.Ordinal);

            _ = Builder.Append(text, Position, Index - Position).Append(IsMatch ? replacement : elementStart);
            Position = IsMatch ? ElementEnd + EmptyElementEnd.Length : Index + elementStart.Length;
            Index = text.IndexOf(elementStart, Position, StringComparison.Ordinal);
        }

        return Builder.Append(text, Position, text.Length - Position).ToString();
    }

    private static int SkipWhiteSpace(string text, int index)
    {
        int Result = index;

        while (HasWhiteSpaceAtIndex(text, Result))
            Result++;

        return Result;
    }

    private static bool HasWhiteSpaceAtIndex(string text, int index)
    {
        Debug.Assert(index < text.Length, "The text is trimmed when parsed and each replacement ends with a non-whitespace character, so the scan always stops before the end.");

        return char.IsWhiteSpace(text[index]);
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
                Debug.Assert(Builder.Length > 0, "The text is trimmed when parsed and each replacement starts with a non-whitespace character, so the text never starts with whitespace.");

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

    private static string ToCondition(string condition, ImmutableArray<string> parameters, string receiver)
    {
        string Result = condition;

        for (int i = 0; i < parameters.Length; i++)
            Result = Result.Replace(Placeholder(i), ToExpressionName(parameters[i]), StringComparison.Ordinal);

        if (receiver.Length > 0)
            Result = Result.Replace(ReceiverPlaceholder, ToExpressionName(receiver), StringComparison.Ordinal);

        return Result;
    }

    private static string Placeholder(int parameterIndex)
        => $"|P{(parameterIndex + 1).ToString(CultureInfo.InvariantCulture)}|";

    private static string ToExpressionName(string parameterName)
    {
        Debug.Assert(parameterName.Length > 0, "The parameter or receiver name is never empty.");
        return KeywordSet.Contains(parameterName) ? $"@{parameterName}" : parameterName;
    }

    private const string EmptyElementEnd = "/>";
    private const string ParamrefStart = "<paramref name=\"";
    private const string ReceiverPlaceholder = "|R|";

    private static readonly string[] LangwordList = ["true", "false", "null"];

    private static readonly FrozenDictionary<string, string> KnownPatternTable = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["""<paramref name="|P1|"/> is null."""] = "|P1| is not null",
        ["""<paramref name="|P2|"/> is null."""] = "|P2| is not null",
        ["""<paramref name="|R|"/> is null."""] = "|R| is not null",
        ["""<paramref name="|P2|"/> was outside the bounds of <paramref name="|P1|"/>, or <paramref name="|P3|"/> was negative, or the range specified by the combination of <paramref name="|P2|"/> and <paramref name="|P3|"/> exceed the length of <paramref name="|P1|"/>."""] = "|P2| >= 0 && |P3| >= 0 && |P2| + |P3| <= |P1|.Length",
        ["""<paramref name="|P2|"/> is outside the bounds of <paramref name="|P1|"/>. -or- <paramref name="|P3|"/> is negative. -or- The range specified by the combination of <paramref name="|P2|"/> and <paramref name="|P3|"/> exceeds the length of <paramref name="|P1|"/>."""] = "|P2| >= 0 && |P3| >= 0 && |P2| + |P3| <= |P1|.Length",
        ["""The sum of <paramref name="|P2|"/> and <paramref name="|P3|"/> is larger than the <paramref name="|P1|"/> length."""] = "|P2| + |P3| <= |P1|.Length",
        ["""<paramref name="|P2|"/> or <paramref name="|P3|"/> is negative."""] = "|P2| >= 0 && |P3| >= 0",
        ["""<paramref name="|P1|"/> is negative or zero."""] = "|P1| > 0",
        ["""<paramref name="|P2|"/> is negative, or is greater than the length of <paramref name="|P1|"/>."""] = "|P2| >= 0 && |P2| <= |P1|.Length",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    // The keyword production of the C# language definition. Contextual keywords are not included.
    private static readonly FrozenSet<string> KeywordSet = new[]
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum",
        "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto",
        "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace",
        "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public",
        "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
        "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked",
        "unsafe", "ushort", "using", "virtual", "void", "volatile", "while",
    }.ToFrozenSet(StringComparer.Ordinal);
}
