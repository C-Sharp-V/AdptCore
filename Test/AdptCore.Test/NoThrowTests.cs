namespace CSharpV.Adpt.Core.Test;

using System;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;
using static CSharpV.Adpt.Core.Test.SampleExtensions;

[TestFixture]
internal sealed class NoThrowTests
{
    private const string Condition = "text is not null";
    private const string Description = "The text is required.";

    [TestCase(NoThrowTag)]
    [TestCase("<nothrow></nothrow>")]
    [TestCase("<nothrow>   </nothrow>")]
    public async Task TestNoThrowCreatesContract(string noThrow)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, noThrow);
        MethodContract Expected = ContractBuilder.Method(SampleMembers.MethodSignature, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.NoThrow });

        MethodContract Bar = await ConvertBarAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestNoThrowWithConditions()
    {
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     Param(SampleMembers.ParamName),
                                     PreconditionTag(ArgumentNullCref, Condition, Description),
                                     NoThrowTag,
                                     PostconditionTag(Condition, Description));

        MethodContract Bar = await ConvertBarAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Contract.ThrowBehavior, Is.EqualTo(ThrowBehavior.NoThrow));
        Assert.That(Bar.Contract.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentNullException), Description)]));
        Assert.That(Bar.Contract.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [TestCase("""<nothrow cref="T:System.Exception"/>""")]
    [TestCase("""<nothrow xmlns:a="urn:a"/>""")]
    [TestCase("<nothrow>The method does not throw.</nothrow>")]
    [TestCase("""<nothrow><see langword="null"/></nothrow>""")]
    public async Task TestInvalidNoThrow(string noThrow)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, noThrow);

        string[] ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"Invalid <nothrow> element in '{SampleMembers.MethodFullName}'."]));
    }

    [Test]
    public async Task TestDuplicateNoThrow()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, NoThrowTag, NoThrowTag);

        string[] ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"More than one <nothrow> element in '{SampleMembers.MethodFullName}'."]));
    }

    [TestCase(ArgumentNullCref, SampleMembers.NullDescription)]
    [TestCase(ArgumentCref, "")]
    [TestCase(InvalidOperationCref, Description)]
    [TestCase("!:IOException", Description)]
    public async Task TestNoThrowMixedWithException(string cref, string description)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName), ExceptionTag(cref, description), NoThrowTag);

        string[] ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"<nothrow> mixed with <exception> elements in '{SampleMembers.MethodFullName}'."]));
    }

    [Test]
    public async Task TestNoThrowWithInheritDoc()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, NoThrowTag, "<inheritdoc/>");
        MethodContract Expected = ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, FullMemberName.Empty) with { Contract = ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.NoThrow } };

        MethodContract Bar = await ConvertBarAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestNoThrowOfTypeIgnored()
    {
        const string Type = $"""<member name="T:{SampleMembers.TypeFullName}"><nothrow/><nothrow cref="invalid"/></member>""";

        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), Type, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestNoThrowSetInExistingContract()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, NoThrowTag);
        AssemblyContract Existing = SampleMembers.FooContract(SampleMembers.BarContract);
        MethodContract Expected = ContractBuilder.Method(SampleMembers.MethodSignature, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.NoThrow });

        MethodContract Bar = await ConvertBarAsync(Existing, Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestNoThrowWithExistingExceptions()
    {
        MethodContract Method = ContractBuilder.Method(SampleMembers.MethodSignature, ContractBuilder.Contract() with { Exceptions = [new FullTypeName("System.IO", "IOException")] });
        string Documented = MethodMember(SampleMembers.MethodFullName, NoThrowTag);

        string[] ErrorList = await ConvertWithErrorsAsync(SampleMembers.FooContract(Method), Documented).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"<nothrow> element in '{SampleMembers.MethodFullName}' contradicts the exceptions of its method contract."]));
    }

    [Test]
    public async Task TestExistingNoThrowKeptWithoutElement()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName), PreconditionTag(ArgumentNullCref, Condition, Description));
        MethodContract Existing = ContractBuilder.Method(SampleMembers.MethodSignature, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.NoThrow });

        MethodContract Bar = await ConvertBarAsync(SampleMembers.FooContract(Existing), Method).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Contract.ThrowBehavior, Is.EqualTo(ThrowBehavior.NoThrow));
        Assert.That(Bar.Contract.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentNullException), Description)]));
    }

    [Test]
    public async Task TestExistingNoThrowKeptWithoutDocumentedContent()
    {
        string Method = MethodMember(SampleMembers.MethodFullName);
        MethodContract Existing = ContractBuilder.Method(SampleMembers.MethodSignature, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.NoThrow });

        MethodContract Bar = await ConvertBarAsync(SampleMembers.FooContract(Existing), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Existing));
    }

    [TestCase(ArgumentNullCref, SampleMembers.NullDescription)]
    [TestCase(ArgumentOutOfRangeCref, Description)]
    [TestCase(ArgumentCref, "")]
    public async Task TestExistingNoThrowKeptWithArgumentException(string cref, string description)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName), ExceptionTag(cref, description));
        MethodContract Existing = ContractBuilder.Method(SampleMembers.MethodSignature, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.NoThrow });

        MethodContract Bar = await ConvertBarAsync(SampleMembers.FooContract(Existing), Method).ConfigureAwait(false);

        Assert.That(Bar.Contract.ThrowBehavior, Is.EqualTo(ThrowBehavior.NoThrow));
    }

    [TestCase(InvalidOperationCref, Description)]
    [TestCase(InvalidOperationCref, "")]
    [TestCase("T:Ns.ArgumentException", Description)]
    [TestCase("!:ArgumentNullException", Description)]
    public async Task TestExistingNoThrowReplacedByException(string cref, string description)
    {
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     Param(SampleMembers.ParamName),
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription),
                                     ExceptionTag(cref, description));
        MethodContract Existing = ContractBuilder.Method(SampleMembers.MethodSignature, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.NoThrow });
        MethodContract Expected = ThrowingBarContract;

        MethodContract Bar = await ConvertBarAsync(SampleMembers.FooContract(Existing), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestExistingNoThrowReplacedBySeveralExceptions()
    {
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     Param(SampleMembers.ParamName),
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription),
                                     ExceptionTag(InvalidOperationCref, Description),
                                     ExceptionTag("T:Ns.ArgumentException", Description));
        MethodContract Existing = ContractBuilder.Method(SampleMembers.MethodSignature, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.NoThrow });
        MethodContract Expected = ThrowingBarContract;

        MethodContract Bar = await ConvertBarAsync(SampleMembers.FooContract(Existing), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestThrowingExceptionCreatesNoContract()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, ExceptionTag(InvalidOperationCref, Description));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestExistingNoThrowKeptWithInheritDoc()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, "<inheritdoc/>");
        MethodContract Existing = ContractBuilder.Method(SampleMembers.MethodSignature, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.NoThrow });
        MethodContract Expected = Existing with { InheritDoc = FullMemberName.Empty };

        MethodContract Bar = await ConvertBarAsync(SampleMembers.FooContract(Existing), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestNoThrowAltersMethod()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, PreconditionTag(ArgumentNullCref, Condition, Description), NoThrowTag);

        string[] InformationList = await ConvertWithDisplayAsync(DeclaredBarContract, Method).ConfigureAwait(false);

        Assert.That(InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
    }

    [Test]
    public async Task TestKeptNoThrowDoesNotAlterMethod()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, PreconditionTag(ArgumentNullCref, Condition, Description));

        string[] InformationList = await ConvertWithDisplayAsync(DeclaredBarContract with { Contract = DeclaredBarContract.Contract with { ThrowBehavior = ThrowBehavior.NoThrow } }, Method).ConfigureAwait(false);

        Assert.That(InformationList, Is.Empty);
    }

    [Test]
    public async Task TestSkeletonNoThrow()
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName, Param(CountName), NoThrowTag);
        MethodContract Expected = ContractBuilder.Method(RepeatSignature, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.NoThrow });
        AssemblyContract ExpectedContract = EContract(Expected);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(ExpectedContract.Namespaces));
    }

    [Test]
    public async Task TestSkeletonDeclaredToThrow()
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName, Param(CountName), ExceptionTag(InvalidOperationCref, Description));
        MethodContract Existing = ContractBuilder.Method(RepeatSignature, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.NoThrow });
        AssemblyContract ExpectedContract = EContract(ContractBuilder.Method(RepeatSignature, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.MayThrow }));

        using TestConversion Conversion = TestConversion.Create(EContract(Existing), EType, RepeatImplementation, ReceiverMarker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(ExpectedContract.Namespaces));
    }

    [Test]
    public async Task TestSkeletonNoThrowWithExistingExceptions()
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName, Param(CountName), NoThrowTag);
        MethodContract Existing = ContractBuilder.Method(RepeatSignature, ContractBuilder.Contract() with { Exceptions = [new FullTypeName("System.IO", "IOException")] });

        string[] ErrorList = await ConvertWithErrorsAsync(EContract(Existing), EType, RepeatImplementation, ReceiverMarker, Skeleton).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"<nothrow> element in '{RepeatFullName}' contradicts the exceptions of its method contract."]));
    }

    [Test]
    public async Task TestNoThrowOfMarkerIgnored()
    {
        string Marker = MarkerMember(MarkerFullName, Param(ReceiverName), NoThrowTag, NoThrowTag);
        AssemblyContract Expected = EContract(RepeatContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, Marker, RepeatSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    private static async Task<MethodContract> ConvertBarAsync(AssemblyContract existing, string method)
    {
        using TestConversion Conversion = TestConversion.Create(existing, SampleMembers.FooType, method);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0];
    }

    private static MethodContract DeclaredBarContract
        => ContractBuilder.Method(SampleMembers.MethodSignature, ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentNullException), Description));

    private static MethodContract ThrowingBarContract
        => ContractBuilder.Method(SampleMembers.MethodSignature, ContractBuilder.Contract(SampleMembers.NullPrecondition) with { ThrowBehavior = ThrowBehavior.MayThrow });

    private static async Task<string[]> ConvertWithDisplayAsync(MethodContract existing, string method)
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(existing), SampleMembers.FooType, method);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return [.. Conversion.Recorder.InformationList];
    }

    private static Task<string[]> ConvertWithErrorsAsync(AssemblyContract existing, string method)
        => ConvertWithErrorsAsync(existing, SampleMembers.FooType, method);

    private static async Task<string[]> ConvertWithErrorsAsync(AssemblyContract existing, params string[] members)
    {
        using TestConversion Conversion = TestConversion.Create(existing, members);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);

        return [.. Conversion.Recorder.ErrorList];
    }
}
