namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using CSharpV.Models;
using Microsoft.Extensions.Logging;

/// <content>
/// Contains the merge of documented methods with the code contract.
/// </content>
public sealed partial class Converter
{
    private bool MergeMethod(ConversionState state, MethodLocation location, DocumentedMethod documented)
    {
        MethodContract Method = state.FindMethod(location, out NamespaceContract Namespace, out TypeContract Type);

        if (!TryMergeContract(Method, documented, out MethodContract Merged))
            return true;

        state.ReplaceOrAdd(Namespace, Type, Merged);

        return !Options.DisplayAlteredMethods ||
               TryNotify(LogLevel.Information, $"{location.Namespace}.{location.TypeName}.{location.Signature}.");
    }

    private bool TryMergeContract(MethodContract method, DocumentedMethod documented, out MethodContract merged)
    {
        if (documented.InheritDoc is FullMethodName InheritDoc)
        {
            merged = method with { InheritDoc = InheritDoc, Preconditions = [], Postconditions = [], Exceptions = [], NoThrow = false };
            return true;
        }

        if (!TryMergePreconditions(method.Preconditions, documented, out ImmutableArray<Precondition> Preconditions))
        {
            merged = method;
            return false;
        }

        merged = method with { InheritDoc = null, Preconditions = Preconditions };
        return true;
    }

    private bool TryMergePreconditions(ImmutableArray<Precondition> existing, DocumentedMethod documented, out ImmutableArray<Precondition> merged)
    {
        List<Precondition> PreconditionList = [.. existing];
        int ConvertedCount = 0;

        merged = existing;

        if (documented.Exceptions.IsEmpty)
            return false;

        foreach (DocumentedException Exception in documented.Exceptions)
        {
            if (TryConvertException(documented.Parameters, documented.Receiver, Exception, out Precondition Converted))
            {
                ConvertedCount++;
                ReplaceFirstMatchOrAdd(PreconditionList, Converted);
            }
        }

        if (ConvertedCount == 0)
            return false;

        ConvertedMethodCount++;

        if (ConvertedCount == documented.Exceptions.Length)
            FullyConvertedMethodCount++;

        merged = Sort(PreconditionList);
        return true;
    }

    private static void ReplaceFirstMatchOrAdd(List<Precondition> preconditionList, Precondition precondition)
    {
        int Index = preconditionList.FindIndex(p => p.Exception.Namespace == precondition.Exception.Namespace &&
                                                    p.Exception.TypeName == precondition.Exception.TypeName &&
                                                    p.Description == precondition.Description);

        if (Index >= 0)
            preconditionList[Index] = precondition;
        else
            preconditionList.Add(precondition);
    }

    // OrderBy is a stable sort: items with equal keys keep their existing order.
    private static ImmutableArray<Precondition> Sort(List<Precondition> preconditionList)
        => [.. preconditionList.OrderBy(ExceptionRank)
                               .ThenBy(p => ExceptionRank(p) == OtherExceptionRank ? p.Exception.Namespace : string.Empty, StringComparer.Ordinal)
                               .ThenBy(p => ExceptionRank(p) == OtherExceptionRank ? p.Exception.TypeName : string.Empty, StringComparer.Ordinal)
                               .ThenBy(p => p.Description.Length == 0)];

    private static int ExceptionRank(Precondition precondition)
        => precondition.Exception.Namespace != SystemNamespace
            ? OtherExceptionRank
            : precondition.Exception.TypeName switch
            {
                ArgumentNullExceptionName => 0,
                ArgumentOutOfRangeExceptionName => 1,
                ArgumentExceptionName => 2,
                _ => OtherExceptionRank,
            };

    private const int OtherExceptionRank = 3;
}
