namespace CSharpV.Adpt.Core.Test;

using System;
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
    public void TestInvalidTypeSignature(string fullName)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), TypeMember(fullName));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Unsupported type name '{fullName}'."]));
    }

    [Test]
    public void TestUndocumentedTypeRemoved()
    {
        TypeContract Foo = ContractBuilder.Type(SampleMembers.TypeFullName);
        TypeContract Old = ContractBuilder.Type("Ns.Old");
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Foo, Old));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Foo));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestDocumentedTypeWithoutMethodsKept()
    {
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method("Old"));
        AssemblyContract Expected = SampleMembers.FooContract();

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestNestedTypeAsNamespace()
    {
        const string Namespace = "Ns.Outer";
        const string TypeFullName = "Ns.Outer.Inner";

        string Method = MethodMember($"{TypeFullName}.{SampleMembers.MethodSignature}",
                                     Param(SampleMembers.ParamName),
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace, ContractBuilder.Type(TypeFullName, SampleMembers.BarContract)));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), TypeMember(TypeFullName), Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestGenericType()
    {
        const string TypeFullName = "Ns.Foo`1";
        const string MethodSignature = "Bar(`0)";
        const string Description = """<paramref name="item" /> is null.""";

        string Method = MethodMember($"{TypeFullName}.{MethodSignature}", Param("item"), ExceptionTag(ArgumentNullCref, Description));
        Precondition NotNull = ContractBuilder.Precondition("item is not null", nameof(ArgumentNullException), Description);
        TypeContract Type = ContractBuilder.Type(TypeFullName, ContractBuilder.Method(MethodSignature, NotNull));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Type));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), TypeMember(TypeFullName), Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase("Ns.Foo`1", "Bar(`1)")]
    [TestCase("Ns.Foo", "Bar(`0)")]
    public void TestTypeParameterOutOfRange(string typeFullName, string methodSignature)
    {
        string Method = MethodMember($"{typeFullName}.{methodSignature}", Param("item"));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), TypeMember(typeFullName), Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Unsupported method signature in '{typeFullName}.{methodSignature}'."]));
    }

    [Test]
    public void TestChildrenOfTypeIgnored()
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
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }
}
