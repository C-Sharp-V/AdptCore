namespace CSharpV.Adpt.Core.Test;

using System;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class TypeParsingTests
{
    [TestCase("Foo")]
    [TestCase("Ns.")]
    [TestCase(".Foo")]
    [TestCase("Ns..Foo")]
    [TestCase("Ns.Foo`")]
    [TestCase("Ns.Foo`0")]
    [TestCase("Ns.Foo`01")]
    [TestCase("Ns.Foo{System.String}")]
    [TestCase("Ns.@Foo")]
    [TestCase("Foo`1.Inner")]
    [TestCase("Ns.Outer`1..Inner")]
    [TestCase("Ns.Outer`1.Inner`")]
    [TestCase("Ns.Outer`1.Inner.")]
    [TestCase("Ns.Outer{System.String}.Inner")]
    public async Task TestInvalidTypeSignature(string fullName)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), TypeMember(fullName));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Unsupported type name '{fullName}'."]));
    }

    [Test]
    public async Task TestUndocumentedTypeRemoved()
    {
        TypeContract Foo = ContractBuilder.Type(SampleMembers.TypeFullName);
        TypeContract Old = ContractBuilder.Type("Ns.Old");
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Foo, Old));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Foo));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestDocumentedTypeWithoutMethodsKept()
    {
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method("Old"));
        AssemblyContract Expected = SampleMembers.FooContract();

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestNestedTypeAsNamespace()
    {
        const string Namespace = "Ns.Outer";
        const string TypeFullName = "Ns.Outer.Inner";

        string Method = MethodMember($"{TypeFullName}.{SampleMembers.MethodSignature}",
                                     Param(SampleMembers.ParamName),
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace, ContractBuilder.Type(TypeFullName, SampleMembers.BarContract)));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), TypeMember(TypeFullName), Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestGenericType()
    {
        const string TypeFullName = "Ns.Foo`1";
        const string MethodSignature = "Bar(`0)";
        const string Description = """<paramref name="item" /> is null.""";

        string Method = MethodMember($"{TypeFullName}.{MethodSignature}", Param("item"), ExceptionTag(ArgumentNullCref, Description));
        Precondition NotNull = ContractBuilder.Precondition("item is not null", nameof(ArgumentNullException), Description);
        TypeContract Type = ContractBuilder.Type(TypeFullName, ContractBuilder.Method(MethodSignature, NotNull));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Type));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), TypeMember(TypeFullName), Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase("Ns.Foo`1", "Bar(`1)")]
    [TestCase("Ns.Foo", "Bar(`0)")]
    [TestCase("Ns.Outer`1.Inner`1", "Bar(`2)")]
    [TestCase("Ns.Outer`1.Inner", "Bar(`1)")]
    [TestCase("Ns.Outer.Inner`1", "Bar(`1)")]
    public async Task TestTypeParameterOutOfRange(string typeFullName, string methodSignature)
    {
        string Method = MethodMember($"{typeFullName}.{methodSignature}", Param("item"));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), TypeMember(typeFullName), Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Unsupported method signature in '{typeFullName}.{methodSignature}', the method is skipped."]));
    }

    [TestCase("Ns.Outer`1.Inner`1", "Ns", "Bar(`0,`1)")]
    [TestCase("Ns.Outer`1.Inner", "Ns", "Bar(`0)")]
    [TestCase("Ns.Outer`1.Inner`1.Deepest", "Ns", "Bar``1(`0,`1,``0)")]
    [TestCase("Ns.Outer.Inner`1", "Ns.Outer", "Bar(`0)")]
    [TestCase("Ns.Outer.Generic`1.Plain", "Ns.Outer", "Bar(`0)")]
    public async Task TestNestedType(string typeFullName, string namespaceName, string methodSignature)
    {
        string Method = NullMethodMember($"{typeFullName}.{methodSignature}");
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(namespaceName, ContractBuilder.Type(typeFullName, NullMethod(methodSignature))));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), TypeMember(typeFullName), Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMethodAfterNestedType()
    {
        const string OuterFullName = "Ns.Outer`1";
        const string InnerFullName = "Ns.Outer`1.Inner`1";

        TypeContract Outer = ContractBuilder.Type(OuterFullName, NullMethod("A(`0)"), NullMethod("C"));
        TypeContract Inner = ContractBuilder.Type(InnerFullName, NullMethod("B(`0,`1)"));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Outer, Inner));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                TypeMember(OuterFullName),
                                                                NullMethodMember($"{OuterFullName}.A(`0)"),
                                                                TypeMember(InnerFullName),
                                                                NullMethodMember($"{InnerFullName}.B(`0,`1)"),
                                                                NullMethodMember($"{OuterFullName}.C"));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMethodAfterNonGenericNestedType()
    {
        const string OuterFullName = "Ns.Outer";
        const string InnerFullName = "Ns.Outer.Inner";

        NamespaceContract OuterNamespace = ContractBuilder.Namespace(SampleMembers.Namespace, ContractBuilder.Type(OuterFullName, NullMethod("A"), NullMethod("C")));
        NamespaceContract InnerNamespace = ContractBuilder.Namespace(OuterFullName, ContractBuilder.Type(InnerFullName, NullMethod("B")));
        AssemblyContract Expected = ContractBuilder.Assembly(OuterNamespace, InnerNamespace);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                TypeMember(OuterFullName),
                                                                NullMethodMember($"{OuterFullName}.A"),
                                                                TypeMember(InnerFullName),
                                                                NullMethodMember($"{InnerFullName}.B"),
                                                                NullMethodMember($"{OuterFullName}.C"));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMethodAfterDeeplyNestedType()
    {
        const string OuterFullName = "Ns.Outer`1";
        const string MiddleFullName = "Ns.Outer`1.Middle`1";
        const string InnerFullName = "Ns.Outer`1.Middle`1.Inner`1";
        const string SiblingFullName = "Ns.Outer`1.Middle`1.Sibling";

        TypeContract Outer = ContractBuilder.Type(OuterFullName, NullMethod("A(`0)"), NullMethod("G"));
        TypeContract Middle = ContractBuilder.Type(MiddleFullName, NullMethod("B(`0,`1)"), NullMethod("D(`1)"), NullMethod("F"));
        TypeContract Inner = ContractBuilder.Type(InnerFullName, NullMethod("C(`0,`1,`2)"));
        TypeContract Sibling = ContractBuilder.Type(SiblingFullName, NullMethod("E(`1)"));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Outer, Middle, Inner, Sibling));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                TypeMember(OuterFullName),
                                                                NullMethodMember($"{OuterFullName}.A(`0)"),
                                                                TypeMember(MiddleFullName),
                                                                NullMethodMember($"{MiddleFullName}.B(`0,`1)"),
                                                                TypeMember(InnerFullName),
                                                                NullMethodMember($"{InnerFullName}.C(`0,`1,`2)"),
                                                                NullMethodMember($"{MiddleFullName}.D(`1)"),
                                                                TypeMember(SiblingFullName),
                                                                NullMethodMember($"{SiblingFullName}.E(`1)"),
                                                                NullMethodMember($"{MiddleFullName}.F"),
                                                                NullMethodMember($"{OuterFullName}.G"));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMethodOfEarlierType()
    {
        const string OtherFullName = "Ns.Other";

        TypeContract Foo = ContractBuilder.Type(SampleMembers.TypeFullName, SampleMembers.BarContract);
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Foo));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, TypeMember(OtherFullName), SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestTypeDocumentedTwice()
    {
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod, SampleMembers.FooType);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMethodOfUndocumentedNestedType()
    {
        const string OuterFullName = "Ns.Outer`1";
        const string MethodFullName = $"{OuterFullName}.Inner.B(`0)";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), TypeMember(OuterFullName), NullMethodMember(MethodFullName));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Unsupported method signature in '{MethodFullName}', the method is skipped."]));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestNestedTypeClosingUp()
    {
        const string InnerFullName = "Ns.Outer`1.Inner`1";
        const string GoneFullName = "Ns.Outer`1.Gone";

        TypeContract Inner = ContractBuilder.Type(InnerFullName, NullMethod("B(`1)"), ContractBuilder.Method("Old(`0)"));
        TypeContract Gone = ContractBuilder.Type(GoneFullName, ContractBuilder.Method("Run"));
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Inner, Gone));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, ContractBuilder.Type(InnerFullName, NullMethod("B(`1)"))));

        using TestConversion Conversion = TestConversion.Create(Contract, TypeMember(InnerFullName), NullMethodMember($"{InnerFullName}.B(`1)"));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestChildrenOfTypeIgnored()
    {
        const string Type = $"""
            <member name="T:{SampleMembers.TypeFullName}">
            <param name="@invalid"/>
            <exception cref="invalid"/>
            <inheritdoc/>
            <inheritdoc/>
            </member>
            """;

        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), Type, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    private static string NullMethodMember(string fullName)
        => MethodMember(fullName, Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));

    private static MethodContract NullMethod(string signature)
        => ContractBuilder.Method(signature, SampleMembers.NullPrecondition);
}
