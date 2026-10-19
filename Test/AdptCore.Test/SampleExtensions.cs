namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using CSharpV.Models;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

internal static class SampleExtensions
{
    public const string Namespace = "Ns";
    public const string TypeFullName = "Ns.E";
    public const string Grouping = "<G>$AB12";
    public const string Marker = "<M>$M1";
    public const string MarkerFullName = $"{TypeFullName}.{Grouping}.{Marker}";
    public const string ReceiverName = "s";
    public const string RepeatSignature = "Repeat(System.String,System.Int32)";
    public const string RepeatFullName = $"{TypeFullName}.{RepeatSignature}";
    public const string RepeatSkeletonName = $"{TypeFullName}.{Grouping}.Repeat(System.Int32)";
    public const string CountName = "count";
    public const string ReceiverNullDescription = """<paramref name="s" /> is null.""";
    public const string CountDescription = """<paramref name="count" /> is negative or zero.""";

    public static string EType => TypeMember(TypeFullName);

    public static string ReceiverMarker => MarkerMember(MarkerFullName, Param(ReceiverName));

    public static string RepeatImplementation => ImplementationMember(RepeatSignature, RepeatSkeletonName);

    public static string RepeatSkeleton => SkeletonMember(RepeatSkeletonName,
                                                          Param(CountName),
                                                          ExceptionTag(ArgumentNullCref, ReceiverNullDescription),
                                                          ExceptionTag(ArgumentOutOfRangeCref, CountDescription));

    public static Precondition ReceiverNullPrecondition => ContractBuilder.Precondition("s is not null", nameof(ArgumentNullException), ReceiverNullDescription);

    public static Precondition CountPrecondition => ContractBuilder.Precondition("count > 0", nameof(ArgumentOutOfRangeException), CountDescription);

    public static MethodContract RepeatContract => ContractBuilder.Method(RepeatSignature, ReceiverNullPrecondition, CountPrecondition);

    public static string MarkerMember(string fullName, params IEnumerable<string> children)
        => $"""<member name="T:{Escape(fullName)}">{string.Concat(children)}</member>""";

    public static string ImplementationMember(string signature, string skeletonName)
        => MethodMember($"{TypeFullName}.{signature}", InheritDocTag($"M:{Escape(skeletonName)}"));

    public static string SkeletonMember(string fullName, params IEnumerable<string> children)
        => MethodMember(Escape(fullName), children);

    // Compiler-generated names contain '<' and '>', which the documentation file escapes in attributes.
    public static string Escape(string name)
        => name.Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);

    public static AssemblyContract EContract(params ImmutableArray<MethodContract> methods)
        => ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace, ContractBuilder.Type(TypeFullName, methods)));
}
