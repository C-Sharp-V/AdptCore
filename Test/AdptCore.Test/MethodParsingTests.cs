namespace CSharpV.Adpt.Core.Test;

using System;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class MethodParsingTests
{
    [Test]
    public void TestMethodWithoutType()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.BarMethod);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Method '{SampleMembers.MethodFullName}' does not belong to the last documented type."]));
    }

    [TestCase("Ns.Other.Bar")]
    [TestCase("Ns.FooBar.Baz")]
    [TestCase("Ns.Foo")]
    public void TestMethodOfOtherType(string fullName)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, MethodMember(fullName));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Method '{fullName}' does not belong to the last documented type."]));
    }

    [TestCase("Ns.Foo.")]
    [TestCase("Ns.Foo.Bar()")]
    [TestCase("Ns.Foo.#ctor``1")]
    [TestCase("Ns.Foo.Bar(string)")]
    [TestCase("Ns.Foo.System#IDisposable#Dispose")]
    [TestCase("Ns.Foo.Inner.Bar")]
    public void TestUnsupportedMethodSignature(string fullName)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, MethodMember(fullName));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Unsupported method signature in '{fullName}'."]));
    }

    [TestCase("#ctor(System.String)")]
    [TestCase("op_Addition(System.String)")]
    [TestCase("Finalize(System.String)")]
    [TestCase("Bar``1(System.String)")]
    [TestCase("Bar(System.Collections.Generic.List{System.String})")]
    public void TestValidMethodSignature(string signature)
    {
        string Method = MethodMember($"{SampleMembers.TypeFullName}.{signature}",
                                     Param(SampleMembers.ParamName),
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        AssemblyContract Expected = SampleMembers.FooContract(ContractBuilder.Method(signature, SampleMembers.NullPrecondition));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase("<param/>", "")]
    [TestCase("""<param name="">Empty.</param>""", "")]
    [TestCase("""<param name="@text">Escaped.</param>""", "@text")]
    [TestCase("""<param name="1text">Digit.</param>""", "1text")]
    [TestCase("""<param name="text value">Space.</param>""", "text value")]
    public void TestInvalidParam(string param, string name)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, param, ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <param> name '{name}' in '{SampleMembers.MethodFullName}'."]));
    }

    [TestCase("<exception>Text.</exception>", "")]
    [TestCase("""<exception cref="System.ArgumentNullException">Text.</exception>""", "System.ArgumentNullException")]
    [TestCase("""<exception cref="M:System.ArgumentNullException">Text.</exception>""", "M:System.ArgumentNullException")]
    [TestCase("""<exception cref="T:ArgumentNullException">Text.</exception>""", "T:ArgumentNullException")]
    [TestCase("""<exception cref="T:">Text.</exception>""", "T:")]
    [TestCase("""<exception cref="!:System.ArgumentNullException">Text.</exception>""", "!:System.ArgumentNullException")]
    public void TestInvalidException(string exception, string cref)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName), exception);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <exception> cref '{cref}' in '{SampleMembers.MethodFullName}'."]));
    }

    [TestCase($"""<exception cref="{InvalidOperationCref}">{SampleMembers.NullDescription}</exception>""")]
    [TestCase($"""<exception cref="T:Ns.MyException">{SampleMembers.NullDescription}</exception>""")]
    [TestCase($"""<exception cref="{ArgumentNullCref}"/>""")]
    [TestCase($"""<exception cref="{ArgumentNullCref}"></exception>""")]
    [TestCase($"""<exception cref="{ArgumentNullCref}">   </exception>""")]
    public void TestIgnoredException(string exception)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName), exception);
        AssemblyContract Expected = SampleMembers.FooContract();

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestIgnoredExceptionNextToConvertedOne()
    {
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     Param(SampleMembers.ParamName),
                                     ExceptionTag(InvalidOperationCref, SampleMembers.NullDescription),
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestMethodDocumentedTwice()
    {
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestUndocumentedMethodRemoved()
    {
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method("Old"), SampleMembers.BarContract);
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestDocumentedMethodWithoutConversionKept()
    {
        Precondition HandMade = ContractBuilder.Precondition("text.Length > 0", nameof(ArgumentException), "Hand made.");
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, HandMade));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }
}
