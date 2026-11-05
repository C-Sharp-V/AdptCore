namespace CSharpV.Adpt.Core.Test;

using System.Collections.Generic;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;
using static CSharpV.Adpt.Core.Test.SampleProperties;

[TestFixture]
internal sealed class AccessorAttributeTests
{
    private const string Description = "The text is required.";

    [TestCase(Get)]
    [TestCase(Set)]
    [TestCase("")]
    public async Task TestAccessorOnMethodElement(string accessor)
    {
        string[] TagList =
        [
            OnAccessor(accessor, PreconditionTag(ArgumentNullCref, SampleMembers.NullCondition, Description)),
            OnAccessor(accessor, PostconditionTag(SampleMembers.NullCondition, Description)),
            OnAccessor(accessor, ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription)),
            OnAccessor(accessor, ExceptionTag("!:IOException", Description)),
            OnAccessor(accessor, NoThrowTag),
        ];

        foreach (string Tag in TagList)
        {
            IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName), Tag)).ConfigureAwait(false);

            Assert.That(ErrorList, Is.EqualTo([$"Attribute 'accessor' in '{SampleMembers.MethodFullName}' is only valid in a property."]), Tag);
        }
    }

    [Test]
    public async Task TestAccessorOnConstructorElement()
    {
        const string FullName = "Ns.Foo.#ctor(System.Int32)";

        IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), MethodMember(FullName, OnAccessor(Set, ValuePreconditionTag))).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"Attribute 'accessor' in '{FullName}' is only valid in a property."]));
    }

    [TestCase("Get")]
    [TestCase("init")]
    [TestCase(" get")]
    [TestCase("")]
    public async Task TestInvalidAccessorValue(string accessor)
    {
        string[] TagList =
        [
            OnAccessor(accessor, ValuePreconditionTag),
            OnAccessor(accessor, ResultPostconditionTag),
            OnAccessor(accessor, ExceptionTag("!:IOException", Description)),
            OnAccessor(accessor, NoThrowTag),
        ];

        foreach (string Tag in TagList)
        {
            IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), PropertyMember(CountFullName, Tag)).ConfigureAwait(false);

            Assert.That(ErrorList, Is.EqualTo([$"Invalid accessor '{accessor}' in '{CountFullName}'."]), Tag);
        }
    }

    [Test]
    public async Task TestNoThrowPerAccessor()
    {
        string Property = PropertyMember(CountFullName, OnAccessor(Get, NoThrowTag), OnAccessor(Set, NoThrowTag));
        AssemblyContract Expected = FooContract(ContractBuilder.Property(CountSignature, NoThrowContract, NoThrowContract));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), Property).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestNoThrowWithExceptionOfOtherAccessor()
    {
        string Property = PropertyMember(CountFullName, OnAccessor(Get, NoThrowTag), OnAccessor(Set, ExceptionTag(InvalidOperationCref, Description)));
        AssemblyContract Expected = FooContract(ContractBuilder.Property(CountSignature, NoThrowContract, setterContract: null));

        AssemblyContract Output = await ConvertAsync(ContractBuilder.Assembly(), Property).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase(null, Get, "getter")]
    [TestCase(Get, null, "getter")]
    [TestCase(null, null, "getter")]
    [TestCase(Set, null, "setter")]
    [TestCase(Set, Set, "setter")]
    public async Task TestDuplicateNoThrow(string? first, string? second, string accessorName)
    {
        string Property = PropertyMember(CountFullName, WithOptionalAccessor(first, NoThrowTag), WithOptionalAccessor(second, NoThrowTag));

        IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), Property).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"More than one <nothrow> element for the {accessorName} in '{CountFullName}'."]));
    }

    [TestCase(null, Set, "setter")]
    [TestCase(Set, null, "setter")]
    [TestCase(null, null, "getter")]
    [TestCase(Get, Get, "getter")]
    public async Task TestNoThrowMixedWithException(string? noThrowAccessor, string? exceptionAccessor, string accessorName)
    {
        string Property = PropertyMember(CountFullName,
                                         WithOptionalAccessor(noThrowAccessor, NoThrowTag),
                                         WithOptionalAccessor(exceptionAccessor, ExceptionTag("!:IOException", Description)));

        IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), Property).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"<nothrow> mixed with <exception> elements for the {accessorName} in '{CountFullName}'."]));
    }

    [TestCase("""<nothrow accessor="get" cref="T:System.Exception"/>""")]
    [TestCase("""<nothrow accessor="set">The setter does not throw.</nothrow>""")]
    public async Task TestInvalidNoThrowOfProperty(string noThrow)
    {
        IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), PropertyMember(CountFullName, noThrow)).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"Invalid <nothrow> element in '{CountFullName}'."]));
    }

    private static string WithOptionalAccessor(string? accessor, string tag)
        => accessor is null ? tag : OnAccessor(accessor, tag);
}
