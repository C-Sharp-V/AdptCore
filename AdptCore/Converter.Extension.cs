namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using CSharpV.Models;
using Microsoft.Extensions.Logging;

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

    // The static class is not documented, so its skeleton members and implementation methods are skipped as well.
    private bool SkipUndocumentedMarker(ConversionState state, string markerFullName)
    {
        state.SetCurrentMarker(groupingName: string.Empty, receiverName: string.Empty);

        return QueueMessage(LogLevel.Warning, $"Undocumented declaring type in '{markerFullName}', the marker type is skipped.");
    }

    // Grouping type names and marker type names contain no dot, so the static class is what precedes the last grouping type name.
    // The caller has checked that the name is not that of a marker type of a documented type: the static class is not documented.
    private static bool IsUndocumentedMarkerName(string name)
    {
        int ClassLength = name.LastIndexOf($"{NameSeparator}{GroupingPrefix}", StringComparison.Ordinal);

        return ClassLength > 0 && TryParseMarkerName(name[..ClassLength], name, out _);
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
        MemberLocation Location = pending.Location;

        return !IsInstanceMember && pending.ParameterCount != skeletonParameterCount
            ? ReportError($"Parameter count mismatch between implementation method '{Location.TypeFullName}.{Location.Signature}' and extension member '{extensionMemberName}'.")
            : MergeMethod(state, Location, IsInstanceMember ? skeleton : skeleton with { Receiver = string.Empty });
    }

    private bool CheckNoPendingMethod(ConversionState state)
    {
        if (state.PendingMethodTable.Count == 0)
            return true;

        // Stryker disable once Linq : the table is not empty, so FirstOrDefault returns the same entry as First.
        (string ExtensionMemberName, List<PendingMethod> PendingList) = state.PendingMethodTable.First();
        MemberLocation Location = PendingList[0].Location;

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

        if (TryReadGroupingName(name, GroupingStart, out string Grouping, out _))
        {
            int MarkerStart = GroupingStart + Grouping.Length + 1;

            if (HasCharAt(name, MarkerStart - 1, NameSeparator) && name.AsSpan(MarkerStart).StartsWith(MarkerPrefix, StringComparison.Ordinal))
            {
                int HashStart = MarkerStart + MarkerPrefix.Length;
                int HashEnd = SkipAsciiLettersOrDigits(name, HashStart);

                if (HashEnd != HashStart && HashEnd == name.Length)
                {
                    groupingName = Grouping;
                    return true;
                }
            }
        }

        // Stryker disable once String : the caller doesn't read the grouping name when the name is not a marker.
        groupingName = string.Empty;
        return false;
    }

    // The caller has checked that the name begins with the type full name and a dot.
    private static bool TryParseExtensionMemberName(string typeFullName, string name, out string groupingName, out int parameterCount)
    {
        int GroupingStart = typeFullName.Length + 1;
        parameterCount = 0;

        if (TryReadGroupingName(name, GroupingStart, out string Grouping, out int Arity))
        {
            int SignatureStart = GroupingStart + Grouping.Length + 1;

            if (HasCharAt(name, SignatureStart - 1, NameSeparator))
            {
                string Signature = name[SignatureStart..];

                if (Signature.Length != 0 &&
                    StringFormatHelper.TryParseMethodSignature(Signature, Arity, out (string Identifier, int MethodGenericParameterCount, ImmutableArray<string> Parameters, string ReturnType) Parts))
                {
                    groupingName = Grouping;
                    parameterCount = Parts.Parameters.Length;
                    return true;
                }
            }
        }

        // Stryker disable once String : the callers don't read the grouping name when the method returns false.
        groupingName = string.Empty;
        return false;
    }

    // Reads "<G>$" followed by one or more ASCII letters or digits, and an optional arity: "`" followed by a number greater than zero with no leading zero.
    private static bool TryReadGroupingName(string text, int start, out string groupingName, out int arity)
    {
        arity = 0;

        if (text.AsSpan(start).StartsWith(GroupingPrefix, StringComparison.Ordinal))
        {
            int HashStart = start + GroupingPrefix.Length;
            int End = SkipAsciiLettersOrDigits(text, HashStart);

            if (End != HashStart)
            {
                bool IsArityInvalid = false;

                if (HasCharAt(text, End, ArityMarker))
                {
                    int ArityStart = End + 1;
                    End = SkipAsciiDigits(text, ArityStart);

                    if (!TryParseArity(text.AsSpan(ArityStart, End - ArityStart), out arity))
                        IsArityInvalid = true;
                }

                if (!IsArityInvalid)
                {
                    groupingName = text[start..End];
                    return true;
                }
            }
        }

        // Stryker disable once String : the callers don't read the grouping name when the method returns false.
        groupingName = string.Empty;
        return false;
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
