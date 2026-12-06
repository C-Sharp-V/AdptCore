namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using CSharpV.Models;
using CSharpV.StrykerTools;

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
    public TypeAndMemberDictionary UndocumentedMethodTable { get; } = [];

    /// <summary>
    /// Gets the undocumented property table.
    /// </summary>
    public TypeAndMemberDictionary UndocumentedPropertyTable { get; } = [];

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
        typeFullName = DocumentedTypeTable.Keys.Where(p => IsTypeOf(p, memberFullName)).MaxBy(p => p.Length) ?? string.Empty;

        return typeFullName.Length > 0;
    }

    /// <summary>
    /// Finds the type of the undocumented type table with the longest full name that, followed by a dot, begins the full name of a member whose declaring type is not documented,
    /// and removes it from the table, so that its type contract is kept.
    /// </summary>
    /// <param name="memberFullName">The member full name.</param>
    /// <param name="location">The location of the member upon return, with the signature as written after the type full name, or <see cref="MemberLocation.Empty"/> if no type is found.</param>
    /// <returns><see langword="true"/> if a type is found; otherwise, <see langword="false"/>.</returns>
    public bool TryKeepUndocumentedType(string memberFullName, out MemberLocation location)
    {
        location = MemberLocation.Empty;

        foreach ((string NamespaceName, List<string> TypeNameList) in UndocumentedTypeTable)
            foreach (string TypeName in TypeNameList)
            {
                string TypeFullName = $"{NamespaceName}.{TypeName}";

                // Stryker disable once Equality : two types of the same length that both begin the member name have the same full name, and the table lists each type once.
                if (IsTypeOf(TypeFullName, memberFullName) && TypeFullName.Length > location.TypeFullName.Length)
                    location = new() { Namespace = NamespaceName, TypeName = TypeName, TypeFullName = TypeFullName };
            }

        // Stryker disable once Boolean : with the empty location, the caller removes nothing from the undocumented member tables.
        if (location.TypeFullName.IsEmpty)
            return false;

        _ = UndocumentedTypeTable[location.Namespace].Remove(location.TypeName);
        location = location with { Signature = memberFullName[(location.TypeFullName.Length + 1)..] };
        return true;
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
    public MemberLocation GetCurrentLocation(string signature)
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
        => SetDocumented(UndocumentedMethodTable, CurrentNamespace, CurrentTypeName, signature);

    /// <summary>
    /// Removes a property of the current type from the undocumented property table.
    /// </summary>
    /// <param name="signature">The property signature.</param>
    public void SetPropertyDocumented(string signature)
        => SetDocumented(UndocumentedPropertyTable, CurrentNamespace, CurrentTypeName, signature);

    /// <summary>
    /// Removes a method from the undocumented method table.
    /// </summary>
    /// <param name="location">The location of the method.</param>
    public void SetMethodDocumented(MemberLocation location)
        => SetDocumented(UndocumentedMethodTable, location.Namespace, location.TypeName, location.Signature);

    /// <summary>
    /// Removes a property from the undocumented property table.
    /// </summary>
    /// <param name="location">The location of the property.</param>
    public void SetPropertyDocumented(MemberLocation location)
        => SetDocumented(UndocumentedPropertyTable, location.Namespace, location.TypeName, location.Signature);

    /// <summary>
    /// Finds the contract of a type, or creates a default one, with no invariant and no member.
    /// </summary>
    /// <param name="location">The location of the type, or of one of its members.</param>
    /// <param name="namespaceContract">The contract of the namespace, found or created.</param>
    /// <param name="typeContract">The contract of the type, found or created.</param>
    /// <returns><see langword="true"/> if the type contract is found; otherwise, <see langword="false"/>.</returns>
    public bool FindType(MemberLocation location, out NamespaceContract namespaceContract, out TypeContract typeContract)
    {
        namespaceContract = Contract.Namespaces.FirstOrDefault(p => p.Namespace == location.Namespace) ?? new(location.Namespace, []);

        if (namespaceContract.Types.FirstOrDefault(p => p.Signature == location.TypeFullName) is TypeContract Found)
        {
            typeContract = Found;
            return true;
        }

        typeContract = new(location.TypeFullName, [], [], []);
        return false;
    }

    /// <summary>
    /// Finds the contract of a method, or creates a default one.
    /// </summary>
    /// <param name="location">The location of the method.</param>
    /// <param name="namespaceContract">The contract of the namespace, found or created.</param>
    /// <param name="typeContract">The contract of the type, found or created.</param>
    /// <returns>The contract of the method, found or created.</returns>
    public MethodContract FindMethod(MemberLocation location, out NamespaceContract namespaceContract, out TypeContract typeContract)
    {
        _ = FindType(location, out namespaceContract, out typeContract);

        return typeContract.Methods.FirstOrDefault(p => p.Signature == location.Signature)
            ?? new(location.Signature, InheritDoc: null, MemberContract.Empty);
    }

    /// <summary>
    /// Finds the contract of a property, or creates a default one, with no accessor contract.
    /// </summary>
    /// <param name="location">The location of the property.</param>
    /// <param name="namespaceContract">The contract of the namespace, found or created.</param>
    /// <param name="typeContract">The contract of the type, found or created.</param>
    /// <returns>The contract of the property, found or created.</returns>
    public PropertyContract FindProperty(MemberLocation location, out NamespaceContract namespaceContract, out TypeContract typeContract)
    {
        _ = FindType(location, out namespaceContract, out typeContract);

        return typeContract.Properties.FirstOrDefault(p => p.Signature == location.Signature)
            ?? new(location.Signature, InheritDoc: null, GetterContract: null, SetterContract: null);
    }

    /// <summary>
    /// Replaces or adds a type contract, then its namespace contract, in the code contract.
    /// </summary>
    /// <param name="namespaceContract">The namespace contract that contains the type.</param>
    /// <param name="updatedType">The updated type contract.</param>
    public void ReplaceOrAdd(NamespaceContract namespaceContract, TypeContract updatedType)
    {
        NamespaceContract UpdatedNamespace = namespaceContract with { Types = ReplaceOrAdd(namespaceContract.Types, p => p.Signature == updatedType.Signature, updatedType) };

        Contract = Contract with { Namespaces = ReplaceOrAdd(Contract.Namespaces, p => p.Namespace == UpdatedNamespace.Namespace, UpdatedNamespace) };
    }

    /// <summary>
    /// Replaces or adds a method contract, then its type and namespace contracts, in the code contract.
    /// </summary>
    /// <param name="namespaceContract">The namespace contract that contains the type.</param>
    /// <param name="typeContract">The type contract that contains the method.</param>
    /// <param name="methodContract">The updated method contract.</param>
    public void ReplaceOrAdd(NamespaceContract namespaceContract, TypeContract typeContract, MethodContract methodContract)
        => ReplaceOrAdd(namespaceContract, typeContract with { Methods = ReplaceOrAdd(typeContract.Methods, p => p.Signature == methodContract.Signature, methodContract) });

    /// <summary>
    /// Replaces or adds a property contract, then its type and namespace contracts, in the code contract.
    /// </summary>
    /// <param name="namespaceContract">The namespace contract that contains the type.</param>
    /// <param name="typeContract">The type contract that contains the property.</param>
    /// <param name="propertyContract">The updated property contract.</param>
    public void ReplaceOrAdd(NamespaceContract namespaceContract, TypeContract typeContract, PropertyContract propertyContract)
        => ReplaceOrAdd(namespaceContract, typeContract with { Properties = ReplaceOrAdd(typeContract.Properties, p => p.Signature == propertyContract.Signature, propertyContract) });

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
        foreach ((string NamespaceName, MemberDictionary MethodTable) in UndocumentedMethodTable)
            foreach ((string TypeName, List<FullMemberName> MethodList) in MethodTable)
                foreach (FullMemberName Method in MethodList)
                    RemoveMethod(NamespaceName, $"{NamespaceName}.{TypeName}", Method.Signature);
    }

    /// <summary>
    /// Removes from the code contract the properties that remain in the undocumented property table.
    /// </summary>
    public void RemoveUndocumentedProperties()
    {
        foreach ((string NamespaceName, MemberDictionary PropertyTable) in UndocumentedPropertyTable)
            foreach ((string TypeName, List<FullMemberName> PropertyList) in PropertyTable)
                foreach (FullMemberName Property in PropertyList)
                    RemoveProperty(NamespaceName, $"{NamespaceName}.{TypeName}", Property.Signature);
    }

    private void AddUndocumentedNamespace(NamespaceContract namespaceContract)
    {
        string NamespaceName = namespaceContract.Namespace;
        List<string> TypeNameList = [];
        MemberDictionary MethodTable = [];
        MemberDictionary PropertyTable = [];

        foreach (TypeContract Type in namespaceContract.Types)
        {
            if (StringFormatHelper.TryParseDeclaringTypeSignature(Type.Signature, out (string NamespaceQualifiedName, ImmutableArray<TypeSegment> Segments, int GenericParameterCount) Parts))
            {
                string TypeName = StringFormatHelper.ToTypeName(Parts.Segments.AsSpan());
                TypeNameList.Add(TypeName);
                MethodTable[TypeName] = [.. Type.Methods.Select(p => new FullMemberName(NamespaceName, TypeName, p.Signature))];
                PropertyTable[TypeName] = [.. Type.Properties.Select(p => new FullMemberName(NamespaceName, TypeName, p.Signature))];
            }
        }

        UndocumentedTypeTable[NamespaceName] = TypeNameList;
        UndocumentedMethodTable[NamespaceName] = MethodTable;
        UndocumentedPropertyTable[NamespaceName] = PropertyTable;
    }

    private static bool IsTypeOf(string typeFullName, string memberFullName)
        => memberFullName.Length > typeFullName.Length &&
           memberFullName[typeFullName.Length] == '.' &&
           memberFullName.StartsWith(typeFullName, StringComparison.Ordinal);

    private static void SetDocumented(TypeAndMemberDictionary undocumentedTable, string namespaceName, string typeName, string signature)
    {
        if (undocumentedTable.TryGetValue(namespaceName, out MemberDictionary? MemberTable) &&
            MemberTable.TryGetValue(typeName, out List<FullMemberName>? MemberList))
        {
            _ = MemberList.Remove(new FullMemberName(namespaceName, typeName, signature));
        }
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

    // Each kind of member is removed by its own method rather than by a callback that updates the type, so that the code contains no lambda that creates an
    // object, which the translation to Dafny doesn't support.
    private void RemoveMethod(string namespaceName, string typeFullName, string signature)
    {
        if (!TryFindType(namespaceName, typeFullName, out int NamespaceIndex, out int TypeIndex))
            return;

        TypeContract Type = Contract.Namespaces[NamespaceIndex].Types[TypeIndex];

        ReplaceType(NamespaceIndex, TypeIndex, Type with { Methods = Type.Methods.RemoveAt(IndexOf(Type.Methods, p => p.Signature == signature)) });
    }

    private void RemoveProperty(string namespaceName, string typeFullName, string signature)
    {
        if (!TryFindType(namespaceName, typeFullName, out int NamespaceIndex, out int TypeIndex))
            return;

        TypeContract Type = Contract.Namespaces[NamespaceIndex].Types[TypeIndex];

        ReplaceType(NamespaceIndex, TypeIndex, Type with { Properties = Type.Properties.RemoveAt(IndexOf(Type.Properties, p => p.Signature == signature)) });
    }

    // The namespace or the type may have been removed with the undocumented types, but a remaining type still has the member.
    private bool TryFindType(string namespaceName, string typeFullName, out int namespaceIndex, out int typeIndex)
    {
        namespaceIndex = IndexOf(Contract.Namespaces, p => p.Namespace == namespaceName);
        typeIndex = namespaceIndex < 0 ? -1 : IndexOf(Contract.Namespaces[namespaceIndex].Types, p => p.Signature == typeFullName);

        return typeIndex >= 0;
    }

    private void ReplaceType(int namespaceIndex, int typeIndex, TypeContract updatedType)
    {
        NamespaceContract Namespace = Contract.Namespaces[namespaceIndex];
        NamespaceContract UpdatedNamespace = Namespace with { Types = Namespace.Types.SetItem(typeIndex, updatedType) };

        Contract = Contract with { Namespaces = Contract.Namespaces.SetItem(namespaceIndex, UpdatedNamespace) };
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
