namespace CSharpV.Adpt.Core.Test;

using System;
using System.Buffers.Text;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class ClosingUpTests
{
    [Test]
    public void TestHash()
    {
        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        string Expected = Base64Url.EncodeToString(SHA256.HashData(Conversion.DocumentationStream.ToArray()));
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Hash, Is.EqualTo(Expected));
    }

    [Test]
    public void TestHashFromCurrentPosition()
    {
        byte[] Prefix = [0xFF, 0xFE, 0x00];
        byte[] Documentation = Encoding.UTF8.GetBytes(Build(SampleMembers.FooType, SampleMembers.BarMethod));
        string Expected = Base64Url.EncodeToString(SHA256.HashData(Documentation));
        MemoryStream DocumentationStream = new([.. Prefix, .. Documentation]);

        using TestConversion Conversion = TestConversion.FromStreams(DocumentationStream, ContractBuilder.ToStream(SampleMembers.FooContract()), ConverterOptions.Empty);
        DocumentationStream.Position = Prefix.Length;
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Hash, Is.EqualTo(Expected));
    }

    [Test]
    public void TestHashIncludesTrailingBytes()
    {
        string Document = $"{Build(SampleMembers.FooType, SampleMembers.BarMethod)}\r\n\r\n    \r\n";

        using TestConversion Conversion = TestConversion.FromDocument(Document, SampleMembers.FooContract());
        string Expected = Base64Url.EncodeToString(SHA256.HashData(Conversion.DocumentationStream.ToArray()));
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Hash, Is.EqualTo(Expected));
    }

    [Test]
    public void TestHashOfChunkedStream()
    {
        byte[] Documentation = Encoding.UTF8.GetBytes(Build(SampleMembers.FooType, SampleMembers.BarMethod));
        string Expected = Base64Url.EncodeToString(SHA256.HashData(Documentation));

        using TestConversion Conversion = TestConversion.FromStreams(new ChunkedStream(Documentation, chunkSize: 7),
                                                                     ContractBuilder.ToStream(SampleMembers.FooContract()),
                                                                     ConverterOptions.Empty);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Hash, Is.EqualTo(Expected));
    }

    [Test]
    public void TestVersionOverridden()
    {
        const string Version = "2.0.0";

        ConverterOptions Options = new() { Version = Version };

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(), SampleMembers.FooType);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Version, Is.EqualTo(Version));
    }

    [Test]
    public void TestVersionKept()
    {
        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Version, Is.EqualTo(ContractBuilder.AssemblyVersion));
    }

    [Test]
    public void TestUndocumentedNamespaceRemoved()
    {
        NamespaceContract Documented = ContractBuilder.Namespace("NsA", ContractBuilder.Type("NsA.Foo"));
        NamespaceContract Undocumented = ContractBuilder.Namespace("NsB", ContractBuilder.Type("NsB.Bar"));
        AssemblyContract Contract = ContractBuilder.Assembly(Documented, Undocumented);

        using TestConversion Conversion = TestConversion.Create(Contract, TypeMember("NsA.Foo"));
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo([Documented]));
    }

    [Test]
    public void TestMethodsOfUndocumentedNamespaceRemoved()
    {
        NamespaceContract Documented = ContractBuilder.Namespace("NsA", ContractBuilder.Type("NsA.Foo"));
        NamespaceContract Undocumented = ContractBuilder.Namespace("NsB", ContractBuilder.Type("NsB.Bar", ContractBuilder.Method("Run")));
        AssemblyContract Contract = ContractBuilder.Assembly(Documented, Undocumented);

        using TestConversion Conversion = TestConversion.Create(Contract, TypeMember("NsA.Foo"));
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo([Documented]));
    }

    [Test]
    public void TestMethodsOfUndocumentedTypeRemoved()
    {
        TypeContract Documented = ContractBuilder.Type(SampleMembers.TypeFullName);
        TypeContract Undocumented = ContractBuilder.Type("Ns.Old", ContractBuilder.Method("Run"));
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Documented, Undocumented));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Documented));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestExistingEmptyNamespaceKept()
    {
        NamespaceContract Documented = ContractBuilder.Namespace(SampleMembers.Namespace, ContractBuilder.Type(SampleMembers.TypeFullName));
        NamespaceContract Empty = ContractBuilder.Namespace("Empty");
        AssemblyContract Contract = ContractBuilder.Assembly(Documented, Empty);

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [Test]
    public void TestNewNamespaceAddedLast()
    {
        NamespaceContract Existing = ContractBuilder.Namespace(SampleMembers.Namespace, ContractBuilder.Type(SampleMembers.TypeFullName));
        string NewMethod = MethodMember($"New.Baz.{SampleMembers.MethodSignature}", Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        NamespaceContract Added = ContractBuilder.Namespace("New", ContractBuilder.Type("New.Baz", SampleMembers.BarContract));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(Existing), SampleMembers.FooType, TypeMember("New.Baz"), NewMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo([Existing, Added]));
    }

    [Test]
    public void TestNewTypeAddedLast()
    {
        TypeContract Existing = ContractBuilder.Type(SampleMembers.TypeFullName);
        string NewMethod = MethodMember($"Ns.Baz.{SampleMembers.MethodSignature}", Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        TypeContract Added = ContractBuilder.Type("Ns.Baz", SampleMembers.BarContract);
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Existing));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Existing, Added));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, TypeMember("Ns.Baz"), NewMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestMethodReplacedInPlaceAndAddedLast()
    {
        MethodContract Second = ContractBuilder.Method("Second(System.String)", ContractBuilder.Precondition("old", nameof(ArgumentNullException), SampleMembers.NullDescription));
        MethodContract SecondUpdated = ContractBuilder.Method("Second(System.String)", SampleMembers.NullPrecondition);
        MethodContract First = ContractBuilder.Method("First(System.String)", SampleMembers.NullPrecondition);
        AssemblyContract Expected = SampleMembers.FooContract(SecondUpdated, First);

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Second),
                                                                SampleMembers.FooType,
                                                                MethodMember("Ns.Foo.First(System.String)", Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription)),
                                                                MethodMember("Ns.Foo.Second(System.String)", Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription)));
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestTypeWithoutConvertedMethodNotAdded()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public void TestDisplayAlteredMethods()
    {
        ConverterOptions Options = new() { DisplayAlteredMethods = true };

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
    }

    [Test]
    public void TestDisplayAlteredGenericMethod()
    {
        const string TypeFullName = "Ns.Foo`1";
        const string MethodFullName = "Ns.Foo`1.Bar``1(`0,``0)";
        const string Description = """<paramref name="first" /> is null.""";

        ConverterOptions Options = new() { DisplayAlteredMethods = true };
        string Method = MethodMember(MethodFullName, Param("first"), Param("second"), ExceptionTag(ArgumentNullCref, Description));

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), TypeMember(TypeFullName), Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{MethodFullName}."]));
    }

    [Test]
    public void TestDisplayAlteredInheritedMethod()
    {
        ConverterOptions Options = new() { DisplayAlteredMethods = true };
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag("M:Ns.IBase.Bar(System.String)"));

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
    }

    [Test]
    public void TestNoDisplayWhenUnchanged()
    {
        ConverterOptions Options = new() { DisplayAlteredMethods = true };

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(SampleMembers.BarContract), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public void TestNoDisplayWhenInheritDocUnchanged()
    {
        const string BaseCref = "M:Ns.IBase.Bar(System.String)";

        ConverterOptions Options = new() { DisplayAlteredMethods = true };
        MethodContract Inherited = ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, new FullMethodName("Ns", "IBase", SampleMembers.MethodSignature));
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(BaseCref));

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(Inherited), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public void TestDisplayWhenGeneratedConditionRemoved()
    {
        ConverterOptions Options = new() { DisplayAlteredMethods = true };

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(SampleMembers.BarContract), SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
    }

    [Test]
    public void TestNoDisplayWhenManualConditionKept()
    {
        ConverterOptions Options = new() { DisplayAlteredMethods = true };
        Precondition HandMade = ContractBuilder.ManualPrecondition("text.Length > 0", nameof(ArgumentException), "Hand made.");
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, HandMade));

        using TestConversion Conversion = TestConversion.Create(Options, Contract, SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public void TestDisplayWhenExactCopyAdopted()
    {
        ConverterOptions Options = new() { DisplayAlteredMethods = true };
        Precondition Copy = ContractBuilder.ManualPrecondition(SampleMembers.NullCondition, nameof(ArgumentNullException), SampleMembers.NullDescription);
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, Copy));

        using TestConversion Conversion = TestConversion.Create(Options, Contract, SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
    }

    [Test]
    public void TestNoDisplayOnSecondConversion()
    {
        ConverterOptions Options = new() { DisplayAlteredMethods = true };

        using TestConversion First = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        Assert.That(First.Convert(), Is.True);

        using TestConversion Second = TestConversion.Create(Options, First.ReadOutput(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Second.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(First.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
        Assert.That(IsSuccess, Is.True);
        Assert.That(Second.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public void TestNoDisplayWhenNotAdded()
    {
        ConverterOptions Options = new() { DisplayAlteredMethods = true };

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public void TestNoDisplayByDefault()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public void TestOutputPosition()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Converter.CodeContractOutputStream.Position, Is.Zero);
        Assert.That(Conversion.Converter.CodeContractOutputStream.Length, Is.Positive);
    }
}
