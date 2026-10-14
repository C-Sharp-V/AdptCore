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
    #endregion

    /// <summary>
    /// Makes a documented type the current type, and removes it from the undocumented type table.
    /// </summary>
    /// <param name="namespaceName">The namespace name.</param>
    /// <param name="typeName">The type name.</param>
    /// <param name="typeParameterCount">The number of type parameters of the type.</param>
    /// <param name="typeFullName">The type full name.</param>
    public void SetCurrentType(string namespaceName, string typeName, int typeParameterCount, string typeFullName)
    {
        CurrentNamespace = namespaceName;
        CurrentTypeName = typeName;
        TypeParameterCount = typeParameterCount;
        CurrentTypeFullName = typeFullName;

        if (UndocumentedTypeTable.TryGetValue(namespaceName, out List<string>? TypeNameList))
            _ = TypeNameList.Remove(typeName);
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
    /// Finds the contract of a method of the current type, or creates a default one.
    /// </summary>
    /// <param name="signature">The method signature.</param>
    /// <param name="namespaceContract">The contract of the current namespace, found or created.</param>
    /// <param name="typeContract">The contract of the current type, found or created.</param>
    /// <returns>The contract of the method, found or created.</returns>
    public MethodContract FindCurrentMethod(string signature, out NamespaceContract namespaceContract, out TypeContract typeContract)
    {
        namespaceContract = Contract.Namespaces.FirstOrDefault(p => p.Namespace == CurrentNamespace) ?? new(CurrentNamespace, []);
        typeContract = namespaceContract.Types.FirstOrDefault(p => p.Signature == CurrentTypeFullName) ?? new(CurrentTypeFullName, []);

        return typeContract.Methods.FirstOrDefault(p => p.Signature == signature)
            ?? new(signature, InheritDoc: null, Preconditions: [], Postconditions: [], Exceptions: [], NoThrow: false);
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
            if (StringFormatHelper.TryParseDeclaringTypeSignature(Type.Signature, out (string NamespaceQualifiedName, string Identifier, int GenericParameterCount) Parts))
            {
                string TypeName = StringFormatHelper.ToTypeName(Parts.Identifier, Parts.GenericParameterCount);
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
