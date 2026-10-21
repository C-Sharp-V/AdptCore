namespace CSharpV.Adpt.Core.Test;

using System;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class ExplicitImplementationNameTests
{
    [TestCase("System#Collections#Generic#ICollection{System#Collections#Generic#KeyValuePair{TKey@TValue}}#Add(System.String)",
              "System#Collections#Generic#ICollection{System#Collections#Generic#KeyValuePair{TKey,TValue}}#Add(System.String)")]
    [TestCase("System#Collections#Generic#IEnumerable<System#String>#GetEnumerator",
              "System#Collections#Generic#IEnumerable{System#String}#GetEnumerator")]
    [TestCase("Ns#IFoo<Ns#IPair{System#String@System#Int32}>#Bar(System.String)",
              "Ns#IFoo{Ns#IPair{System#String,System#Int32}}#Bar(System.String)")]
    [TestCase("Ns#IFoo<Ns#IPair<System#String@System#Int32>>#Bar(System.String)",
              "Ns#IFoo{Ns#IPair{System#String,System#Int32}}#Bar(System.String)")]
    [TestCase("System#Numerics#IBinaryInteger<nint>#Bar(System.String)",
              "System#Numerics#IBinaryInteger{nint}#Bar(System.String)")]
    [TestCase("Ns#IFoo<System#String>#Bar(System.String@,System.Int32@)",
              "Ns#IFoo{System#String}#Bar(System.String@,System.Int32@)")]
    [TestCase("Ns#IFoo{System#String@System#Int32}#Bar(System.Collections.Generic.Dictionary{System.String,System.Int32}@)",
              "Ns#IFoo{System#String,System#Int32}#Bar(System.Collections.Generic.Dictionary{System.String,System.Int32}@)")]
    public void TestMethodNameNormalized(string writtenSignature, string normalizedSignature)
    {
        string Method = MethodMember(Escape($"{SampleMembers.TypeFullName}.{writtenSignature}"),
                                     Param(SampleMembers.ParamName),
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        AssemblyContract Expected = SampleMembers.FooContract(ContractBuilder.Method(normalizedSignature, SampleMembers.NullPrecondition));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.WarningList, Is.Empty);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase("Ns#IFoo<System#String@System#Int32>#Bar(System.String)", "Ns#IFoo{System#String,System#Int32}#Bar(System.String)")]
    [TestCase("Ns#IFoo<System#String>#Dispose", "Ns#IFoo{System#String}#Dispose")]
    public void TestSameContractAsCompilerForm(string writtenSignature, string compilerSignature)
    {
        string WrittenMethod = MethodMember(Escape($"{SampleMembers.TypeFullName}.{writtenSignature}"),
                                            Param(SampleMembers.ParamName),
                                            ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        string CompilerMethod = MethodMember($"{SampleMembers.TypeFullName}.{compilerSignature}",
                                             Param(SampleMembers.ParamName),
                                             ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));

        using TestConversion WrittenConversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, WrittenMethod);
        using TestConversion CompilerConversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, CompilerMethod);
        bool IsWrittenSuccess = WrittenConversion.Convert();
        bool IsCompilerSuccess = CompilerConversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsWrittenSuccess, Is.True);
        Assert.That(IsCompilerSuccess, Is.True);
        Assert.That(WrittenConversion.ReadOutput().Namespaces, Is.Not.Empty);
        Assert.That(WrittenConversion.ReadOutput().Namespaces, Is.EqualTo(CompilerConversion.ReadOutput().Namespaces));
    }

    [Test]
    public void TestExistingContractMatched()
    {
        const string WrittenSignature = "Ns#IFoo<System#String@System#Int32>#Bar(System.String)";
        const string NormalizedSignature = "Ns#IFoo{System#String,System#Int32}#Bar(System.String)";

        Precondition HandMade = ContractBuilder.ManualPrecondition("text.Length > 0", nameof(ArgumentException), "Hand made.");
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method(NormalizedSignature, HandMade));
        string Method = MethodMember(Escape($"{SampleMembers.TypeFullName}.{WrittenSignature}"), Param(SampleMembers.ParamName));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [Test]
    public void TestAlteredMethodMessageNormalized()
    {
        const string WrittenSignature = "Ns#IFoo<System#String>#Bar(System.String)";
        const string NormalizedSignature = "Ns#IFoo{System#String}#Bar(System.String)";

        ConverterOptions Options = new() { DisplayAlteredMethods = true };
        string Method = MethodMember(Escape($"{SampleMembers.TypeFullName}.{WrittenSignature}"),
                                     Param(SampleMembers.ParamName),
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.TypeFullName}.{NormalizedSignature}."]));
    }

    [TestCase("Ns#IFoo<System#String{}>#Bar(System.String)")]
    [TestCase("Ns#IFoo<System#String>#")]
    [TestCase("Ns#IFoo<System#String>Bar(System.String)")]
    [TestCase("IFoo<System.String>.Bar(System.String)")]
    [TestCase("Bar@(System.String)")]
    [TestCase("<Clone>$")]
    public void TestStillUnsupportedAfterNormalization(string writtenSignature)
    {
        string FullName = $"{SampleMembers.TypeFullName}.{writtenSignature}";
        string Method = MethodMember(Escape(FullName), Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.ErrorList, Is.Empty);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Unsupported method signature in '{FullName}', the method is skipped."]));
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [TestCase("Ns#IFoo<System#String@System#Int32>#Bar(System.String)", "Ns#IFoo{System#String,System#Int32}#Bar(System.String)")]
    [TestCase("Ns#IFoo<Ns#IPair<System#String@System#Int32>>#Bar(System.String@)", "Ns#IFoo{Ns#IPair{System#String,System#Int32}}#Bar(System.String@)")]
    [TestCase("Ns#IFoo<System#String>#Dispose", "Ns#IFoo{System#String}#Dispose")]
    public void TestInheritDocCrefNormalized(string writtenSignature, string normalizedSignature)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(Escape($"M:Ns.Base.{writtenSignature}")));
        MethodContract Inherited = ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, new FullMethodName("Ns", "Base", normalizedSignature));
        AssemblyContract Expected = SampleMembers.FooContract(Inherited);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase("M:Ns.Base.Ns#IFoo<System#String{}>#Bar(System.String)")]
    [TestCase("M:Ns.Base.<Clone>$")]
    public void TestInheritDocCrefStillInvalidAfterNormalization(string cref)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(Escape(cref)));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <inheritdoc> cref '{cref}' in '{SampleMembers.MethodFullName}'."]));
    }

    private static string Escape(string name)
        => SampleExtensions.Escape(name);
}
