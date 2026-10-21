namespace CSharpV.Adpt.Core.Test;

using System;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class InheritDocTests
{
    private const string BaseCref = "M:Ns.IBase.Bar(System.String)";
    private const string EmptyInheritDocTag = "<inheritdoc/>";
    private const string PropertyCref = "P:Ns.Foo.Text";

    [Test]
    public void TestInheritDoc()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(BaseCref));
        AssemblyContract Expected = SampleMembers.FooContract(InheritedBar());

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestInheritDocWithExtendedParameters()
    {
        const string InheritedSignature = "Bar(System.String[0:,0:][],System.Int32@,System.Byte*)";

        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag($"M:Ns.IBase.{InheritedSignature}"));
        MethodContract Inherited = ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, new FullMethodName("Ns", "IBase", InheritedSignature));
        AssemblyContract Expected = SampleMembers.FooContract(Inherited);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestInheritDocValueIgnored()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, $"""<inheritdoc cref="{BaseCref}">Some <b>text</b>.</inheritdoc>""");
        AssemblyContract Expected = SampleMembers.FooContract(InheritedBar());

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestInheritDocReplacesExplicitContract()
    {
        Postcondition Post = ContractBuilder.ManualPostcondition("text.Length > 0", "Post.");
        FullTypeName Thrown = new("System", nameof(InvalidOperationException));
        MethodContract Existing = new(SampleMembers.MethodSignature, InheritDoc: null, [SampleMembers.NullPrecondition], [Post], [Thrown], NoThrow: false);
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(BaseCref));
        AssemblyContract Expected = SampleMembers.FooContract(InheritedBar());

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Existing), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestInheritDocResetsNoThrow()
    {
        MethodContract Existing = new(SampleMembers.MethodSignature, InheritDoc: null, Preconditions: [], Postconditions: [], Exceptions: [], NoThrow: true);
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(BaseCref));
        AssemblyContract Expected = SampleMembers.FooContract(InheritedBar());

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Existing), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestInheritDocReplacesOtherInheritDoc()
    {
        MethodContract Existing = ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, new FullMethodName("Ns", "IOther", SampleMembers.MethodSignature));
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(BaseCref));
        AssemblyContract Expected = SampleMembers.FooContract(InheritedBar());

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Existing), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestTwoInheritDoc()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(BaseCref), InheritDocTag(BaseCref));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"More than one <inheritdoc> element in '{SampleMembers.MethodFullName}'."]));
    }

    [TestCase($"""<param name="{SampleMembers.ParamName}">Parameter.</param>""")]
    [TestCase($"""<exception cref="{ArgumentNullCref}">{SampleMembers.NullDescription}</exception>""")]
    [TestCase($"""<exception cref="{InvalidOperationCref}">Ignored type.</exception>""")]
    [TestCase($"""<precondition exception="{ArgumentNullCref}" condition="text is not null">Declared.</precondition>""")]
    [TestCase("""<postcondition condition="Result is not null">Declared.</postcondition>""")]
    public void TestInheritDocWithOtherChild(string otherChild)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(BaseCref), otherChild);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"<inheritdoc> mixed with <param>, <exception>, <precondition> or <postcondition> elements in '{SampleMembers.MethodFullName}'."]));
    }

    [TestCase("""<inheritdoc cref=""/>""", "")]
    [TestCase("""<inheritdoc cref="N:Ns"/>""", "N:Ns")]
    [TestCase("""<inheritdoc cref="!:Text"/>""", "!:Text")]
    [TestCase("""<inheritdoc cref="X:Ns.Foo.Text"/>""", "X:Ns.Foo.Text")]
    [TestCase("""<inheritdoc cref="p:Ns.Foo.Text"/>""", "p:Ns.Foo.Text")]
    [TestCase("""<inheritdoc cref="P"/>""", "P")]
    [TestCase("""<inheritdoc cref="Ns.IBase.Bar(System.String)"/>""", "Ns.IBase.Bar(System.String)")]
    [TestCase("""<inheritdoc cref="M:Bar(System.String)"/>""", "M:Bar(System.String)")]
    [TestCase("""<inheritdoc cref="M:Ns.IBase.Bar()"/>""", "M:Ns.IBase.Bar()")]
    [TestCase("""<inheritdoc cref="M:Ns.IBase`1.Bar(`1)"/>""", "M:Ns.IBase`1.Bar(`1)")]
    [TestCase("""<inheritdoc cref="M:Ns.IBase.Bar(System.String@@)"/>""", "M:Ns.IBase.Bar(System.String@@)")]
    [TestCase("""<inheritdoc cref="M:Ns.IBase.Bar(System.String[0:])"/>""", "M:Ns.IBase.Bar(System.String[0:])")]
    public void TestInvalidInheritDoc(string inheritDoc, string cref)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, inheritDoc);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <inheritdoc> cref '{cref}' in '{SampleMembers.MethodFullName}'."]));
    }

    [TestCase("<inheritdoc/>")]
    [TestCase("<inheritdoc>Some <b>text</b>.</inheritdoc>")]
    public void TestEmptyInheritDoc(string inheritDoc)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, inheritDoc);
        AssemblyContract Expected = SampleMembers.FooContract(EmptyInheritedBar());

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestEmptyInheritDocReplacesExplicitContract()
    {
        Postcondition Post = ContractBuilder.ManualPostcondition("text.Length > 0", "Post.");
        FullTypeName Thrown = new("System", nameof(InvalidOperationException));
        MethodContract Existing = new(SampleMembers.MethodSignature, InheritDoc: null, [SampleMembers.NullPrecondition], [Post], [Thrown], NoThrow: false);
        string Method = MethodMember(SampleMembers.MethodFullName, EmptyInheritDocTag);
        AssemblyContract Expected = SampleMembers.FooContract(EmptyInheritedBar());

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Existing), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestEmptyInheritDocResetsNoThrow()
    {
        MethodContract Existing = new(SampleMembers.MethodSignature, InheritDoc: null, Preconditions: [], Postconditions: [], Exceptions: [], NoThrow: true);
        string Method = MethodMember(SampleMembers.MethodFullName, EmptyInheritDocTag);
        AssemblyContract Expected = SampleMembers.FooContract(EmptyInheritedBar());

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Existing), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestEmptyInheritDocReplacesOtherInheritDoc()
    {
        AssemblyContract Contract = SampleMembers.FooContract(InheritedBar());
        string Method = MethodMember(SampleMembers.MethodFullName, EmptyInheritDocTag);
        AssemblyContract Expected = SampleMembers.FooContract(EmptyInheritedBar());

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestInheritDocReplacesEmptyInheritDoc()
    {
        AssemblyContract Contract = SampleMembers.FooContract(EmptyInheritedBar());
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(BaseCref));
        AssemblyContract Expected = SampleMembers.FooContract(InheritedBar());

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestEmptyInheritDocKept()
    {
        AssemblyContract Contract = SampleMembers.FooContract(EmptyInheritedBar());
        string Method = MethodMember(SampleMembers.MethodFullName, EmptyInheritDocTag);

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [Test]
    public void TestPartlyEmptyInheritDocInContract()
    {
        MethodContract Existing = ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, new FullMethodName(string.Empty, "IBase", SampleMembers.MethodSignature));
        string Method = MethodMember(SampleMembers.MethodFullName, EmptyInheritDocTag);

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Existing), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["The code contract is not valid."]));
    }

    [Test]
    public void TestExplicitReplacesEmptyInheritDoc()
    {
        AssemblyContract Contract = SampleMembers.FooContract(EmptyInheritedBar());
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestEmptyAndNamedInheritDoc()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, EmptyInheritDocTag, InheritDocTag(BaseCref));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"More than one <inheritdoc> element in '{SampleMembers.MethodFullName}'."]));
    }

    [Test]
    public void TestEmptyInheritDocWithOtherChild()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, EmptyInheritDocTag, $"""<param name="{SampleMembers.ParamName}">Parameter.</param>""");

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"<inheritdoc> mixed with <param>, <exception>, <precondition> or <postcondition> elements in '{SampleMembers.MethodFullName}'."]));
    }

    [Test]
    public void TestExplicitReplacesInheritDoc()
    {
        AssemblyContract Contract = SampleMembers.FooContract(InheritedBar());
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void TestExplicitWithoutConditionResetsInheritDoc(bool isEmptyInheritDoc)
    {
        AssemblyContract Contract = SampleMembers.FooContract(isEmptyInheritDoc ? EmptyInheritedBar() : InheritedBar());
        AssemblyContract Expected = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestExplicitWithoutExceptionResetsInheritDoc()
    {
        AssemblyContract Contract = SampleMembers.FooContract(InheritedBar());
        AssemblyContract Expected = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature));
        string Method = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestDeclaredConditionReplacesInheritDoc()
    {
        const string Condition = "text is not null";
        const string Description = "Text is required.";

        AssemblyContract Contract = SampleMembers.FooContract(InheritedBar());
        string Method = MethodMember(SampleMembers.MethodFullName, PreconditionTag(ArgumentNullCref, Condition, Description));
        Precondition Declared = ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentNullException), Description);
        AssemblyContract Expected = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, Declared));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase(PropertyCref)]
    [TestCase("T:Ns.IBase")]
    [TestCase("F:Ns.Foo.Field")]
    [TestCase("E:Ns.Foo.Changed")]
    [TestCase("P:")]
    [TestCase("T:Not a type name at all")]
    public void TestNonMethodInheritDocSkipped(string cref)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(cref));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public void TestNonMethodInheritDocKeepsContract()
    {
        Precondition HandMade = ContractBuilder.ManualPrecondition("text.Length > 0", nameof(ArgumentException), "Hand made.");
        Postcondition Post = ContractBuilder.ManualPostcondition("Result is not null", "Post.");
        FullTypeName Thrown = new("System", nameof(InvalidOperationException));
        MethodContract Existing = new(SampleMembers.MethodSignature, InheritDoc: null, [SampleMembers.NullPrecondition, HandMade], [Post], [Thrown], NoThrow: false);
        AssemblyContract Contract = SampleMembers.FooContract(Existing);
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(PropertyCref));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [Test]
    public void TestNonMethodInheritDocKeepsInheritedContract()
    {
        AssemblyContract Contract = SampleMembers.FooContract(InheritedBar());
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(PropertyCref));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [Test]
    public void TestNonMethodInheritDocNextToConvertedMethod()
    {
        const string OtherSignature = "Other(System.String)";

        string Method = MethodMember($"{SampleMembers.TypeFullName}.{OtherSignature}", InheritDocTag(PropertyCref));
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestNonMethodInheritDocWithOtherChild()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(PropertyCref), Param(SampleMembers.ParamName));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"<inheritdoc> mixed with <param>, <exception>, <precondition> or <postcondition> elements in '{SampleMembers.MethodFullName}'."]));
    }

    [Test]
    public void TestTwoNonMethodInheritDoc()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(PropertyCref), InheritDocTag(PropertyCref));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"More than one <inheritdoc> element in '{SampleMembers.MethodFullName}'."]));
    }

    private static MethodContract InheritedBar()
        => ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, new FullMethodName("Ns", "IBase", SampleMembers.MethodSignature));

    private static MethodContract EmptyInheritedBar()
        => ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, FullMethodName.Empty);
}
