namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using CSharpV.Models;

/// <content>
/// Contains the parsing of extension blocks.
/// </content>
public sealed partial class Converter
{
    private bool ParseMarker(ConversionState state, string markerFullName, string groupingName, XElement member)
    {
        XElement[] ParamList = [.. member.Elements(ParamElementName)];
        string ReceiverName = string.Empty;

        if (ParamList.Length > 1)
            return ReportError($"More than one <param> element in '{markerFullName}'.");

        if (ParamList.Length == 1 && !TryParseParam(markerFullName, ParamList[0], out ReceiverName))
            return false;

        state.SetCurrentMarker(groupingName, ReceiverName);
        return true;
    }

    private bool ParseSkeleton(ConversionState state, string methodFullName, XElement member)
    {
        if (!TryParseExtensionMemberName(state.CurrentTypeFullName, methodFullName, out string GroupingName, out int ParameterCount))
            return ReportError($"Unsupported method signature in '{methodFullName}'.");

        if (!TryParseMethodContent(methodFullName, member, state.CurrentTypeFullName, isExtensionCrefAllowed: false, out DocumentedMethod Skeleton))
            return false;

        if (!state.PendingMethodTable.Remove(methodFullName, out List<PendingMethod>? PendingList))
            return ReportError($"No implementation method for extension member '{methodFullName}'.");

        // The implementation methods keep their method contract, as an ordinary method that inherits the documentation of a non-method.
        if (Skeleton.IsInheritedFromNonMethod)
            return true;

        string ReceiverName = GroupingName == state.CurrentGroupingName ? state.CurrentReceiverName : string.Empty;
        DocumentedMethod Documented = Skeleton with { Receiver = ReceiverName };

        foreach (PendingMethod Pending in PendingList)
            if (!MergePendingMethod(state, methodFullName, Pending, Documented, ParameterCount))
                return false;

        return true;
    }

    // The skeleton member doesn't tell a static member from an instance member: only the receiver parameter of the implementation method does.
    private bool MergePendingMethod(ConversionState state, string extensionMemberName, PendingMethod pending, DocumentedMethod skeleton, int skeletonParameterCount)
    {
        bool IsInstanceMember = pending.ParameterCount == skeletonParameterCount + 1;
        MethodLocation Location = pending.Location;

        return !IsInstanceMember && pending.ParameterCount != skeletonParameterCount
            ? ReportError($"Parameter count mismatch between implementation method '{Location.TypeFullName}.{Location.Signature}' and extension member '{extensionMemberName}'.")
            : MergeMethod(state, Location, IsInstanceMember ? skeleton : skeleton with { Receiver = string.Empty });
    }

    private bool CheckNoPendingMethod(ConversionState state)
    {
        if (state.PendingMethodTable.Count == 0)
            return true;

        (string ExtensionMemberName, List<PendingMethod> PendingList) = state.PendingMethodTable.First();
        MethodLocation Location = PendingList[0].Location;

        return ReportError($"No extension member '{ExtensionMemberName}' for implementation method '{Location.TypeFullName}.{Location.Signature}'.");
    }

    private bool TryParseExtensionInheritDoc(string methodFullName, string cref, string typeFullName, out DocumentedMethod inherited)
    {
        if (cref.StartsWith(PropertyPrefix, StringComparison.Ordinal))
        {
            inherited = new DocumentedMethod { IsExtensionPropertyAccessor = true };
            return true;
        }

        return TryParseExtensionCref(methodFullName, cref, typeFullName, out inherited);
    }

    private bool TryParseExtensionCref(string methodFullName, string cref, string typeFullName, out DocumentedMethod inherited)
    {
        string ExtensionMemberName = cref[MethodPrefix.Length..];
        inherited = DocumentedMethod.Empty;

        if (!TryParseExtensionMemberName(typeFullName, ExtensionMemberName, out _, out _))
            return ReportError($"Invalid <inheritdoc> cref '{cref}' in '{methodFullName}'.");

        inherited = new DocumentedMethod { ExtensionMemberName = ExtensionMemberName };
        return true;
    }

    private static bool IsExtensionCref(string cref, string prefix, string typeFullName)
        => cref.StartsWith($"{prefix}{typeFullName}.{GroupingPrefix}", StringComparison.Ordinal);

    // The caller has checked that the name begins with the type full name and a dot.
    private static bool TryParseMarkerName(string typeFullName, string name, out string groupingName)
    {
        int GroupingStart = typeFullName.Length + 1;
        groupingName = string.Empty;

        if (!TryReadGroupingName(name, GroupingStart, out string Grouping, out _))
            return false;

        int MarkerStart = GroupingStart + Grouping.Length + 1;

        if (!HasCharAt(name, MarkerStart - 1, NameSeparator) || !name.AsSpan(MarkerStart).StartsWith(MarkerPrefix, StringComparison.Ordinal))
            return false;

        int HashStart = MarkerStart + MarkerPrefix.Length;
        int HashEnd = SkipAsciiLettersOrDigits(name, HashStart);

        if (HashEnd == HashStart || HashEnd != name.Length)
            return false;

        groupingName = Grouping;
        return true;
    }

    // The caller has checked that the name begins with the type full name and a dot.
    private static bool TryParseExtensionMemberName(string typeFullName, string name, out string groupingName, out int parameterCount)
    {
        int GroupingStart = typeFullName.Length + 1;
        groupingName = string.Empty;
        parameterCount = 0;

        if (!TryReadGroupingName(name, GroupingStart, out string Grouping, out int Arity))
            return false;

        int SignatureStart = GroupingStart + Grouping.Length + 1;

        if (!HasCharAt(name, SignatureStart - 1, NameSeparator))
            return false;

        string Signature = name[SignatureStart..];

        if (Signature.Length == 0 ||
            !StringFormatHelper.TryParseMethodSignature(Signature, Arity, out (string Identifier, int MethodGenericParameterCount, IEnumerable<string> Parameters, string ReturnType) Parts))
        {
            return false;
        }

        groupingName = Grouping;
        parameterCount = Parts.Parameters.Count();
        return true;
    }

    // Reads "<G>$" followed by one or more ASCII letters or digits, and an optional arity: "`" followed by a number greater than zero with no leading zero.
    private static bool TryReadGroupingName(string text, int start, out string groupingName, out int arity)
    {
        groupingName = string.Empty;
        arity = 0;

        if (!text.AsSpan(start).StartsWith(GroupingPrefix, StringComparison.Ordinal))
            return false;

        int HashStart = start + GroupingPrefix.Length;
        int End = SkipAsciiLettersOrDigits(text, HashStart);

        if (End == HashStart)
            return false;

        if (HasCharAt(text, End, ArityMarker))
        {
            int ArityStart = End + 1;
            End = SkipAsciiDigits(text, ArityStart);

            if (!TryParseArity(text.AsSpan(ArityStart, End - ArityStart), out arity))
                return false;
        }

        groupingName = text[start..End];
        return true;
    }

    private static bool TryParseArity(ReadOnlySpan<char> text, out int arity)
    {
        arity = 0;

        return text.Length > 0 && text[0] != '0' && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out arity);
    }

    private static int SkipAsciiLettersOrDigits(string text, int index)
    {
        int Result = index;

        while (Result < text.Length && char.IsAsciiLetterOrDigit(text[Result]))
            Result++;

        return Result;
    }

    private static int SkipAsciiDigits(string text, int index)
    {
        int Result = index;

        while (Result < text.Length && char.IsAsciiDigit(text[Result]))
            Result++;

        return Result;
    }

    private static bool HasCharAt(string text, int index, char c)
        => index < text.Length && text[index] == c;

    private const string GroupingPrefix = "<G>$";
    private const string MarkerPrefix = "<M>$";
    private const char NameSeparator = '.';
    private const char ArityMarker = '`';
}
