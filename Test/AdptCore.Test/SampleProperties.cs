namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

internal static class SampleProperties
{
    public const string CountSignature = "Count";
    public const string CountFullName = "Ns.Foo.Count";
    public const string ItemSignature = "Item(System.String)";
    public const string ItemFullName = "Ns.Foo.Item(System.String)";
    public const string KeyName = "key";
    public const string KeyNullDescription = """<paramref name="key" /> is null.""";
    public const string KeyNullCondition = "key is not null";
    public const string ValueCondition = "value >= 0";
    public const string ValueDescription = "The count must not be negative.";
    public const string ResultCondition = "result >= 0";
    public const string ResultDescription = "The count is not negative.";
    public const string Get = "get";
    public const string Set = "set";

    public static string ValuePreconditionTag => PreconditionTag(ArgumentOutOfRangeCref, ValueCondition, ValueDescription);

    public static string ResultPostconditionTag => PostconditionTag(ResultCondition, ResultDescription);

    public static Precondition ValuePrecondition => ContractBuilder.DeclaredPrecondition(ValueCondition, nameof(ArgumentOutOfRangeException), ValueDescription);

    public static Postcondition ResultPostcondition => ContractBuilder.DeclaredPostcondition(ResultCondition, ResultDescription);

    public static Precondition KeyNullPrecondition => ContractBuilder.Precondition(KeyNullCondition, nameof(ArgumentNullException), KeyNullDescription);

    public static MemberContract ValueContract => ContractBuilder.Contract(ValuePrecondition);

    public static MemberContract ResultContract => MemberContract.Empty with { Postconditions = [ResultPostcondition] };

    public static MemberContract NoThrowContract => MemberContract.Empty with { ThrowBehavior = ThrowBehavior.NoThrow };

    public static MemberContract MayThrowContract => MemberContract.Empty with { ThrowBehavior = ThrowBehavior.MayThrow };

    public static AssemblyContract FooContract(params ImmutableArray<PropertyContract> properties)
        => ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, ContractBuilder.TypeWithProperties(SampleMembers.TypeFullName, properties)));

    public static async Task<AssemblyContract> ConvertAsync(AssemblyContract existing, params IEnumerable<string> members)
    {
        using TestConversion Conversion = TestConversion.Create(SamplePatterns.Options, existing, [SampleMembers.FooType, .. members]);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return Conversion.ReadOutput();
    }

    public static async Task<IReadOnlyList<string>> ConvertWithErrorsAsync(AssemblyContract existing, params IEnumerable<string> members)
    {
        using TestConversion Conversion = TestConversion.Create(SamplePatterns.Options, existing, [SampleMembers.FooType, .. members]);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);

        return Conversion.Recorder.ErrorList;
    }
}
