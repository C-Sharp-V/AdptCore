namespace CSharpV.Adpt.Core.Test;

using System;
using System.Linq;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class MethodParsingTests
{
    [Test]
    public async Task TestMethodWithoutType()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Undocumented declaring type in '{SampleMembers.MethodFullName}', the method is skipped."]));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [TestCase("Ns.Other.Bar")]
    [TestCase("Ns.FooBar.Baz")]
    [TestCase("Ns.Foo")]
    public async Task TestMethodOfOtherType(string fullName)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, MethodMember(fullName, Param("@text"), InheritDocTag("N:Ns")));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.ErrorList, Is.Empty);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Undocumented declaring type in '{fullName}', the method is skipped."]));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [TestCase("Ns.Foo.")]
    [TestCase("Ns.Foo.Bar()")]
    [TestCase("Ns.Foo.#ctor``1")]
    [TestCase("Ns.Foo.Bar(string)")]
    [TestCase("Ns.Foo.Inner.Bar")]
    [TestCase("Ns.Foo.Bar(System.String@@)")]
    [TestCase("Ns.Foo.Bar(System.String@[])")]
    [TestCase("Ns.Foo.Bar(System.Collections.Generic.List{System.String@})")]
    [TestCase("Ns.Foo.Bar(System.String[0:])")]
    [TestCase("Ns.Foo.Bar(System.String[,])")]
    [TestCase("Ns.Foo.Bar(System.String[1:5])")]
    [TestCase("Ns.Foo.Bar(=FUNC:System.Void(System.Int32))")]
    [TestCase("Ns.Foo.Bar(`0[])")]
    [TestCase("Ns.Foo.#cctor(System.String)")]
    [TestCase("Ns.Foo.#cctor``1")]
    [TestCase("Ns.Foo.op_Implicit(System.String)")]
    [TestCase("Ns.Foo.op_Explicit(System.String)~")]
    [TestCase("Ns.Foo.op_Implicit(System.String)~System.Int32@")]
    [TestCase("Ns.Foo.op_Implicit(System.String)~`0")]
    [TestCase("Ns.Foo.Bar(System.String)~System.Int32")]
    [TestCase("Ns.Foo.IDisposable#Dispose")]
    [TestCase("Ns.Foo.System#IDisposable#")]
    [TestCase("Ns.Foo.System#IDisposable#Dispose~System.Int32")]
    [TestCase("Ns.Foo.System#IEquatable{System#String{}}#Equals(System.String)")]
    [TestCase("Ns.Foo.System#IEquatable{`0}#Equals(`0)")]
    [TestCase("Ns.Foo.Bar(Outer{System.Int32}.Inner)")]
    public async Task TestUnsupportedMethodSignature(string fullName)
        => await AssertUnsupportedMethodSignatureAsync(fullName).ConfigureAwait(false);

    [TestCase("System.Runtime.Intrinsics.Vector128", "As``2(System.Runtime.Intrinsics.Vector128{T})")]
    [TestCase("System.ArraySegment`1", "op_Implicit(T[])~System.ArraySegment{`0}")]
    [TestCase("System.Runtime.InteropServices.Java.JavaMarshal", "Initialize(delegate* unmanaged{System.Runtime.InteropServices.Java.MarkCrossReferencesArgs*, System.Void})")]
    [TestCase("Ns.E", "Initialize()")]
    public async Task TestSignatureNotWrittenByCompiler(string typeFullName, string signature)
    {
        string FullName = $"{typeFullName}.{signature}";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), TypeMember(typeFullName), MethodMember(FullName));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Unsupported method signature in '{FullName}', the method is skipped."]));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestSkippedMethodContentNotChecked()
    {
        const string FullName = "Ns.Foo.Bar()";

        string Method = MethodMember(FullName, Param("@text"), ExceptionTag("N:Ns", SampleMembers.NullDescription), InheritDocTag("N:Ns"));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.ErrorList, Is.Empty);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Unsupported method signature in '{FullName}', the method is skipped."]));
    }

    [Test]
    public async Task TestSkippedMethodKeepsOtherContracts()
    {
        const string FullName = "Ns.Foo.Bar()";

        AssemblyContract Contract = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, MethodMember(FullName), SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [TestCase("#ctor(System.String)")]
    [TestCase("op_Addition(System.String)")]
    [TestCase("Finalize(System.String)")]
    [TestCase("Bar``1(System.String)")]
    [TestCase("Bar(System.Collections.Generic.List{System.String})")]
    [TestCase("Bar(System.String[])")]
    [TestCase("Bar(System.String[0:,0:])")]
    [TestCase("Bar(System.String[0:,0:][])")]
    [TestCase("Bar(System.Byte*)")]
    [TestCase("Bar(System.Int32*[])")]
    [TestCase("Bar(System.String@)")]
    [TestCase("Bar(System.String[]@)")]
    [TestCase("Bar(System.String,System.Int32@,System.Byte*)")]
    [TestCase("Bar(System.Collections.Generic.List{System.String[]})")]
    [TestCase("Bar``1(``0[],System.Collections.Generic.List{``0*}@)")]
    [TestCase("#cctor")]
    [TestCase("op_Implicit(Ns.Foo)~System.Decimal")]
    [TestCase("op_Explicit(System.Decimal)~Ns.Foo")]
    [TestCase("op_CheckedExplicit(Ns.Foo)~System.Int32")]
    [TestCase("op_Implicit(Ns.Foo)~System.Collections.Generic.List{System.Int32[]}")]
    [TestCase("System#IDisposable#Dispose")]
    [TestCase("System#Collections#Generic#IComparer{System#Int32?}#Compare(System.Nullable{System.Int32},System.Nullable{System.Int32})")]
    [TestCase("System#IEquatable{System#Collections#Generic#List{System#Int32}[,]}#Equals(System.Collections.Generic.List{System.Int32}[0:,0:])")]
    [TestCase("Ns#IGen#G``1(``0)")]
    [TestCase("Ns#IConv{System#String}#op_Implicit(System.String)")]
    [TestCase("Bar(System.Collections.Generic.Dictionary{System.Int32,System.String}.KeyCollection)")]
    [TestCase("Bar(Ns.Outer{System.Int32}.Inner{System.String}.Deepest)")]
    [TestCase("Bar(Ns.NonGenericOuter.Nested)")]
    public async Task TestValidMethodSignature(string signature)
        => await AssertValidMethodSignatureAsync(signature).ConfigureAwait(false);

    [Test]
    public async Task TestMaxArrayRank()
        => await AssertValidMethodSignatureAsync($"Bar(System.String{ArraySuffix(MaxArrayRank)})").ConfigureAwait(false);

    [Test]
    public async Task TestArrayRankAboveLimit()
        => await AssertUnsupportedMethodSignatureAsync($"{SampleMembers.TypeFullName}.Bar(System.String{ArraySuffix(MaxArrayRank + 1)})").ConfigureAwait(false);

    [Test]
    public async Task TestMaxNestingDepth()
        => await AssertValidMethodSignatureAsync($"Bar(System.String{JaggedArraySuffix(StringFormatHelper.MaxNestingDepth)})").ConfigureAwait(false);

    [Test]
    public async Task TestNestingDepthAboveLimit()
        => await AssertUnsupportedMethodSignatureAsync($"{SampleMembers.TypeFullName}.Bar(System.String{JaggedArraySuffix(StringFormatHelper.MaxNestingDepth + 1)})").ConfigureAwait(false);

    [TestCase("<param/>", "")]
    [TestCase("""<param name="">Empty.</param>""", "")]
    [TestCase("""<param name="@text">Escaped.</param>""", "@text")]
    [TestCase("""<param name="1text">Digit.</param>""", "1text")]
    [TestCase("""<param name="text value">Space.</param>""", "text value")]
    public async Task TestInvalidParam(string param, string name)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, param, ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <param> name '{name}' in '{SampleMembers.MethodFullName}'."]));
    }

    [TestCase("<exception>Text.</exception>", "")]
    [TestCase("""<exception cref="System.ArgumentNullException">Text.</exception>""", "System.ArgumentNullException")]
    [TestCase("""<exception cref="M:System.ArgumentNullException">Text.</exception>""", "M:System.ArgumentNullException")]
    [TestCase("""<exception cref="T:ArgumentNullException">Text.</exception>""", "T:ArgumentNullException")]
    [TestCase("""<exception cref="T:">Text.</exception>""", "T:")]
    [TestCase("""<exception cref="!System.ArgumentNullException">Text.</exception>""", "!System.ArgumentNullException")]
    [TestCase("""<exception cref="P:System.ArgumentNullException">Text.</exception>""", "P:System.ArgumentNullException")]
    public async Task TestInvalidException(string exception, string cref)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName), exception);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <exception> cref '{cref}' in '{SampleMembers.MethodFullName}'."]));
    }

    [TestCase($"""<exception cref="{InvalidOperationCref}">{SampleMembers.NullDescription}</exception>""")]
    [TestCase($"""<exception cref="T:Ns.MyException">{SampleMembers.NullDescription}</exception>""")]
    [TestCase($"""<exception cref="{ArgumentNullCref}"/>""")]
    [TestCase($"""<exception cref="{ArgumentNullCref}"></exception>""")]
    [TestCase($"""<exception cref="{ArgumentNullCref}">   </exception>""")]
    [TestCase($"""<exception cref="!:ArgumentNullException">{SampleMembers.NullDescription}</exception>""")]
    [TestCase($"""<exception cref="!:System.ArgumentNullException">{SampleMembers.NullDescription}</exception>""")]
    [TestCase($"""<exception cref="!:">{SampleMembers.NullDescription}</exception>""")]
    [TestCase($"""<exception cref="!:Not a type name at all">{SampleMembers.NullDescription}</exception>""")]
    public async Task TestIgnoredException(string exception)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName), exception);
        AssemblyContract Expected = SampleMembers.FooContract();

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase(InvalidOperationCref)]
    [TestCase("!:ArgumentNullException")]
    public async Task TestIgnoredExceptionNextToConvertedOne(string ignoredCref)
    {
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     Param(SampleMembers.ParamName),
                                     ExceptionTag(ignoredCref, SampleMembers.NullDescription),
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        MethodContract Bar = SampleMembers.BarContract;
        AssemblyContract Expected = SampleMembers.FooContract(Bar with { Contract = Bar.Contract with { ThrowBehavior = ThrowBehavior.MayThrow } });

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMethodDocumentedTwice()
    {
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestUndocumentedMethodRemoved()
    {
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method("Old"), SampleMembers.BarContract);
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestDocumentedMethodWithoutConversionKept()
    {
        Precondition HandMade = ContractBuilder.ManualPrecondition("text.Length > 0", nameof(ArgumentException), "Hand made.");
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, HandMade));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [Test]
    public async Task TestUndocumentedMethodWithExtendedParametersRemoved()
    {
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method("Old(System.String[]@,System.Byte*)"), SampleMembers.BarContract);
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    private static async Task AssertValidMethodSignatureAsync(string signature)
    {
        string Method = MethodMember($"{SampleMembers.TypeFullName}.{signature}",
                                     Param(SampleMembers.ParamName),
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        AssemblyContract Expected = SampleMembers.FooContract(ContractBuilder.Method(signature, SampleMembers.NullPrecondition));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    private static async Task AssertUnsupportedMethodSignatureAsync(string fullName)
    {
        string Method = MethodMember(fullName, Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.ErrorList, Is.Empty);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Unsupported method signature in '{fullName}', the method is skipped."]));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    private static string ArraySuffix(int rank)
        => $"[{string.Join(',', Enumerable.Repeat("0:", rank))}]";

    private static string JaggedArraySuffix(int depth)
        => string.Concat(Enumerable.Repeat("[]", depth));

    // The rank limit of .NET arrays, applied by the data model extensions but not exposed by them.
    private const int MaxArrayRank = 32;
}
