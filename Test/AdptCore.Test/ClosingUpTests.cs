namespace CSharpV.Adpt.Core.Test;

using System;
using System.Buffers.Text;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class ClosingUpTests
{
    [Test]
    public async Task TestHash()
    {
        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        string Expected = Base64Url.EncodeToString(SHA256.HashData(Conversion.DocumentationStream.ToArray()));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Hash, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestHashFromCurrentPosition()
    {
        byte[] Prefix = [0xFF, 0xFE, 0x00];
        byte[] Documentation = Encoding.UTF8.GetBytes(Build(SampleMembers.FooType, SampleMembers.BarMethod));
        string Expected = Base64Url.EncodeToString(SHA256.HashData(Documentation));
        MemoryStream DocumentationStream = new([.. Prefix, .. Documentation]);

        using TestConversion Conversion = TestConversion.FromStreams(DocumentationStream, ContractBuilder.ToStream(SampleMembers.FooContract()), ConverterOptions.Empty);
        DocumentationStream.Position = Prefix.Length;
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Hash, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestHashIncludesTrailingBytes()
    {
        string Document = $"{Build(SampleMembers.FooType, SampleMembers.BarMethod)}\r\n\r\n    \r\n";

        using TestConversion Conversion = TestConversion.FromDocument(Document, SampleMembers.FooContract());
        string Expected = Base64Url.EncodeToString(SHA256.HashData(Conversion.DocumentationStream.ToArray()));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Hash, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestHashOfChunkedStream()
    {
        byte[] Documentation = Encoding.UTF8.GetBytes(Build(SampleMembers.FooType, SampleMembers.BarMethod));
        string Expected = Base64Url.EncodeToString(SHA256.HashData(Documentation));

        using TestConversion Conversion = TestConversion.FromStreams(new ChunkedStream(Documentation, chunkSize: 7),
                                                                     ContractBuilder.ToStream(SampleMembers.FooContract()),
                                                                     ConverterOptions.Empty);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Hash, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestVersionOverridden()
    {
        const string Version = "2.0.0";

        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, Version = Version };

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(), SampleMembers.FooType);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Version, Is.EqualTo(Version));
    }

    [Test]
    public async Task TestVersionKept()
    {
        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Version, Is.EqualTo(ContractBuilder.AssemblyVersion));
    }

    [Test]
    public async Task TestUndocumentedNamespaceRemoved()
    {
        NamespaceContract Documented = ContractBuilder.Namespace("NsA", ContractBuilder.Type("NsA.Foo"));
        NamespaceContract Undocumented = ContractBuilder.Namespace("NsB", ContractBuilder.Type("NsB.Bar"));
        AssemblyContract Contract = ContractBuilder.Assembly(Documented, Undocumented);

        using TestConversion Conversion = TestConversion.Create(Contract, TypeMember("NsA.Foo"));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo([Documented]));
    }

    [Test]
    public async Task TestMethodsOfUndocumentedNamespaceRemoved()
    {
        NamespaceContract Documented = ContractBuilder.Namespace("NsA", ContractBuilder.Type("NsA.Foo"));
        NamespaceContract Undocumented = ContractBuilder.Namespace("NsB", ContractBuilder.Type("NsB.Bar", ContractBuilder.Method("Run")));
        AssemblyContract Contract = ContractBuilder.Assembly(Documented, Undocumented);

        using TestConversion Conversion = TestConversion.Create(Contract, TypeMember("NsA.Foo"));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo([Documented]));
    }

    [Test]
    public async Task TestMethodsOfUndocumentedTypeRemoved()
    {
        TypeContract Documented = ContractBuilder.Type(SampleMembers.TypeFullName);
        TypeContract Undocumented = ContractBuilder.Type("Ns.Old", ContractBuilder.Method("Run"));
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Documented, Undocumented));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Documented));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestExistingEmptyNamespaceKept()
    {
        NamespaceContract Documented = ContractBuilder.Namespace(SampleMembers.Namespace, ContractBuilder.Type(SampleMembers.TypeFullName));
        NamespaceContract Empty = ContractBuilder.Namespace("Empty");
        AssemblyContract Contract = ContractBuilder.Assembly(Documented, Empty);

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [Test]
    public async Task TestNewNamespaceAddedLast()
    {
        NamespaceContract Existing = ContractBuilder.Namespace(SampleMembers.Namespace, ContractBuilder.Type(SampleMembers.TypeFullName));
        string NewMethod = MethodMember($"New.Baz.{SampleMembers.MethodSignature}", Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        NamespaceContract Added = ContractBuilder.Namespace("New", ContractBuilder.Type("New.Baz", SampleMembers.BarContract));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(Existing), SampleMembers.FooType, TypeMember("New.Baz"), NewMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo([Existing, Added]));
    }

    [Test]
    public async Task TestNewTypeAddedLast()
    {
        TypeContract Existing = ContractBuilder.Type(SampleMembers.TypeFullName);
        string NewMethod = MethodMember($"Ns.Baz.{SampleMembers.MethodSignature}", Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        TypeContract Added = ContractBuilder.Type("Ns.Baz", SampleMembers.BarContract);
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Existing));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace, Existing, Added));

        using TestConversion Conversion = TestConversion.Create(Contract, SampleMembers.FooType, TypeMember("Ns.Baz"), NewMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMethodReplacedInPlaceAndAddedLast()
    {
        MethodContract Second = ContractBuilder.Method("Second(System.String)", ContractBuilder.Precondition("old", nameof(ArgumentNullException), SampleMembers.NullDescription));
        MethodContract SecondUpdated = ContractBuilder.Method("Second(System.String)", SampleMembers.NullPrecondition);
        MethodContract First = ContractBuilder.Method("First(System.String)", SampleMembers.NullPrecondition);
        AssemblyContract Expected = SampleMembers.FooContract(SecondUpdated, First);

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(Second),
                                                                SampleMembers.FooType,
                                                                MethodMember("Ns.Foo.First(System.String)", Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription)),
                                                                MethodMember("Ns.Foo.Second(System.String)", Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription)));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestTypeWithoutConvertedMethodNotAdded()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestDisplayAlteredContracts()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
    }

    [Test]
    public async Task TestDisplayAlteredGenericMethod()
    {
        const string TypeFullName = "Ns.Foo`1";
        const string MethodFullName = "Ns.Foo`1.Bar``1(`0,``0)";
        const string Description = """<paramref name="first" /> is null.""";

        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };
        string Method = MethodMember(MethodFullName, Param("first"), Param("second"), ExceptionTag(ArgumentNullCref, Description));

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), TypeMember(TypeFullName), Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{MethodFullName}."]));
    }

    [Test]
    public async Task TestDisplayAlteredInheritedMethod()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag("M:Ns.IBase.Bar(System.String)"));

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
    }

    [Test]
    public async Task TestNoDisplayWhenUnchanged()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(SampleMembers.BarContract), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public async Task TestNoDisplayWhenInheritDocUnchanged()
    {
        const string BaseCref = "M:Ns.IBase.Bar(System.String)";

        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };
        MethodContract Inherited = ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, new FullMemberName("Ns", "IBase", SampleMembers.MethodSignature));
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(BaseCref));

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(Inherited), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public async Task TestDisplayWhenGeneratedConditionRemoved()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(SampleMembers.BarContract), SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
    }

    [Test]
    public async Task TestNoDisplayWhenManualConditionKept()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };
        Precondition HandMade = ContractBuilder.ManualPrecondition("text.Length > 0", nameof(ArgumentException), "Hand made.");
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, HandMade));

        using TestConversion Conversion = TestConversion.Create(Options, Contract, SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public async Task TestDisplayWhenExactCopyAdopted()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };
        Precondition Copy = ContractBuilder.ManualPrecondition(SampleMembers.NullCondition, nameof(ArgumentNullException), SampleMembers.NullDescription);
        AssemblyContract Contract = SampleMembers.FooContract(ContractBuilder.Method(SampleMembers.MethodSignature, Copy));

        using TestConversion Conversion = TestConversion.Create(Options, Contract, SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
    }

    [Test]
    public async Task TestNoDisplayOnSecondConversion()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };

        using TestConversion First = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        Assert.That(await First.ConvertAsync().ConfigureAwait(false), Is.True);

        using TestConversion Second = TestConversion.Create(Options, First.ReadOutput(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Second.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(First.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
        Assert.That(IsSuccess, Is.True);
        Assert.That(Second.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public async Task TestNoDisplayWhenNotAdded()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarUnknownMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public async Task TestNoDisplayByDefault()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.Empty);
    }

    [Test]
    public async Task TestOutputPosition()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Converter.CodeContractOutputStream.Position, Is.Zero);
        Assert.That(Conversion.Converter.CodeContractOutputStream.Length, Is.Positive);
    }
}
