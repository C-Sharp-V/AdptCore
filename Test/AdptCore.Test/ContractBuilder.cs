namespace CSharpV.Adpt.Core.Test;

using System.Collections.Immutable;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using CSharpV.Models;

internal static class ContractBuilder
{
    public const string AssemblyName = "OldAssembly";
    public const string AssemblyVersion = "1.0.0";
    public const string AssemblyHash = "OldHash";
    public const string SystemNamespace = "System";

    public static AssemblyContract Assembly(params ImmutableArray<NamespaceContract> namespaces)
        => new(AssemblyHash, AssemblyName, AssemblyVersion, namespaces);

    public static NamespaceContract Namespace(string name, params ImmutableArray<TypeContract> types)
        => new(name, types);

    public static TypeContract Type(string signature, params ImmutableArray<MethodContract> methods)
        => new(signature, [], methods, []);

    public static TypeContract TypeWithProperties(string signature, params ImmutableArray<PropertyContract> properties)
        => new(signature, [], [], properties);

    public static TypeContract TypeWithInvariants(string signature, params ImmutableArray<Invariant> invariants)
        => new(signature, invariants, [], []);

    public static MethodContract Method(string signature, params ImmutableArray<Precondition> preconditions)
        => new(signature, InheritDoc: null, Contract(preconditions));

    public static MethodContract Method(string signature, MemberContract contract)
        => new(signature, InheritDoc: null, contract);

    public static MethodContract InheritedMethod(string signature, FullMemberName inheritDoc)
        => new(signature, inheritDoc, MemberContract.Empty);

    public static MemberContract Contract(params ImmutableArray<Precondition> preconditions)
        => new(preconditions, Postconditions: [], Exceptions: [], ThrowBehavior.Unspecified);

    public static PropertyContract Property(string signature, MemberContract? getterContract, MemberContract? setterContract)
        => new(signature, InheritDoc: null, getterContract, setterContract);

    // The precondition the library infers from an <exception> element.
    public static Precondition Precondition(string condition, string exceptionTypeName, string description)
        => new(condition, new FullTypeName(SystemNamespace, exceptionTypeName), description, ConditionSource.Inferred);

    public static Precondition DeclaredPrecondition(string condition, string exceptionTypeName, string description)
        => new(condition, new FullTypeName(SystemNamespace, exceptionTypeName), description, ConditionSource.Declared);

    public static Precondition ManualPrecondition(string condition, string exceptionTypeName, string description)
        => new(condition, new FullTypeName(SystemNamespace, exceptionTypeName), description, ConditionSource.Manual);

    public static Postcondition DeclaredPostcondition(string condition, string description)
        => new(condition, description, ConditionSource.Declared);

    public static Postcondition ManualPostcondition(string condition, string description)
        => new(condition, description, ConditionSource.Manual);

    public static Invariant DeclaredInvariant(string condition, string description)
        => new(condition, description, ConditionSource.Declared);

    public static Invariant ManualInvariant(string condition, string description)
        => new(condition, description, ConditionSource.Manual);

    public static MemoryStream ToStream(AssemblyContract contract, JsonSerializerOptions? options = null)
    {
        MemoryStream Stream = new();
        JsonSerializer.Serialize(Stream, contract, GetTypeInfo(options));
        Stream.Position = 0;
        return Stream;
    }

    public static string ToText(AssemblyContract contract)
        => JsonSerializer.Serialize(contract, DataModelJsonContext.Default.AssemblyContract);

    public static AssemblyContract FromStream(Stream stream, JsonSerializerOptions? options = null)
    {
        stream.Position = 0;
        return JsonSerializer.Deserialize(stream, GetTypeInfo(options)) is AssemblyContract Contract
            ? Contract
            : throw new JsonException("The stream does not contain a code contract.");
    }

    // Same resolution as the library: the context is added after the resolvers of the client options, on a copy of them.
    private static JsonTypeInfo GetTypeInfo(JsonSerializerOptions? options)
    {
        if (options is null)
            return DataModelJsonContext.Default.AssemblyContract;

        JsonSerializerOptions Combined = new(options);

        // Options that already use the context, such as its own options, reject a second copy of it in the chain.
        if (!Combined.TypeInfoResolverChain.Contains(DataModelJsonContext.Default))
            Combined.TypeInfoResolverChain.Add(DataModelJsonContext.Default);

        return Combined.GetTypeInfo(typeof(AssemblyContract));
    }
}
