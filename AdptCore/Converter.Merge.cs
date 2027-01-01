namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using CSharpV.Models;
using CSharpV.StrykerTools;
using Microsoft.Extensions.Logging;

/// <content>
/// Contains the merge of documented types and members with the code contract.
/// </content>
public sealed partial class Converter
{
    private bool MergeType(ConversionState state, MemberLocation location, ImmutableArray<Invariant> declared)
    {
        bool IsExisting = state.FindType(location, out NamespaceContract Namespace, out TypeContract Type);
        TypeContract Merged = Type with { Invariants = MergeInvariants(Type.Invariants, declared) };

        // A type contract is not created for a type without invariants: it is created when a contract of one of its members is added.
        if (!IsExisting && Merged.Invariants.IsEmpty)
            return true;

        state.ReplaceOrAdd(Namespace, Merged);
        return ReportAltered($"{location.Namespace}.{location.TypeName}.", IsExisting && Merged == Type);
    }

    private bool MergeMethod(ConversionState state, MemberLocation location, DocumentedMethod documented)
    {
        MethodContract Method = state.FindMethod(location, out NamespaceContract Namespace, out TypeContract Type);
        bool IsExisting = Type.Methods.Any(p => p.Signature == location.Signature);

        // With inherited documentation, the documentation is that of the local elements, and the merged contract is the local contract.
        MemberDocumentation Documentation = new()
        {
            GeneratedPreconditions = GenerateMethodPreconditions(documented),
            DeclaredPostconditions = documented.DeclaredPostconditions,
            IsDeclaredNotToThrow = documented.IsDeclaredNotToThrow,
            IsDeclaredToThrow = documented.IsDeclaredToThrow,
        };

        if (!TryMergeContract(location, "method contract", Method.Contract, Documentation, out MemberContract MergedContract))
            return false;

        MethodContract Merged = Method with { InheritDoc = documented.InheritDoc, Contract = MergedContract };

        // A method contract is not created for a method whose documentation is explicit, produces no condition and does not declare that the method does not throw.
        // A method with inherited documentation always gets one, which records the inherited method signature.
        if (!IsExisting && Merged.InheritDoc is null && !HasConditionOrNoThrow(MergedContract))
            return true;

        state.ReplaceOrAdd(Namespace, Type, Merged);
        return ReportAltered(location, IsExisting && Merged == Method);
    }

    private bool MergeProperty(ConversionState state, MemberLocation location, DocumentedProperty documented)
    {
        PropertyContract Property = state.FindProperty(location, out NamespaceContract Namespace, out TypeContract Type);
        bool IsExisting = Type.Properties.Any(p => p.Signature == location.Signature);

        if (!TryMergePropertyContent(location, Property, documented, out PropertyContract Merged))
            return false;

        // A property contract is not created for a property whose documentation produces no accessor contract, which only happens with explicit documentation.
        if (!IsExisting && Merged.GetterContract is null && Merged.SetterContract is null)
            return true;

        state.ReplaceOrAdd(Namespace, Type, Merged);
        return ReportAltered(location, IsExisting && Merged == Property);
    }

    private bool ReportAltered(MemberLocation location, bool isUnchanged)
        => ReportAltered($"{location.Namespace}.{location.TypeName}.{location.Signature}.", isUnchanged);

    private bool ReportAltered(string message, bool isUnchanged)
        => !Options.DisplayAlteredContracts ||
           isUnchanged ||
           QueueMessage(LogLevel.Information, message);

    private bool TryMergePropertyContent(MemberLocation location, PropertyContract property, DocumentedProperty documented, out PropertyContract merged)
    {
        bool IsInherited = documented.InheritDoc is not null;
        List<CoveredItem<Precondition>> ConvertedList = ConvertPropertyExceptions(documented.Content, IsInherited);

        merged = property;

        if (!TryMergeAccessor(location, Accessors.Getter, property.GetterContract, documented.Content, ConvertedList, IsInherited, out MemberContract? Getter) ||
            !TryMergeAccessor(location, Accessors.Setter, property.SetterContract, documented.Content, ConvertedList, IsInherited, out MemberContract? Setter))
        {
            return false;
        }

        // The documentation file does not tell which accessors the property has: the property contract records the inherited member name, and the inherited contract applies to those it has.
        if (IsInherited && Getter is null && Setter is null)
        {
            Getter = MemberContract.Empty;
            Setter = MemberContract.Empty;
        }

        merged = property with { InheritDoc = documented.InheritDoc, GetterContract = Getter, SetterContract = Setter };
        return true;
    }

    // Each exception is converted once, even if its element covers both accessors, so that patterns are counted once.
    private List<CoveredItem<Precondition>> ConvertPropertyExceptions(DocumentedContent content, bool isInherited)
    {
        Func<string, bool> IsParameter = GetParameterPredicate(content.Parameters, receiver: Always.EmptyString, isInherited, isProperty: true);
        List<CoveredItem<Precondition>> ConvertedList = [];

        foreach (CoveredItem<DocumentedException> Exception in content.Exceptions)
            if (TryConvertException(IsParameter, receiver: string.Empty, Exception.Item, out Precondition Converted))
                ConvertedList.Add(new CoveredItem<Precondition>(Converted, Exception.Accessors));

        return ConvertedList;
    }

    private bool TryMergeAccessor(MemberLocation location,
                                  Accessors accessor,
                                  MemberContract? existing,
                                  DocumentedContent content,
                                  List<CoveredItem<Precondition>> convertedList,
                                  bool isInherited,
                                  out MemberContract? merged)
    {
        MemberDocumentation Documentation = new()
        {
            GeneratedPreconditions = [.. content.GetDeclaredPreconditions(accessor), .. convertedList.Where(p => p.Accessors.HasFlag(accessor)).Select(p => p.Item)],
            DeclaredPostconditions = content.GetDeclaredPostconditions(accessor),
            IsDeclaredNotToThrow = content.NoThrowAccessors.HasFlag(accessor),
            IsDeclaredToThrow = content.ThrowingAccessors.HasFlag(accessor),
        };

        string ContractName = accessor == Accessors.Getter ? "getter contract" : "setter contract";
        merged = existing;

        if (!TryMergeContract(location, ContractName, existing ?? MemberContract.Empty, Documentation, out MemberContract Result))
            return false;

        // An accessor contract is created only when the documentation produces something for it, and an existing one is never set back to null.
        merged = existing is null && !IsAccessorContractNeeded(Result, isInherited) ? null : Result;
        return true;
    }

    // The contract is merged from MemberContract.Empty, so it has no exception.
    // With explicit documentation, MayThrow has the same meaning as no contract.
    // With inherited documentation, it states that the accessor throws exceptions that the inherited accessor does not.
    private static bool IsAccessorContractNeeded(MemberContract contract, bool isInherited)
        => HasConditionOrNoThrow(contract) ||
           (isInherited && contract.ThrowBehavior == ThrowBehavior.MayThrow);

    private static bool HasConditionOrNoThrow(MemberContract contract)
        => !contract.Preconditions.IsEmpty ||
           !contract.Postconditions.IsEmpty ||
           contract.ThrowBehavior == ThrowBehavior.NoThrow;

    // Conditions generated by a previous conversion are replaced by those generated from the current documentation, and hand-written ones are kept.
    // NoThrow does not record whether it was written by hand: the documentation replaces it only when it states that the member throws.
    // MayThrow is always set from the documentation, so that a value left over from a removed <exception> element doesn't hide an inherited contract.
    private bool TryMergeContract(MemberLocation location, string contractName, MemberContract existing, MemberDocumentation documentation, out MemberContract merged)
    {
        merged = existing;

        // The library never writes exceptions: they were written by hand, and contradict the documentation.
        if (documentation.IsDeclaredNotToThrow && !existing.Exceptions.IsEmpty)
            return ReportError($"<{NoThrowElementName}> element in '{location.TypeFullName}.{location.Signature}' contradicts the exceptions of its {contractName}.");

        merged = existing with
        {
            Preconditions = MergePreconditions(existing.Preconditions, documentation.GeneratedPreconditions),
            Postconditions = MergePostconditions(existing.Postconditions, documentation.DeclaredPostconditions),
            ThrowBehavior = MergeThrowBehavior(existing.ThrowBehavior, documentation),
        };

        return true;
    }

    private static ThrowBehavior MergeThrowBehavior(ThrowBehavior existing, MemberDocumentation documentation)
        => documentation.IsDeclaredNotToThrow ? ThrowBehavior.NoThrow :
           documentation.IsDeclaredToThrow ? ThrowBehavior.MayThrow :
           existing == ThrowBehavior.NoThrow ? ThrowBehavior.NoThrow :
           ThrowBehavior.Unspecified;

    private ImmutableArray<Precondition> GenerateMethodPreconditions(DocumentedMethod documented)
    {
        Func<string, bool> IsParameter = GetParameterPredicate(documented.Parameters, documented.Receiver, documented.InheritDoc is not null, isProperty: false);
        List<Precondition> GeneratedList = [.. documented.DeclaredPreconditions];
        int ConvertedCount = 0;

        foreach (DocumentedException Exception in documented.Exceptions)
        {
            if (TryConvertException(IsParameter, documented.Receiver, Exception, out Precondition Converted))
            {
                ConvertedCount++;
                GeneratedList.Add(Converted);
            }
        }

        if (ConvertedCount > 0)
        {
            ConvertedMethodCount++;

            if (ConvertedCount == documented.Exceptions.Length)
                FullyConvertedMethodCount++;
        }

        return [.. GeneratedList];
    }

    private static ImmutableArray<Precondition> MergePreconditions(ImmutableArray<Precondition> existing, ImmutableArray<Precondition> generated)
    {
        IEnumerable<Precondition> KeptList = existing.Where(p => p.Source == ConditionSource.Manual && !generated.Any(q => IsCopy(p, q)));

        return Sort([.. KeptList, .. generated]);
    }

    private static ImmutableArray<Postcondition> MergePostconditions(ImmutableArray<Postcondition> existing, ImmutableArray<Postcondition> generated)
    {
        IEnumerable<Postcondition> KeptList = existing.Where(p => p.Source == ConditionSource.Manual && !generated.Any(q => IsCopy(p, q)));

        return [.. KeptList, .. generated];
    }

    private static ImmutableArray<Invariant> MergeInvariants(ImmutableArray<Invariant> existing, ImmutableArray<Invariant> generated)
    {
        IEnumerable<Invariant> KeptList = existing.Where(p => p.Source == ConditionSource.Manual && !generated.Any(q => IsCopy(p, q)));

        return [.. KeptList, .. generated];
    }

    // A hand-written condition that matches a generated one, such as one generated by a version that did not record the source, is replaced by it.
    private static bool IsCopy(Precondition existing, Precondition generated)
        => existing.Condition == generated.Condition &&
           existing.Exception.Namespace == generated.Exception.Namespace &&
           existing.Exception.TypeName == generated.Exception.TypeName &&
           existing.Description == generated.Description;

    private static bool IsCopy(Postcondition existing, Postcondition generated)
        => existing.Condition == generated.Condition && existing.Description == generated.Description;

    private static bool IsCopy(Invariant existing, Invariant generated)
        => existing.Condition == generated.Condition && existing.Description == generated.Description;

    // OrderBy is a stable sort: items with equal keys keep their existing order.
    private static ImmutableArray<Precondition> Sort(List<Precondition> preconditionList)
        => [
            .. preconditionList.OrderBy(ExceptionRank)
                               .ThenBy(p => p.Exception.Namespace, StringComparer.Ordinal)
                               .ThenBy(p => p.Exception.TypeName, StringComparer.Ordinal)
                               .ThenBy(p => p.Description.Length == 0),
        ];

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
