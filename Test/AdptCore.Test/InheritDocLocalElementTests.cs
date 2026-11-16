namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;
using static CSharpV.Adpt.Core.Test.SampleExtensions;

[TestFixture]
internal sealed class InheritDocLocalElementTests
{
    private const string BaseCref = "M:Ns.IBase.Bar(System.String)";
    private const string EmptyInheritDocTag = "<inheritdoc/>";
    private const string ThrowDescription = "The object is closed.";
    private const string ReceiverPositiveDescription = """<paramref name="s" /> is negative or zero.""";

    [Test]
    public async Task TestEmptyInheritDocWithExceptions()
    {
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     EmptyInheritDocTag,
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription),
                                     ExceptionTag(InvalidOperationCref, ThrowDescription));
        MemberContract Local = ContractBuilder.Contract(SampleMembers.NullPrecondition) with { ThrowBehavior = ThrowBehavior.MayThrow };
        MethodContract Expected = new(SampleMembers.MethodSignature, FullMemberName.Empty, Local);

        MethodContract Bar = await ConvertBarAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestInheritDocWithDeclaredConditions()
    {
        const string PreCondition = "text.Length > 0";
        const string PreDescription = "The text is not empty.";
        const string PostCondition = "Result is not null";
        const string PostDescription = "The result is set.";

        string Method = MethodMember(SampleMembers.MethodFullName,
                                     InheritDocTag(BaseCref),
                                     PreconditionTag(ArgumentCref, PreCondition, PreDescription),
                                     PostconditionTag(PostCondition, PostDescription));
        MemberContract Local = ContractBuilder.Contract(ContractBuilder.DeclaredPrecondition(PreCondition, nameof(ArgumentException), PreDescription)) with
        {
            Postconditions = [ContractBuilder.DeclaredPostcondition(PostCondition, PostDescription)],
        };
        MethodContract Expected = new(SampleMembers.MethodSignature, BaseName, Local);

        MethodContract Bar = await ConvertBarAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestInheritDocWithParamOnly()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(BaseCref), Param(SampleMembers.ParamName));
        MethodContract Expected = ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, BaseName);

        MethodContract Bar = await ConvertBarAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestInheritDocWithParamOfAnotherName()
    {
        const string Description = """<paramref name="other" /> is null.""";

        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(BaseCref), Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, Description));
        MemberContract Local = ContractBuilder.Contract(ContractBuilder.Precondition("other is not null", nameof(ArgumentNullException), Description));
        MethodContract Expected = new(SampleMembers.MethodSignature, BaseName, Local);

        MethodContract Bar = await ConvertBarAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestInheritDocParamrefKeyword()
    {
        const string Description = """<paramref name="class" /> is null.""";

        string Method = MethodMember(SampleMembers.MethodFullName, EmptyInheritDocTag, ExceptionTag(ArgumentNullCref, Description));
        MemberContract Local = ContractBuilder.Contract(ContractBuilder.Precondition("@class is not null", nameof(ArgumentNullException), Description));
        MethodContract Expected = new(SampleMembers.MethodSignature, FullMemberName.Empty, Local);

        MethodContract Bar = await ConvertBarAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestInheritDocParamrefValue()
    {
        const string Description = """<paramref name="value" /> is null.""";

        string Method = MethodMember(SampleMembers.MethodFullName, EmptyInheritDocTag, ExceptionTag(ArgumentNullCref, Description));
        MemberContract Local = ContractBuilder.Contract(ContractBuilder.Precondition("value is not null", nameof(ArgumentNullException), Description));
        MethodContract Expected = new(SampleMembers.MethodSignature, FullMemberName.Empty, Local);

        MethodContract Bar = await ConvertBarAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestInheritDocParamrefNotIdentifier()
    {
        const string Description = """<paramref name="1text" /> is null.""";

        string Method = MethodMember(SampleMembers.MethodFullName, EmptyInheritDocTag, ExceptionTag(ArgumentNullCref, Description));
        MethodContract Expected = ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, FullMemberName.Empty);

        MethodContract Bar = await ConvertBarAsync(ContractBuilder.Assembly(), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestExplicitParamrefNotTrusted()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestInheritDocMayThrowReset()
    {
        MethodContract Existing = new(SampleMembers.MethodSignature, BaseName, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.MayThrow });
        string Method = MethodMember(SampleMembers.MethodFullName, InheritDocTag(BaseCref));
        MethodContract Expected = ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, BaseName);

        MethodContract Bar = await ConvertBarAsync(SampleMembers.FooContract(Existing), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestExplicitMayThrowReset()
    {
        MethodContract Existing = ContractBuilder.Method(SampleMembers.MethodSignature, ContractBuilder.Contract() with { ThrowBehavior = ThrowBehavior.MayThrow });
        string Method = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName));
        MethodContract Expected = ContractBuilder.Method(SampleMembers.MethodSignature);

        MethodContract Bar = await ConvertBarAsync(SampleMembers.FooContract(Existing), Method).ConfigureAwait(false);

        Assert.That(Bar, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestInheritDocWithLocalElementAltersMethod()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };
        AssemblyContract Existing = SampleMembers.FooContract(ContractBuilder.InheritedMethod(SampleMembers.MethodSignature, FullMemberName.Empty));
        string Method = MethodMember(SampleMembers.MethodFullName, EmptyInheritDocTag, NoThrowTag);

        using TestConversion Conversion = TestConversion.Create(Options, Existing, SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
    }

    [Test]
    public async Task TestSkeletonInheritDocWithReceiverParamref()
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName, InheritDocTag(BaseCref), ExceptionTag(ArgumentOutOfRangeCref, ReceiverPositiveDescription));
        MethodContract Expected = ContractBuilder.InheritedMethod(RepeatSignature, BaseName);

        MethodContract Repeat = await ConvertRepeatAsync(Skeleton).ConfigureAwait(false);

        Assert.That(Repeat, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestSkeletonInheritDocWithReceiverNamedByParam()
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName, InheritDocTag(BaseCref), Param(ReceiverName), ExceptionTag(ArgumentOutOfRangeCref, ReceiverPositiveDescription));
        MemberContract Local = ContractBuilder.Contract(ContractBuilder.Precondition("s > 0", nameof(ArgumentOutOfRangeException), ReceiverPositiveDescription));
        MethodContract Expected = new(RepeatSignature, BaseName, Local);

        MethodContract Repeat = await ConvertRepeatAsync(Skeleton).ConfigureAwait(false);

        Assert.That(Repeat, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestSkeletonInheritDocWithParameterParamref()
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName,
                                         InheritDocTag(BaseCref),
                                         ExceptionTag(ArgumentNullCref, ReceiverNullDescription),
                                         ExceptionTag(ArgumentOutOfRangeCref, CountDescription));
        MethodContract Expected = new(RepeatSignature, BaseName, ContractBuilder.Contract(ReceiverNullPrecondition, CountPrecondition));

        MethodContract Repeat = await ConvertRepeatAsync(Skeleton).ConfigureAwait(false);

        Assert.That(Repeat, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestImplementationWithLocalElement()
    {
        string Implementation = MethodMember($"{TypeFullName}.{RepeatSignature}", InheritDocTag($"M:{Escape(RepeatSkeletonName)}"), NoThrowTag);

        IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), EType, Implementation, ReceiverMarker, RepeatSkeleton).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"<inheritdoc> cref 'M:{RepeatSkeletonName}' mixed with <param>, <exception>, <precondition>, <postcondition> or <nothrow> elements in '{RepeatFullName}'."]));
    }

    [Test]
    public async Task TestInvalidImplementationCrefWithLocalElement()
    {
        const string Cref = $"M:{TypeFullName}.{Grouping}.";

        string Implementation = MethodMember($"{TypeFullName}.{RepeatSignature}", InheritDocTag(Escape(Cref)), NoThrowTag);

        IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), EType, Implementation).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"Invalid <inheritdoc> cref '{Cref}' in '{RepeatFullName}'."]));
    }

    [Test]
    public async Task TestSkeletonNonMethodInheritDocWithLocalElement()
    {
        const string Cref = $"P:{TypeFullName}.Text";

        string Skeleton = SkeletonMember(RepeatSkeletonName, InheritDocTag(Cref), Param(CountName));

        IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, Skeleton).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"<inheritdoc> cref '{Cref}' mixed with <param>, <exception>, <precondition>, <postcondition> or <nothrow> elements in '{RepeatSkeletonName}'."]));
    }

    private static FullMemberName BaseName => new("Ns", "IBase", SampleMembers.MethodSignature);

    private static async Task<MethodContract> ConvertBarAsync(AssemblyContract existing, string method)
    {
        using TestConversion Conversion = TestConversion.Create(existing, SampleMembers.FooType, method);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0];
    }

    private static async Task<MethodContract> ConvertRepeatAsync(string skeleton)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, skeleton);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0];
    }

    private static async Task<IReadOnlyList<string>> ConvertWithErrorsAsync(AssemblyContract existing, params IEnumerable<string> members)
    {
        using TestConversion Conversion = TestConversion.Create(existing, members);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);

        return Conversion.Recorder.ErrorList;
    }
}
