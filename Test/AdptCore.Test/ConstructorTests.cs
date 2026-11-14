namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;
using static CSharpV.Adpt.Core.Test.SampleProperties;

[TestFixture]
internal sealed class ConstructorTests
{
    private const string StaticConstructorFullName = "Ns.Foo.#cctor";
    private const string ConstructorSignature = "#ctor(System.Int32)";
    private const string CountCondition = "count >= 0";
    private const string CountDescription = "The count must not be negative.";

    [Test]
    public async Task TestPrimaryConstructor()
    {
        string Precondition = PreconditionTag(ArgumentOutOfRangeCref, CountCondition, CountDescription);
        string Type = $"""<member name="T:{SampleMembers.TypeFullName}"><param name="count">Count.</param>{Precondition}{NoThrowTag}</member>""";
        string Constructor = MethodMember($"{SampleMembers.TypeFullName}.{ConstructorSignature}", Param("count"), Precondition, NoThrowTag);
        MemberContract Contract = ContractBuilder.Contract(ContractBuilder.DeclaredPrecondition(CountCondition, nameof(ArgumentOutOfRangeException), CountDescription)) with { ThrowBehavior = ThrowBehavior.NoThrow };
        AssemblyContract Expected = SampleMembers.FooContract(ContractBuilder.Method(ConstructorSignature, Contract));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), Type, Constructor);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestContractElementsOfStaticConstructor()
    {
        string[] TagList =
        [
            PreconditionTag(ArgumentOutOfRangeCref, CountCondition, CountDescription),
            PostconditionTag(CountCondition, CountDescription),
            NoThrowTag,
        ];

        foreach (string Tag in TagList)
        {
            IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), MethodMember(StaticConstructorFullName, Tag)).ConfigureAwait(false);

            Assert.That(ErrorList, Is.EqualTo([$"Contract elements are not supported in static constructor '{StaticConstructorFullName}'."]), Tag);
        }
    }

    [Test]
    public async Task TestExceptionOfStaticConstructor()
    {
        string Method = MethodMember(StaticConstructorFullName, ExceptionTag(InvalidOperationCref, "The configuration is missing."));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.Empty);
    }
}
