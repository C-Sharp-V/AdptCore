namespace CSharpV.Adpt.Core.Test;

using System;
using System.Linq;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;
using static CSharpV.Adpt.Core.Test.SampleExtensions;

[TestFixture]
internal sealed class ExtensionBlockTests
{
    private const string OtherGrouping = "<G>$CD34";
    private const string OtherMarker = "<M>$M2";
    private const string GenericGrouping = "<G>$EF56`1";

    [Test]
    public async Task TestInstanceMember()
    {
        AssemblyContract Expected = EContract(RepeatContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, RepeatSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestStaticMember()
    {
        const string Signature = "Make(System.String)";
        const string SkeletonName = $"{TypeFullName}.{Grouping}.Make(System.String)";
        const string Description = """<paramref name="value" /> is null.""";

        string Skeleton = SkeletonMember(SkeletonName, Param("value"), ExceptionTag(ArgumentNullCref, Description));
        Precondition NotNull = ContractBuilder.Precondition("value is not null", nameof(ArgumentNullException), Description);
        AssemblyContract Expected = EContract(ContractBuilder.Method(Signature, NotNull));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, ImplementationMember(Signature, SkeletonName), ReceiverMarker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestStaticMemberHasNoReceiver()
    {
        const string Signature = "Make(System.String)";
        const string SkeletonName = $"{TypeFullName}.{Grouping}.Make(System.String)";

        string Skeleton = SkeletonMember(SkeletonName, Param("value"), ExceptionTag(ArgumentNullCref, ReceiverNullDescription));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, ImplementationMember(Signature, SkeletonName), ReceiverMarker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{ReceiverNullDescription}' found 1 time(s)."]));
    }

    [Test]
    public async Task TestReceiverPattern()
    {
        string[] Expected =
        [
            """Pattern '<paramref name="|R|"/> is null.' found 1 time(s).""",
            """Pattern '<paramref name="|P1|"/> is negative or zero.' found 1 time(s).""",
        ];

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, RepeatSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestReceiverNotNumbered()
    {
        const string Description = """<paramref name="s" /> or <paramref name="count" /> is invalid.""";
        const string Pattern = """<paramref name="|R|"/> or <paramref name="|P1|"/> is invalid.""";

        string Skeleton = SkeletonMember(RepeatSkeletonName, Param(CountName), ExceptionTag(ArgumentOutOfRangeCref, Description));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{Pattern}' found 1 time(s)."]));
    }

    [Test]
    public async Task TestParameterNamedLikeReceiver()
    {
        const string Pattern = """<paramref name="|P1|"/> is negative or zero.""";

        string Marker = MarkerMember(MarkerFullName, Param(CountName));
        string Skeleton = SkeletonMember(RepeatSkeletonName, Param(CountName), ExceptionTag(ArgumentOutOfRangeCref, CountDescription));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, Marker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        Conversion.Recorder.Clear();
        await Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 10).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"Pattern '{Pattern}' found 1 time(s)."]));
    }

    [Test]
    public async Task TestKeywordReceiver()
    {
        const string Description = """<paramref name="class" /> is null.""";

        string Marker = MarkerMember(MarkerFullName, Param("class"));
        string Skeleton = SkeletonMember(RepeatSkeletonName, Param(CountName), ExceptionTag(ArgumentNullCref, Description));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, Marker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Contract.Preconditions.Select(p => p.Condition), Is.EqualTo(["@class is not null"]));
    }

    [Test]
    public async Task TestReceiverPatternWithoutReceiver()
    {
        const string ReceiverPattern = "|R| is wrong.";
        const string ControlPattern = "The text is wrong.";

        PatternList Patterns = SamplePatterns.Create(new PatternFile { Patterns = [SamplePatterns.Entry(ReceiverPattern, "false"), SamplePatterns.Entry(ControlPattern, "true")] });
        ConverterOptions Options = new() { Patterns = Patterns };

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", ReceiverPattern, ControlPattern));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0].Contract.Preconditions.Select(p => p.Condition), Is.EqualTo(["true"]));
    }

    [Test]
    public async Task TestGenericBlock()
    {
        const string Signature = "AddMany``2(System.Collections.Generic.List{``0},``1)";
        const string SkeletonName = $"{TypeFullName}.{GenericGrouping}.AddMany``1(``0)";
        const string ListDescription = """<paramref name="list" /> is null.""";
        const string ItemDescription = """<paramref name="item" /> is null.""";

        string Marker = MarkerMember($"{TypeFullName}.{GenericGrouping}.{OtherMarker}", Param("list"));
        string Skeleton = SkeletonMember(SkeletonName, Param("item"), ExceptionTag(ArgumentNullCref, ListDescription), ExceptionTag(ArgumentNullCref, ItemDescription));
        Precondition ListNotNull = ContractBuilder.Precondition("list is not null", nameof(ArgumentNullException), ListDescription);
        Precondition ItemNotNull = ContractBuilder.Precondition("item is not null", nameof(ArgumentNullException), ItemDescription);
        AssemblyContract Expected = EContract(ContractBuilder.Method(Signature, ListNotNull, ItemNotNull));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, ImplementationMember(Signature, SkeletonName), Marker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestBlockTypeParameter()
    {
        const string Signature = "Find``1(System.Collections.Generic.List{``0},``0)";
        const string SkeletonName = $"{TypeFullName}.{GenericGrouping}.Find(`0)";
        const string Description = """<paramref name="item" /> is null.""";

        string Marker = MarkerMember($"{TypeFullName}.{GenericGrouping}.{OtherMarker}", Param("list"));
        string Skeleton = SkeletonMember(SkeletonName, Param("item"), ExceptionTag(ArgumentNullCref, Description));
        Precondition NotNull = ContractBuilder.Precondition("item is not null", nameof(ArgumentNullException), Description);
        AssemblyContract Expected = EContract(ContractBuilder.Method(Signature, NotNull));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, ImplementationMember(Signature, SkeletonName), Marker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestBlocksSharingGrouping()
    {
        const string FirstSignature = "A(System.String,System.Int32)";
        const string SecondSignature = "B(System.String,System.Int32)";
        const string FirstSkeletonName = $"{TypeFullName}.{Grouping}.A(System.Int32)";
        const string SecondSkeletonName = $"{TypeFullName}.{Grouping}.B(System.Int32)";
        const string SecondDescription = """<paramref name="text" /> is null.""";

        string SecondMarker = MarkerMember($"{TypeFullName}.{Grouping}.{OtherMarker}", Param("text"));
        string FirstSkeleton = SkeletonMember(FirstSkeletonName, Param("x"), ExceptionTag(ArgumentNullCref, ReceiverNullDescription));
        string SecondSkeleton = SkeletonMember(SecondSkeletonName, Param("y"), ExceptionTag(ArgumentNullCref, SecondDescription));
        Precondition SecondNotNull = ContractBuilder.Precondition("text is not null", nameof(ArgumentNullException), SecondDescription);
        AssemblyContract Expected = EContract(ContractBuilder.Method(FirstSignature, ReceiverNullPrecondition), ContractBuilder.Method(SecondSignature, SecondNotNull));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                EType,
                                                                ImplementationMember(FirstSignature, FirstSkeletonName),
                                                                ImplementationMember(SecondSignature, SecondSkeletonName),
                                                                ReceiverMarker,
                                                                FirstSkeleton,
                                                                SecondMarker,
                                                                SecondSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestUndocumentedBlockUsesLastMarker()
    {
        const string FirstSignature = "A(System.String,System.Int32)";
        const string SecondSignature = "B(System.String,System.Int32)";
        const string FirstSkeletonName = $"{TypeFullName}.{Grouping}.A(System.Int32)";
        const string SecondSkeletonName = $"{TypeFullName}.{Grouping}.B(System.Int32)";
        const string OwnReceiverDescription = """<paramref name="t" /> is null.""";
        const string ParameterDescription = """<paramref name="y" /> is null.""";

        string FirstSkeleton = SkeletonMember(FirstSkeletonName, Param("x"), ExceptionTag(ArgumentNullCref, ReceiverNullDescription));
        string SecondSkeleton = SkeletonMember(SecondSkeletonName,
                                               Param("y"),
                                               ExceptionTag(ArgumentNullCref, OwnReceiverDescription),
                                               ExceptionTag(ArgumentNullCref, ParameterDescription));
        Precondition ParameterNotNull = ContractBuilder.Precondition("y is not null", nameof(ArgumentNullException), ParameterDescription);
        AssemblyContract Expected = EContract(ContractBuilder.Method(FirstSignature, ReceiverNullPrecondition), ContractBuilder.Method(SecondSignature, ParameterNotNull));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                EType,
                                                                ImplementationMember(FirstSignature, FirstSkeletonName),
                                                                ImplementationMember(SecondSignature, SecondSkeletonName),
                                                                ReceiverMarker,
                                                                FirstSkeleton,
                                                                SecondSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestReceiverOfOtherGroupingNotUsed()
    {
        const string Signature = "Z(System.String)";
        const string SkeletonName = $"{TypeFullName}.{OtherGrouping}.Z";

        string Skeleton = SkeletonMember(SkeletonName, ExceptionTag(ArgumentNullCref, ReceiverNullDescription));
        AssemblyContract Expected = EContract(RepeatContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                EType,
                                                                RepeatImplementation,
                                                                ImplementationMember(Signature, SkeletonName),
                                                                ReceiverMarker,
                                                                RepeatSkeleton,
                                                                Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMarkerWithoutParam()
    {
        string Marker = MarkerMember(MarkerFullName, "<summary>Block.</summary>");
        AssemblyContract Expected = EContract(ContractBuilder.Method(RepeatSignature, CountPrecondition));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, Marker, RepeatSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMarkerWithoutParamHasNoReceiver()
    {
        string[] WithParam = await ConvertReceiverTextPatternAsync(MarkerMember(MarkerFullName, Param(ReceiverName)), RepeatImplementation, RepeatSkeletonName).ConfigureAwait(false);
        string[] WithoutParam = await ConvertReceiverTextPatternAsync(MarkerMember(MarkerFullName, "<summary>Block.</summary>"), RepeatImplementation, RepeatSkeletonName).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(WithParam, Is.EqualTo(["false"]));
        Assert.That(WithoutParam, Is.Empty);
    }

    [Test]
    public async Task TestStaticMemberIgnoresReceiverPattern()
    {
        string[] Instance = await ConvertReceiverTextPatternAsync(ReceiverMarker, RepeatImplementation, RepeatSkeletonName).ConfigureAwait(false);
        string[] Static = await ConvertReceiverTextPatternAsync(ReceiverMarker, ImplementationMember("Repeat(System.Int32)", RepeatSkeletonName), RepeatSkeletonName).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Instance, Is.EqualTo(["false"]));
        Assert.That(Static, Is.Empty);
    }

    [Test]
    public async Task TestOtherGroupingIgnoresReceiverPattern()
    {
        const string OtherSkeletonName = $"{TypeFullName}.{OtherGrouping}.Repeat(System.Int32)";

        string[] Same = await ConvertReceiverTextPatternAsync(ReceiverMarker, RepeatImplementation, RepeatSkeletonName).ConfigureAwait(false);
        string[] Other = await ConvertReceiverTextPatternAsync(ReceiverMarker, ImplementationMember(RepeatSignature, OtherSkeletonName), OtherSkeletonName).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Same, Is.EqualTo(["false"]));
        Assert.That(Other, Is.Empty);
    }

    [Test]
    public async Task TestOtherChildrenOfMarkerIgnored()
    {
        string Marker = MarkerMember(MarkerFullName, Param(ReceiverName), """<exception cref="invalid"/>""", "<inheritdoc/>", "<inheritdoc/>");
        AssemblyContract Expected = EContract(RepeatContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, Marker, RepeatSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestMarkerKeepsCurrentType()
    {
        string Method = MethodMember($"{TypeFullName}.{SampleMembers.MethodSignature}", Param(SampleMembers.ParamName), ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        AssemblyContract Expected = EContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, ReceiverMarker, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestTypeResetsReceiver()
    {
        const string OtherTypeFullName = "Ns.F";
        const string SkeletonName = $"{OtherTypeFullName}.{Grouping}.A(System.Int32)";
        const string Description = """<paramref name="x" /> is null.""";

        string Implementation = MethodMember($"{OtherTypeFullName}.A(System.String,System.Int32)", InheritDocTag($"M:{Escape(SkeletonName)}"));
        string Skeleton = SkeletonMember(SkeletonName, Param("x"), ExceptionTag(ArgumentNullCref, ReceiverNullDescription), ExceptionTag(ArgumentNullCref, Description));
        Precondition NotNull = ContractBuilder.Precondition("x is not null", nameof(ArgumentNullException), Description);
        TypeContract Type = ContractBuilder.Type(OtherTypeFullName, ContractBuilder.Method("A(System.String,System.Int32)", NotNull));
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace, Type));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, ReceiverMarker, TypeMember(OtherTypeFullName), Implementation, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestAlteredMethodMessage()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, RepeatSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{RepeatFullName}."]));
    }

    [Test]
    public async Task TestStats()
    {
        const string PropertySkeletonName = $"{TypeFullName}.{Grouping}.Len";

        string[] Expected =
        [
            "Number of methods: 1.",
            "Number of properties: 0.",
            "Number of patterns converted: 2.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 1.",
            "Number of methods for which all patterns were converted: 1.",
        ];

        string Accessor = MethodMember($"{TypeFullName}.get_Len(System.String)", InheritDocTag($"P:{Escape(PropertySkeletonName)}"));
        string Property = $"""<member name="P:{Escape(PropertySkeletonName)}"><summary>Property.</summary></member>""";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, Accessor, ReceiverMarker, RepeatSkeleton, Property);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestSkeletonEmptyInheritDoc()
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName, "<inheritdoc/>");
        AssemblyContract Expected = EContract(ContractBuilder.InheritedMethod(RepeatSignature, FullMemberName.Empty));

        using TestConversion Conversion = TestConversion.Create(EContract(RepeatContract), EType, RepeatImplementation, ReceiverMarker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestSkeletonInheritDoc()
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName, InheritDocTag("M:Ns.IBase.Bar(System.String)"));
        AssemblyContract Expected = EContract(ContractBuilder.InheritedMethod(RepeatSignature, new FullMemberName("Ns", "IBase", "Bar(System.String)")));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase($"M:{TypeFullName}.{Grouping}.Other(System.Int32)")]
    [TestCase($"P:{TypeFullName}.{Grouping}.Len")]
    public async Task TestSkeletonInheritsFromExtensionMember(string cref)
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName, InheritDocTag(Escape(cref)));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, Skeleton);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <inheritdoc> cref '{cref}' in '{RepeatSkeletonName}'."]));
    }

    [TestCase($"P:{TypeFullName}.Text")]
    [TestCase($"T:{TypeFullName}")]
    [TestCase($"F:{TypeFullName}.Field")]
    [TestCase($"E:{TypeFullName}.Changed")]
    [TestCase($"P:Ns.Other.{Grouping}.Len")]
    public async Task TestSkeletonInheritsFromNonMethod(string cref)
    {
        Precondition HandMade = ContractBuilder.ManualPrecondition("count < 100", nameof(ArgumentOutOfRangeException), "Hand made.");
        AssemblyContract Contract = EContract(ContractBuilder.Method(RepeatSignature, ReceiverNullPrecondition, HandMade));
        string Skeleton = SkeletonMember(RepeatSkeletonName, InheritDocTag(Escape(cref)));

        using TestConversion Conversion = TestConversion.Create(Contract, EType, RepeatImplementation, ReceiverMarker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [Test]
    public async Task TestSkeletonInheritsFromNonMethodAddsNoContract()
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName, InheritDocTag($"P:{TypeFullName}.Text"));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestSkeletonInheritsFromNonMethodSkipsParameterCount()
    {
        string Implementation = ImplementationMember("Repeat(System.String,System.Int32,System.Int32)", RepeatSkeletonName);
        string Skeleton = SkeletonMember(RepeatSkeletonName, InheritDocTag($"P:{TypeFullName}.Text"));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, Implementation, ReceiverMarker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestSkeletonInheritsFromNonMethodStats()
    {
        string[] Expected =
        [
            "Number of methods: 1.",
            "Number of properties: 0.",
            "Number of patterns converted: 0.",
            "Number of patterns not converted: 0.",
            "Number of methods for which at least one pattern was converted: 0.",
            "Number of methods for which all patterns were converted: 0.",
        ];

        string Skeleton = SkeletonMember(RepeatSkeletonName, InheritDocTag($"P:{TypeFullName}.Text"));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, Skeleton);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.Clear();

        await Conversion.Converter.PrintStatsAsync().ConfigureAwait(false);

        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo(Expected));
    }

    [Test]
    public async Task TestSkeletonInheritsFromNonMethodWithoutImplementation()
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName, InheritDocTag($"P:{TypeFullName}.Text"));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, ReceiverMarker, Skeleton);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"No implementation method for extension member '{RepeatSkeletonName}'."]));
    }

    [Test]
    public async Task TestSkeletonWithInvalidParam()
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName, Param("@count"));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, Skeleton);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <param> name '@count' in '{RepeatSkeletonName}'."]));
    }

    [Test]
    public async Task TestExplicitSkeletonReplacesInheritDoc()
    {
        AssemblyContract Contract = EContract(ContractBuilder.InheritedMethod(RepeatSignature, FullMemberName.Empty));
        AssemblyContract Expected = EContract(RepeatContract);

        using TestConversion Conversion = TestConversion.Create(Contract, EType, RepeatImplementation, ReceiverMarker, RepeatSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestUnconvertedSkeletonRemovesGeneratedConditions()
    {
        Precondition HandMade = ContractBuilder.ManualPrecondition("count < 100", nameof(ArgumentOutOfRangeException), "Hand made.");
        AssemblyContract Contract = EContract(ContractBuilder.Method(RepeatSignature, ReceiverNullPrecondition, CountPrecondition, HandMade));
        AssemblyContract Expected = EContract(ContractBuilder.Method(RepeatSignature, HandMade));
        string Skeleton = SkeletonMember(RepeatSkeletonName, Param(CountName));

        using TestConversion Conversion = TestConversion.Create(Contract, EType, RepeatImplementation, ReceiverMarker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestSkeletonDeclaredConditions()
    {
        const string ReceiverCondition = "s.Length > 0";
        const string ReceiverDescription = "The receiver is not empty.";
        const string ResultCondition = "Result.Length == s.Length * count";
        const string ResultDescription = "The result repeats the receiver.";

        string Skeleton = SkeletonMember(RepeatSkeletonName,
                                         Param(CountName),
                                         ExceptionTag(ArgumentOutOfRangeCref, CountDescription),
                                         PreconditionTag(ArgumentCref, ReceiverCondition, ReceiverDescription),
                                         PostconditionTag(ResultCondition, ResultDescription));
        MethodContract Repeat = new(RepeatSignature,
                                    InheritDoc: null,
                                    new MemberContract([CountPrecondition, ContractBuilder.DeclaredPrecondition(ReceiverCondition, nameof(ArgumentException), ReceiverDescription)],
                                                       [ContractBuilder.DeclaredPostcondition(ResultCondition, ResultDescription)],
                                                       Exceptions: [],
                                                       ThrowBehavior.Unspecified));
        AssemblyContract Expected = EContract(Repeat);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, Skeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestSkeletonWithInvalidPrecondition()
    {
        string Skeleton = SkeletonMember(RepeatSkeletonName, Param(CountName), PreconditionTag(InvalidOperationCref, "count > 0", "Invalid."));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, Skeleton);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <precondition> cref '{InvalidOperationCref}' in '{RepeatSkeletonName}'."]));
    }

    [Test]
    public async Task TestMarkerAfterNestedType()
    {
        const string NestedFullName = $"{TypeFullName}.N";

        string NestedMethod = MethodMember($"{NestedFullName}.{SampleMembers.MethodSignature}",
                                           Param(SampleMembers.ParamName),
                                           ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        string After = MethodMember($"{TypeFullName}.{SampleMembers.MethodSignature}",
                                    Param(SampleMembers.ParamName),
                                    ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));
        NamespaceContract NestedNamespace = ContractBuilder.Namespace(TypeFullName, ContractBuilder.Type(NestedFullName, SampleMembers.BarContract));
        NamespaceContract ENamespace = ContractBuilder.Namespace(Namespace, ContractBuilder.Type(TypeFullName, SampleMembers.BarContract, RepeatContract));

        // The implementation method waits for its skeleton member, which comes after the nested type.
        AssemblyContract Expected = ContractBuilder.Assembly(NestedNamespace, ENamespace);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                EType,
                                                                RepeatImplementation,
                                                                TypeMember(NestedFullName),
                                                                NestedMethod,
                                                                After,
                                                                ReceiverMarker,
                                                                RepeatSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestOrdinaryMethodInheritsFromExtensionMember()
    {
        const string Signature = "Twice(System.String,System.Int32)";

        MethodContract Twice = ContractBuilder.Method(Signature, ReceiverNullPrecondition, CountPrecondition);
        AssemblyContract Expected = EContract(RepeatContract, Twice);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(),
                                                                EType,
                                                                RepeatImplementation,
                                                                ImplementationMember(Signature, RepeatSkeletonName),
                                                                ReceiverMarker,
                                                                RepeatSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestAccessorIgnored()
    {
        const string Signature = "get_Len(System.String)";
        const string PropertySkeletonName = $"{TypeFullName}.{Grouping}.Len";

        AssemblyContract Contract = EContract(ContractBuilder.Method(Signature));
        string Accessor = MethodMember($"{TypeFullName}.{Signature}", InheritDocTag($"P:{Escape(PropertySkeletonName)}"));
        string Property = $"""<member name="P:{Escape(PropertySkeletonName)}"><summary>Property.</summary></member>""";
        AssemblyContract Expected = EContract();

        using TestConversion Conversion = TestConversion.Create(Contract, EType, Accessor, ReceiverMarker, Property);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase($"P:{TypeFullName}.<G>$")]
    [TestCase($"P:{TypeFullName}.<G>$_.Len")]
    [TestCase($"P:{TypeFullName}.{Grouping}.Len(")]
    public async Task TestAccessorCrefNotChecked(string cref)
    {
        string Accessor = MethodMember($"{TypeFullName}.get_Len(System.String)", InheritDocTag(Escape(cref)));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, Accessor);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestOtherTypeExtensionPropertySkipped()
    {
        const string Signature = "get_Len(System.String)";

        AssemblyContract Contract = EContract(ContractBuilder.Method(Signature));
        string Method = MethodMember($"{TypeFullName}.{Signature}", InheritDocTag(Escape($"P:Ns.Other.{Grouping}.Len")));

        using TestConversion Conversion = TestConversion.Create(Contract, EType, Method);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [Test]
    public async Task TestAccessorWithOtherChild()
    {
        const string AccessorFullName = $"{TypeFullName}.get_Len(System.String)";

        string Accessor = MethodMember(AccessorFullName, InheritDocTag(Escape($"P:{TypeFullName}.{Grouping}.Len")), Param(ReceiverName));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, Accessor);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"<inheritdoc> cref 'P:{TypeFullName}.{Grouping}.Len' mixed with <param>, <exception>, <precondition>, <postcondition> or <nothrow> elements in '{AccessorFullName}'."]));
    }

    [TestCase($"{TypeFullName}.{Grouping}")]
    [TestCase($"{TypeFullName}.{GenericGrouping}")]
    [TestCase($"{TypeFullName}.<G>$.{Marker}")]
    [TestCase($"{TypeFullName}.{Grouping}.<M>$")]
    [TestCase($"{TypeFullName}.{Grouping}`.{Marker}")]
    [TestCase($"{TypeFullName}.{Grouping}`0.{Marker}")]
    [TestCase($"{TypeFullName}.{Grouping}`01.{Marker}")]
    [TestCase($"{TypeFullName}.<G>$A_B.{Marker}")]
    [TestCase($"{TypeFullName}.{Grouping}.<M>$M_1")]
    [TestCase($"{TypeFullName}.{Grouping}.{Marker}.Inner")]
    [TestCase($"{TypeFullName}.<X>$AB12.{Marker}")]
    [TestCase($"{TypeFullName}..{Marker}")]
    [TestCase($"{TypeFullName}.{Grouping}.<X>$M1")]
    [TestCase($".{Grouping}.{Marker}")]
    [TestCase($"Ns.Other.{Grouping}.{Marker}.Inner")]
    public async Task TestInvalidMarkerName(string fullName)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, MarkerMember(fullName, Param(ReceiverName)));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Unsupported type name '{fullName}'."]));
    }

    [TestCase($"Ns.Other.{Grouping}.{Marker}")]
    [TestCase($"Ns.{Grouping}.{Marker}")]
    [TestCase($"{TypeFullName}.Inner.{GenericGrouping}.{OtherMarker}")]
    public async Task TestMarkerWithoutType(string fullName)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, MarkerMember(fullName, Param(ReceiverName), Param(CountName)));
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.Recorder.ErrorList, Is.Empty);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Undocumented declaring type in '{fullName}', the marker type is skipped."]));
    }

    [Test]
    public async Task TestMarkerWithTwoParams()
    {
        string Marker = MarkerMember(MarkerFullName, Param(ReceiverName), Param("t"));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, Marker);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"More than one <param> element in '{MarkerFullName}'."]));
    }

    [Test]
    public async Task TestMarkerWithInvalidParam()
    {
        string Marker = MarkerMember(MarkerFullName, Param("@s"));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, Marker);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <param> name '@s' in '{MarkerFullName}'."]));
    }

    [TestCase($"M:{TypeFullName}.<G>$.Repeat(System.Int32)")]
    [TestCase($"M:{TypeFullName}.<G>$A_B.Repeat(System.Int32)")]
    [TestCase($"M:{TypeFullName}.{Grouping}")]
    [TestCase($"M:{TypeFullName}.{Grouping}.")]
    [TestCase($"M:{TypeFullName}.{Grouping}`0.Repeat(System.Int32)")]
    [TestCase($"M:{TypeFullName}.{Grouping}.Repeat(`0)")]
    [TestCase($"M:{TypeFullName}.{Grouping}.Repeat(System.Int32@@)")]
    [TestCase($"M:{TypeFullName}.{Grouping}.{Marker}.Repeat(System.Int32)")]
    [TestCase($"M:Ns.Other.{Grouping}.Repeat(System.Int32)")]
    public async Task TestInvalidImplementationCref(string cref)
    {
        string Implementation = MethodMember(RepeatFullName, InheritDocTag(Escape(cref)));

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, Implementation);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <inheritdoc> cref '{cref}' in '{RepeatFullName}'."]));
    }

    [TestCase($"{TypeFullName}.{Grouping}")]
    [TestCase($"{TypeFullName}.{GenericGrouping}")]
    [TestCase($"{TypeFullName}.{Grouping}.")]
    [TestCase($"{TypeFullName}.<G>$.Repeat(System.Int32)")]
    [TestCase($"{TypeFullName}.{Grouping}`0.Repeat(System.Int32)")]
    [TestCase($"{TypeFullName}.{Grouping}.Repeat(`0)")]
    [TestCase($"{TypeFullName}.{GenericGrouping}.Repeat(`1)")]
    [TestCase($"{TypeFullName}.{Grouping}.Repeat(System.Int32@@)")]
    [TestCase($"{TypeFullName}.{Grouping}.{Marker}.Repeat(System.Int32)")]
    public async Task TestInvalidSkeletonName(string fullName)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, SkeletonMember(fullName));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Unsupported method signature in '{fullName}'."]));
    }

    [Test]
    public async Task TestSkippedImplementation()
    {
        const string Signature = "Repeat(System.String,System.Int32,)";

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, ImplementationMember(Signature, RepeatSkeletonName), ReceiverMarker, RepeatSkeleton);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.False);
        Assert.That(Conversion.Recorder.WarningList, Is.EqualTo([$"Unsupported method signature in '{TypeFullName}.{Signature}', the method is skipped."]));
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"No implementation method for extension member '{RepeatSkeletonName}'."]));
    }

    [Test]
    public async Task TestSkeletonWithoutImplementation()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, ReceiverMarker, RepeatSkeleton);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"No implementation method for extension member '{RepeatSkeletonName}'."]));
    }

    [Test]
    public async Task TestSkeletonBeforeImplementation()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, ReceiverMarker, RepeatSkeleton, RepeatImplementation);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"No implementation method for extension member '{RepeatSkeletonName}'."]));
    }

    [Test]
    public async Task TestSkeletonDocumentedTwice()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker, RepeatSkeleton, RepeatSkeleton);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"No implementation method for extension member '{RepeatSkeletonName}'."]));
    }

    [Test]
    public async Task TestImplementationWithoutSkeleton()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, RepeatImplementation, ReceiverMarker);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"No extension member '{RepeatSkeletonName}' for implementation method '{RepeatFullName}'."]));
    }

    [TestCase("Repeat(System.String,System.Int32,System.Int32)")]
    [TestCase("Repeat")]
    public async Task TestParameterCountMismatch(string signature)
    {
        string Implementation = ImplementationMember(signature, RepeatSkeletonName);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), EType, Implementation, ReceiverMarker, RepeatSkeleton);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList,
                    Is.EqualTo([$"Parameter count mismatch between implementation method '{TypeFullName}.{signature}' and extension member '{RepeatSkeletonName}'."]));
    }

    // The placeholder is written as text, since a <paramref> element is written back with a space before "/>" and would never match.
    private static async Task<string[]> ConvertReceiverTextPatternAsync(string marker, string implementation, string skeletonName)
    {
        const string Pattern = "|R| is wrong.";

        PatternList Patterns = SamplePatterns.Create(new PatternFile { Patterns = [SamplePatterns.Entry(Pattern, "false")] });
        ConverterOptions Options = new() { Patterns = Patterns };
        string Skeleton = SkeletonMember(skeletonName, Param(CountName), ExceptionTag(ArgumentCref, Pattern));

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), EType, implementation, marker, Skeleton);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return [.. Conversion.ReadOutput().Namespaces.SelectMany(p => p.Types).SelectMany(p => p.Methods).SelectMany(p => p.Contract.Preconditions).Select(p => p.Condition)];
    }
}
