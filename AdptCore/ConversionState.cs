namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using CSharpV.Models;

/// <summary>
/// Holds the code contract being updated and the state of the documentation parsing.
/// </summary>
[DebuggerDisplay("{CurrentTypeFullName,nq}")]
internal sealed class ConversionState
{
    #region Init
    /// <summary>
    /// Initializes a new instance of the <see cref="ConversionState"/> class.
    /// </summary>
    /// <param name="contract">The deserialized code contract, known to be valid.</param>
    public ConversionState(AssemblyContract contract)
    {
        Contract = contract;

        foreach (NamespaceContract Namespace in contract.Namespaces)
            AddUndocumentedNamespace(Namespace);
    }
    #endregion

    #region Properties
    /// <summary>
    /// Gets or sets the code contract, as updated by the members parsed so far.
    /// </summary>
    public AssemblyContract Contract { get; set; }

    /// <summary>
    /// Gets the undocumented type table.
    /// </summary>
    public TypeDictionary UndocumentedTypeTable { get; } = [];

    /// <summary>
    /// Gets the undocumented method table.
    /// </summary>
    public TypeAndMethodDictionary UndocumentedMethodTable { get; } = [];

    /// <summary>
    /// Gets the documented type table.
    /// </summary>
    public DocumentedTypeDictionary DocumentedTypeTable { get; } = [];

    /// <summary>
    /// Gets the current namespace name.
    /// </summary>
    public string CurrentNamespace { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the current type name.
    /// </summary>
    public string CurrentTypeName { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the number of type parameters of the current type.
    /// </summary>
    public int TypeParameterCount { get; private set; }

    /// <summary>
    /// Gets the current type full name.
    /// </summary>
    public string CurrentTypeFullName { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the grouping type name of the last marker type read since the last type was documented.
    /// </summary>
    public string CurrentGroupingName { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the receiver name of the last marker type read since the last type was documented, or the empty string if it has none.
    /// </summary>
    public string CurrentReceiverName { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the pending method table.
    /// </summary>
    public PendingMethodDictionary PendingMethodTable { get; } = [];
    #endregion

    /// <summary>
    /// Adds a documented type to the documented type table, or replaces its values, and removes it from the undocumented type table.
    /// The current grouping type name and receiver name are reset. The current type is not changed.
    /// </summary>
    /// <param name="namespaceName">The namespace name.</param>
    /// <param name="typeName">The type name.</param>
    /// <param name="typeParameterCount">The total number of type parameters of the type and of the types that contain it.</param>
    /// <param name="typeFullName">The type full name.</param>
    public void AddDocumentedType(string namespaceName, string typeName, int typeParameterCount, string typeFullName)
    {
        DocumentedTypeTable[typeFullName] = new DocumentedType { Namespace = namespaceName, TypeName = typeName, TypeParameterCount = typeParameterCount };
        CurrentGroupingName = string.Empty;
        CurrentReceiverName = string.Empty;

        if (UndocumentedTypeTable.TryGetValue(namespaceName, out List<string>? TypeNameList))
            _ = TypeNameList.Remove(typeName);
    }

    /// <summary>
    /// Makes the declaring type of a member the current type. The declaring type is the documented type with the longest full name that, followed by a dot, begins the member full name.
    /// </summary>
    /// <param name="memberFullName">The member full name.</param>
    /// <returns><see langword="true"/> if the declaring type is found; otherwise, <see langword="false"/>, and the current type is not changed.</returns>
    public bool TrySetCurrentType(string memberFullName)
    {
        if (!TryFindDeclaringType(memberFullName, out string TypeFullName))
            return false;

        DocumentedType Type = DocumentedTypeTable[TypeFullName];

        CurrentNamespace = Type.Namespace;
        CurrentTypeName = Type.TypeName;
        TypeParameterCount = Type.TypeParameterCount;
        CurrentTypeFullName = TypeFullName;
        return true;
    }

    /// <summary>
    /// Finds the declaring type of a member: the documented type with the longest full name that, followed by a dot, begins the member full name.
    /// </summary>
    /// <param name="memberFullName">The member full name.</param>
    /// <param name="typeFullName">The full name of the declaring type upon return, or the empty string if it is not found.</param>
    /// <returns><see langword="true"/> if the declaring type is found; otherwise, <see langword="false"/>.</returns>
    public bool TryFindDeclaringType(string memberFullName, out string typeFullName)
    {
        // The other keys that match are the full names of the types that contain the declaring type.
        typeFullName = DocumentedTypeTable.Keys.Where(p => memberFullName.Length > p.Length &&
                                                           memberFullName[p.Length] == '.' &&
                                                           memberFullName.StartsWith(p, StringComparison.Ordinal))
                                               .MaxBy(p => p.Length) ?? string.Empty;

        return typeFullName.Length > 0;
    }

    /// <summary>
    /// Saves the grouping type name and the receiver name of a marker type.
    /// </summary>
    /// <param name="groupingName">The grouping type name.</param>
    /// <param name="receiverName">The receiver name, or the empty string if the marker type has none.</param>
    public void SetCurrentMarker(string groupingName, string receiverName)
    {
        CurrentGroupingName = groupingName;
        CurrentReceiverName = receiverName;
    }

    /// <summary>
    /// Gets the location of a method of the current type.
    /// </summary>
    /// <param name="signature">The method signature.</param>
    /// <returns>The location of the method.</returns>
    public MethodLocation GetCurrentLocation(string signature)
        => new() { Namespace = CurrentNamespace, TypeName = CurrentTypeName, TypeFullName = CurrentTypeFullName, Signature = signature };

    /// <summary>
    /// Adds an implementation method at the end of the list of pending methods of an extension member.
    /// </summary>
    /// <param name="extensionMemberName">The name of the extension member.</param>
    /// <param name="method">The implementation method.</param>
    public void AddPendingMethod(string extensionMemberName, PendingMethod method)
    {
        if (!PendingMethodTable.TryGetValue(extensionMemberName, out List<PendingMethod>? PendingList))
        {
            PendingList = [];
            PendingMethodTable[extensionMemberName] = PendingList;
        }

        PendingList.Add(method);
    }

    /// <summary>
    /// Removes a method of the current type from the undocumented method table.
    /// </summary>
    /// <param name="signature">The method signature.</param>
    public void SetMethodDocumented(string signature)
    {
        if (UndocumentedMethodTable.TryGetValue(CurrentNamespace, out MethodDictionary? MethodTable) &&
            MethodTable.TryGetValue(CurrentTypeName, out List<FullMethodName>? MethodList))
        {
            _ = MethodList.Remove(new FullMethodName(CurrentNamespace, CurrentTypeName, signature));
        }
    }

    /// <summary>
    /// Finds the contract of a method, or creates a default one.
    /// </summary>
    /// <param name="location">The location of the method.</param>
    /// <param name="namespaceContract">The contract of the namespace, found or created.</param>
    /// <param name="typeContract">The contract of the type, found or created.</param>
    /// <returns>The contract of the method, found or created.</returns>
    public MethodContract FindMethod(MethodLocation location, out NamespaceContract namespaceContract, out TypeContract typeContract)
    {
        namespaceContract = Contract.Namespaces.FirstOrDefault(p => p.Namespace == location.Namespace) ?? new(location.Namespace, []);
        typeContract = namespaceContract.Types.FirstOrDefault(p => p.Signature == location.TypeFullName) ?? new(location.TypeFullName, []);

        return typeContract.Methods.FirstOrDefault(p => p.Signature == location.Signature)
            ?? new(location.Signature, InheritDoc: null, Preconditions: [], Postconditions: [], Exceptions: [], NoThrow: false);
    }

    /// <summary>
    /// Replaces or adds a method contract, then its type and namespace contracts, in the code contract.
    /// </summary>
    /// <param name="namespaceContract">The namespace contract that contains the type.</param>
    /// <param name="typeContract">The type contract that contains the method.</param>
    /// <param name="methodContract">The updated method contract.</param>
    public void ReplaceOrAdd(NamespaceContract namespaceContract, TypeContract typeContract, MethodContract methodContract)
    {
        TypeContract UpdatedType = typeContract with { Methods = ReplaceOrAdd(typeContract.Methods, p => p.Signature == methodContract.Signature, methodContract) };
        NamespaceContract UpdatedNamespace = namespaceContract with { Types = ReplaceOrAdd(namespaceContract.Types, p => p.Signature == UpdatedType.Signature, UpdatedType) };

        Contract = Contract with { Namespaces = ReplaceOrAdd(Contract.Namespaces, p => p.Namespace == UpdatedNamespace.Namespace, UpdatedNamespace) };
    }

    /// <summary>
    /// Removes from the code contract the types that remain in the undocumented type table, and the namespaces left empty.
    /// </summary>
    public void RemoveUndocumentedTypes()
    {
        foreach ((string NamespaceName, List<string> TypeNameList) in UndocumentedTypeTable)
            foreach (string TypeName in TypeNameList)
                RemoveType(NamespaceName, $"{NamespaceName}.{TypeName}");
    }

    /// <summary>
    /// Removes from the code contract the methods that remain in the undocumented method table.
    /// </summary>
    public void RemoveUndocumentedMethods()
    {
        foreach ((string NamespaceName, MethodDictionary MethodTable) in UndocumentedMethodTable)
            foreach ((string TypeName, List<FullMethodName> MethodList) in MethodTable)
                foreach (FullMethodName Method in MethodList)
                    RemoveMethod(NamespaceName, $"{NamespaceName}.{TypeName}", Method.Signature);
    }

    private void AddUndocumentedNamespace(NamespaceContract namespaceContract)
    {
        string NamespaceName = namespaceContract.Namespace;
        List<string> TypeNameList = [];
        MethodDictionary MethodTable = [];

        foreach (TypeContract Type in namespaceContract.Types)
        {
            if (StringFormatHelper.TryParseDeclaringTypeSignature(Type.Signature, out (string NamespaceQualifiedName, ImmutableArray<TypeSegment> Segments, int GenericParameterCount) Parts))
            {
                string TypeName = StringFormatHelper.ToTypeName(Parts.Segments.AsSpan());
                TypeNameList.Add(TypeName);
                MethodTable[TypeName] = [.. Type.Methods.Select(p => new FullMethodName(NamespaceName, TypeName, p.Signature))];
            }
        }

        UndocumentedTypeTable[NamespaceName] = TypeNameList;
        UndocumentedMethodTable[NamespaceName] = MethodTable;
    }

    // The type and its namespace always exist: parsing only replaces or adds types and namespaces, and each type is listed once.
    private void RemoveType(string namespaceName, string typeFullName)
    {
        int NamespaceIndex = IndexOf(Contract.Namespaces, p => p.Namespace == namespaceName);
        NamespaceContract Namespace = Contract.Namespaces[NamespaceIndex];
        int TypeIndex = IndexOf(Namespace.Types, p => p.Signature == typeFullName);
        ImmutableArray<TypeContract> Types = Namespace.Types.RemoveAt(TypeIndex);

        Contract = Contract with
        {
            Namespaces = Types.IsEmpty
                ? Contract.Namespaces.RemoveAt(NamespaceIndex)
                : Contract.Namespaces.SetItem(NamespaceIndex, Namespace with { Types = Types }),
        };
    }

    // The namespace or the type may have been removed with the undocumented types, but a remaining type still has the method.
    private void RemoveMethod(string namespaceName, string typeFullName, string signature)
    {
        int NamespaceIndex = IndexOf(Contract.Namespaces, p => p.Namespace == namespaceName);

        if (NamespaceIndex < 0)
            return;

        NamespaceContract Namespace = Contract.Namespaces[NamespaceIndex];
        int TypeIndex = IndexOf(Namespace.Types, p => p.Signature == typeFullName);

        if (TypeIndex < 0)
            return;

        TypeContract Type = Namespace.Types[TypeIndex];
        int MethodIndex = IndexOf(Type.Methods, p => p.Signature == signature);
        TypeContract UpdatedType = Type with { Methods = Type.Methods.RemoveAt(MethodIndex) };
        NamespaceContract UpdatedNamespace = Namespace with { Types = Namespace.Types.SetItem(TypeIndex, UpdatedType) };

        Contract = Contract with { Namespaces = Contract.Namespaces.SetItem(NamespaceIndex, UpdatedNamespace) };
    }

    private static ImmutableArray<T> ReplaceOrAdd<T>(ImmutableArray<T> items, Func<T, bool> isMatch, T item)
    {
        int Index = IndexOf(items, isMatch);

        return Index >= 0 ? items.SetItem(Index, item) : items.Add(item);
    }

    private static int IndexOf<T>(ImmutableArray<T> items, Func<T, bool> isMatch)
    {
        for (int i = 0; i < items.Length; i++)
            if (isMatch(items[i]))
                return i;

        return -1;
    }
}
