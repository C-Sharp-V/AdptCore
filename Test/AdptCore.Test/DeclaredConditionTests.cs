namespace CSharpV.Adpt.Core.Test;

using System;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class DeclaredConditionTests
{
    private const string Condition = "text.Length > 0";
    private const string Description = "The text is not empty.";

    [TestCase(ArgumentCref, nameof(ArgumentException))]
    [TestCase(ArgumentNullCref, nameof(ArgumentNullException))]
    [TestCase(ArgumentOutOfRangeCref, nameof(ArgumentOutOfRangeException))]
    public async Task TestPrecondition(string exceptionCref, string exceptionTypeName)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, PreconditionTag(exceptionCref, Condition, Description));
        Precondition Expected = ContractBuilder.DeclaredPrecondition(Condition, exceptionTypeName, Description);

        MethodContract Bar = await ConvertBarAsync(Method).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Contract.Preconditions, Is.EqualTo([Expected]));
        Assert.That(Bar.Contract.Postconditions, Is.Empty);
        Assert.That(Bar.InheritDoc, Is.Null);
    }

    [Test]
    public async Task TestPostcondition()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, PostconditionTag(Condition, Description));

        MethodContract Bar = await ConvertBarAsync(Method).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Contract.Preconditions, Is.Empty);
        Assert.That(Bar.Contract.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [Test]
    public async Task TestEscapedCondition()
    {
        const string Escaped = "a &lt; b &amp;&amp; c &gt; 0";
        const string Unescaped = "a < b && c > 0";

        string Method = MethodMember(SampleMembers.MethodFullName,
                                     $"""<precondition cref="{ArgumentCref}" condition="{Escaped}">{Description}</precondition>""",
                                     $"""<postcondition condition="{Escaped}">{Description}</postcondition>""");

        MethodContract Bar = await ConvertBarAsync(Method).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Contract.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Unescaped, nameof(ArgumentException), Description)]));
        Assert.That(Bar.Contract.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Unescaped, Description)]));
    }

    [Test]
    public async Task TestConditionTrimmed()
    {
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     PreconditionTag(ArgumentCref, $"  {Condition}  ", Description),
                                     PostconditionTag($"  {Condition}  ", Description));

        MethodContract Bar = await ConvertBarAsync(Method).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Contract.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentException), Description)]));
        Assert.That(Bar.Contract.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [Test]
    public async Task TestDescriptionWithChildTags()
    {
        const string Content = """<paramref name="text" /> is not <see langword="null" />.""";

        string Method = MethodMember(SampleMembers.MethodFullName,
                                     PreconditionTag(ArgumentCref, Condition, $"  {Content}  "),
                                     PostconditionTag(Condition, $"  {Content}  "));

        MethodContract Bar = await ConvertBarAsync(Method).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Contract.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentException), Content)]));
        Assert.That(Bar.Contract.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, Content)]));
    }

    [TestCase($"""<precondition cref="{ArgumentCref}" condition="{Condition}"/>""", $"""<postcondition condition="{Condition}"/>""")]
    [TestCase($"""<precondition cref="{ArgumentCref}" condition="{Condition}">   </precondition>""", $"""<postcondition condition="{Condition}">   </postcondition>""")]
    public async Task TestEmptyDescription(string precondition, string postcondition)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, precondition, postcondition);

        MethodContract Bar = await ConvertBarAsync(Method).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Contract.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentException), string.Empty)]));
        Assert.That(Bar.Contract.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, string.Empty)]));
    }

    [Test]
    public async Task TestOtherAttributesIgnored()
    {
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     $"""<precondition exception="invalid" cref="{ArgumentCref}" condition="{Condition}">{Description}</precondition>""",
                                     $"""<postcondition cref="invalid" condition="{Condition}">{Description}</postcondition>""");

        MethodContract Bar = await ConvertBarAsync(Method).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Contract.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentException), Description)]));
        Assert.That(Bar.Contract.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [Test]
    public async Task TestConditionsInDocumentationOrder()
    {
        const string SecondCondition = "text.Length < 10";

        string Method = MethodMember(SampleMembers.MethodFullName,
                                     PostconditionTag(SecondCondition, Description),
                                     PreconditionTag(ArgumentCref, SecondCondition, Description),
                                     PostconditionTag(Condition, Description),
                                     PreconditionTag(ArgumentCref, Condition, Description));

        MethodContract Bar = await ConvertBarAsync(Method).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Contract.Preconditions,
                    Is.EqualTo([ContractBuilder.DeclaredPrecondition(SecondCondition, nameof(ArgumentException), Description),
                                ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentException), Description)]));
        Assert.That(Bar.Contract.Postconditions,
                    Is.EqualTo([ContractBuilder.DeclaredPostcondition(SecondCondition, Description), ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [Test]
    public async Task TestConditionTakenAsIs()
    {
        const string Unchecked = "this is not C# |P1|";

        string Method = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName), PreconditionTag(ArgumentCref, Unchecked, Description));

        MethodContract Bar = await ConvertBarAsync(Method).ConfigureAwait(false);

        Assert.That(Bar.Contract.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Unchecked, nameof(ArgumentException), Description)]));
    }

    [TestCase($"""<precondition condition="{Condition}">Text.</precondition>""", "")]
    [TestCase($"""<precondition exception="{ArgumentCref}" condition="{Condition}">Text.</precondition>""", "")]
    [TestCase($"""<precondition cref="" condition="{Condition}">Text.</precondition>""", "")]
    [TestCase($"""<precondition cref="System.ArgumentException" condition="{Condition}">Text.</precondition>""", "System.ArgumentException")]
    [TestCase($"""<precondition cref="M:System.ArgumentException" condition="{Condition}">Text.</precondition>""", "M:System.ArgumentException")]
    [TestCase($"""<precondition cref="T:ArgumentException" condition="{Condition}">Text.</precondition>""", "T:ArgumentException")]
    [TestCase($"""<precondition cref="T:" condition="{Condition}">Text.</precondition>""", "T:")]
    [TestCase($"""<precondition cref="{InvalidOperationCref}" condition="{Condition}">Text.</precondition>""", InvalidOperationCref)]
    [TestCase($"""<precondition cref="T:Ns.ArgumentException" condition="{Condition}">Text.</precondition>""", "T:Ns.ArgumentException")]
    public async Task TestInvalidPreconditionCref(string precondition, string cref)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, precondition);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <precondition> cref '{cref}' in '{SampleMembers.MethodFullName}'."]));
    }

    [TestCase($"""<precondition cref="!:ArgumentException" condition="{Condition}">{Description}</precondition>""")]
    [TestCase($"""<precondition cref="!:" condition="{Condition}">{Description}</precondition>""")]
    [TestCase($"""<precondition cref="!:Not a type name at all">{Description}</precondition>""")]
    public async Task TestUnresolvedPreconditionIgnored(string precondition)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, precondition, PostconditionTag(Condition, Description));

        MethodContract Bar = await ConvertBarAsync(Method).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Contract.Preconditions, Is.Empty);
        Assert.That(Bar.Contract.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [TestCase($"""<precondition cref="{ArgumentCref}">Text.</precondition>""", "")]
    [TestCase($"""<precondition cref="{ArgumentCref}" condition="">Text.</precondition>""", "")]
    [TestCase($"""<precondition cref="{ArgumentCref}" condition="   ">Text.</precondition>""", "   ")]
    public async Task TestInvalidPreconditionCondition(string precondition, string condition)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, precondition);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <precondition> condition '{condition}' in '{SampleMembers.MethodFullName}'."]));
    }

    [TestCase("<postcondition>Text.</postcondition>", "")]
    [TestCase("""<postcondition condition="">Text.</postcondition>""", "")]
    [TestCase("""<postcondition condition="   ">Text.</postcondition>""", "   ")]
    public async Task TestInvalidPostconditionCondition(string postcondition, string condition)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, postcondition);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <postcondition> condition '{condition}' in '{SampleMembers.MethodFullName}'."]));
    }

    [Test]
    public async Task TestChildrenOfTypeIgnored()
    {
        const string Type = $"""
            <member name="T:{SampleMembers.TypeFullName}">
            <precondition/>
            <postcondition/>
            </member>
            """;

        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), Type, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    private static async Task<MethodContract> ConvertBarAsync(string method)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, method);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);

        return Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0];
    }
}
