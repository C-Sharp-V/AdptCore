namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using CSharpV.Models;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

internal static class SampleMembers
{
    public const string Namespace = "Ns";
    public const string TypeFullName = "Ns.Foo";
    public const string MethodSignature = "Bar(System.String)";
    public const string MethodFullName = "Ns.Foo.Bar(System.String)";
    public const string ParamName = "text";
    public const string NullDescription = """<paramref name="text" /> is null.""";
    public const string NullCondition = "text is not null";
    public const string UnknownDescription = """<paramref name="text" /> is unknown.""";
    public const string UnknownPattern = """<paramref name="|P1|"/> is unknown.""";

    public static string FooType => TypeMember(TypeFullName);

    public static string BarMethod => MethodMember(MethodFullName, Param(ParamName), ExceptionTag(ArgumentNullCref, NullDescription));

    public static string BarUnknownMethod => MethodMember(MethodFullName, Param(ParamName), ExceptionTag(ArgumentCref, UnknownDescription));

    public static string TextMethod(string name, params IEnumerable<string> descriptions)
        => MethodMember($"{TypeFullName}.{name}(System.String)", [Param(ParamName), .. descriptions.Select(p => ExceptionTag(ArgumentCref, p))]);

    public static Precondition NullPrecondition => ContractBuilder.Precondition(NullCondition, nameof(ArgumentNullException), NullDescription);

    public static MethodContract BarContract => ContractBuilder.Method(MethodSignature, NullPrecondition);

    public static AssemblyContract FooContract(params ImmutableArray<MethodContract> methods)
        => ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace, ContractBuilder.Type(TypeFullName, methods)));
}
