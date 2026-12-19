namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Immutable;
using CSharpV.Models;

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
        bool IsConverted = Options.Patterns.TryConvert(exception.Description, isParameter, receiver, out string Pattern, out string Condition);

        precondition = Precondition.Empty;
        RecordPattern(Pattern);

        if (!IsConverted)
            return false;

        ConvertedPatternCount++;
        precondition = new Precondition(Condition, exception.Type, exception.Description, ConditionSource.Inferred);
        return true;
    }

    private void RecordPattern(string pattern)
    {
        _ = EncounteredPatternTable.TryGetValue(pattern, out int Count);
        EncounteredPatternTable[pattern] = Count + 1;
    }

    private const string ValueParameterName = "value";
}
