namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using CSharpV.Models;
using CSharpV.StrykerTools;

/// <content>
/// Contains the conversion of exceptions to preconditions.
/// </content>
public sealed partial class Converter
{
    // The <param> elements of an inherited member are not in the documentation file, but the compiler checks the name of each <paramref> element with warning CS1734.
    // The receiver name still names the receiver, and value names the implicit parameter of a setter, unless a <param> element has the same name.
    private static Func<string, bool> GetParameterPredicate(ImmutableArray<string> parameters, string receiver, bool isInherited, bool isProperty)
        => isInherited
            ? p => parameters.Contains(p) || (IdentifierHelper.IsValidIdentifier(p) && p != receiver && !(isProperty && p == ValueParameterName))
            : parameters.Contains;

    private bool TryConvertException(Func<string, bool> isParameter, string receiver, DocumentedException exception, out Precondition precondition)
    {
        string Pattern = PatternNormalizer.ToPattern(exception.Description, isParameter, receiver, out List<string> ReferencedParameterList);

        precondition = Precondition.Empty;
        RecordPattern(Pattern);

        // Without a receiver, only a description that contains the placeholder literally gives such a pattern.
        // A known pattern is in canonical form: if it contains a placeholder with no parameter assigned, it contains the first one.
        if (!Options.Patterns.ConditionTable.TryGetValue(Pattern, out string? Condition) ||
            (receiver.Length == 0 && Pattern.Contains(PatternNormalizer.ReceiverPlaceholder, StringComparison.Ordinal)) ||
            Pattern.Contains(PatternNormalizer.Placeholder(ReferencedParameterList.Count), StringComparison.Ordinal))
        {
            return false;
        }

        ConvertedPatternCount++;
        precondition = new Precondition(ToCondition(Condition, ReferencedParameterList, receiver), exception.Type, exception.Description, ConditionSource.Inferred);
        return true;
    }

    private void RecordPattern(string pattern)
    {
        _ = EncounteredPatternTable.TryGetValue(pattern, out int Count);
        EncounteredPatternTable[pattern] = Count + 1;
    }

    private static string ToCondition(string condition, List<string> referencedParameterList, string receiver)
    {
        string Result = condition;

        for (int i = 0; i < referencedParameterList.Count; i++)
            Result = Result.Replace(PatternNormalizer.Placeholder(i), ToExpressionName(referencedParameterList[i]), StringComparison.Ordinal);

        if (!receiver.IsEmpty)
            Result = Result.Replace(PatternNormalizer.ReceiverPlaceholder, ToExpressionName(receiver), StringComparison.Ordinal);

        return Result;
    }

    private static string ToExpressionName(string parameterName)
    {
        Debug.Assert(parameterName.Length > 0, "The parameter or receiver name is never empty.");
        return KeywordSet.Contains(parameterName) ? $"@{parameterName}" : parameterName;
    }

    private const string ValueParameterName = "value";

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
