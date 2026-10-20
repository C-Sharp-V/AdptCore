namespace CSharpV.Adpt.Core.Test;

using System;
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
    public void TestPrecondition(string exceptionCref, string exceptionTypeName)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, PreconditionTag(exceptionCref, Condition, Description));
        Precondition Expected = ContractBuilder.DeclaredPrecondition(Condition, exceptionTypeName, Description);

        MethodContract Bar = ConvertBar(Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Preconditions, Is.EqualTo([Expected]));
        Assert.That(Bar.Postconditions, Is.Empty);
        Assert.That(Bar.InheritDoc, Is.Null);
    }

    [Test]
    public void TestPostcondition()
    {
        string Method = MethodMember(SampleMembers.MethodFullName, PostconditionTag(Condition, Description));

        MethodContract Bar = ConvertBar(Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Preconditions, Is.Empty);
        Assert.That(Bar.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [Test]
    public void TestEscapedCondition()
    {
        const string Escaped = "a &lt; b &amp;&amp; c &gt; 0";
        const string Unescaped = "a < b && c > 0";

        string Method = MethodMember(SampleMembers.MethodFullName,
                                     $"""<precondition exception="{ArgumentCref}" condition="{Escaped}">{Description}</precondition>""",
                                     $"""<postcondition condition="{Escaped}">{Description}</postcondition>""");

        MethodContract Bar = ConvertBar(Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Unescaped, nameof(ArgumentException), Description)]));
        Assert.That(Bar.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Unescaped, Description)]));
    }

    [Test]
    public void TestConditionTrimmed()
    {
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     PreconditionTag(ArgumentCref, $"  {Condition}  ", Description),
                                     PostconditionTag($"  {Condition}  ", Description));

        MethodContract Bar = ConvertBar(Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentException), Description)]));
        Assert.That(Bar.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [Test]
    public void TestDescriptionWithChildTags()
    {
        const string Content = """<paramref name="text" /> is not <see langword="null" />.""";

        string Method = MethodMember(SampleMembers.MethodFullName,
                                     PreconditionTag(ArgumentCref, Condition, $"  {Content}  "),
                                     PostconditionTag(Condition, $"  {Content}  "));

        MethodContract Bar = ConvertBar(Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentException), Content)]));
        Assert.That(Bar.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, Content)]));
    }

    [TestCase($"""<precondition exception="{ArgumentCref}" condition="{Condition}"/>""", $"""<postcondition condition="{Condition}"/>""")]
    [TestCase($"""<precondition exception="{ArgumentCref}" condition="{Condition}">   </precondition>""", $"""<postcondition condition="{Condition}">   </postcondition>""")]
    public void TestEmptyDescription(string precondition, string postcondition)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, precondition, postcondition);

        MethodContract Bar = ConvertBar(Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentException), string.Empty)]));
        Assert.That(Bar.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, string.Empty)]));
    }

    [Test]
    public void TestOtherAttributesIgnored()
    {
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     $"""<precondition cref="invalid" exception="{ArgumentCref}" condition="{Condition}">{Description}</precondition>""",
                                     $"""<postcondition exception="invalid" condition="{Condition}">{Description}</postcondition>""");

        MethodContract Bar = ConvertBar(Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentException), Description)]));
        Assert.That(Bar.Postconditions, Is.EqualTo([ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [Test]
    public void TestConditionsInDocumentationOrder()
    {
        const string SecondCondition = "text.Length < 10";

        string Method = MethodMember(SampleMembers.MethodFullName,
                                     PostconditionTag(SecondCondition, Description),
                                     PreconditionTag(ArgumentCref, SecondCondition, Description),
                                     PostconditionTag(Condition, Description),
                                     PreconditionTag(ArgumentCref, Condition, Description));

        MethodContract Bar = ConvertBar(Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Bar.Preconditions,
                    Is.EqualTo([ContractBuilder.DeclaredPrecondition(SecondCondition, nameof(ArgumentException), Description),
                                ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentException), Description)]));
        Assert.That(Bar.Postconditions,
                    Is.EqualTo([ContractBuilder.DeclaredPostcondition(SecondCondition, Description), ContractBuilder.DeclaredPostcondition(Condition, Description)]));
    }

    [Test]
    public void TestConditionTakenAsIs()
    {
        const string Unchecked = "this is not C# |P1|";

        string Method = MethodMember(SampleMembers.MethodFullName, Param(SampleMembers.ParamName), PreconditionTag(ArgumentCref, Unchecked, Description));

        MethodContract Bar = ConvertBar(Method);

        Assert.That(Bar.Preconditions, Is.EqualTo([ContractBuilder.DeclaredPrecondition(Unchecked, nameof(ArgumentException), Description)]));
    }

    [TestCase($"""<precondition condition="{Condition}">Text.</precondition>""", "")]
    [TestCase($"""<precondition exception="" condition="{Condition}">Text.</precondition>""", "")]
    [TestCase($"""<precondition exception="System.ArgumentException" condition="{Condition}">Text.</precondition>""", "System.ArgumentException")]
    [TestCase($"""<precondition exception="M:System.ArgumentException" condition="{Condition}">Text.</precondition>""", "M:System.ArgumentException")]
    [TestCase($"""<precondition exception="T:ArgumentException" condition="{Condition}">Text.</precondition>""", "T:ArgumentException")]
    [TestCase($"""<precondition exception="T:" condition="{Condition}">Text.</precondition>""", "T:")]
    [TestCase($"""<precondition exception="{InvalidOperationCref}" condition="{Condition}">Text.</precondition>""", InvalidOperationCref)]
    [TestCase($"""<precondition exception="T:Ns.ArgumentException" condition="{Condition}">Text.</precondition>""", "T:Ns.ArgumentException")]
    public void TestInvalidPreconditionException(string precondition, string exception)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, precondition);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <precondition> exception '{exception}' in '{SampleMembers.MethodFullName}'."]));
    }

    [TestCase($"""<precondition exception="{ArgumentCref}">Text.</precondition>""", "")]
    [TestCase($"""<precondition exception="{ArgumentCref}" condition="">Text.</precondition>""", "")]
    [TestCase($"""<precondition exception="{ArgumentCref}" condition="   ">Text.</precondition>""", "   ")]
    public void TestInvalidPreconditionCondition(string precondition, string condition)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, precondition);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <precondition> condition '{condition}' in '{SampleMembers.MethodFullName}'."]));
    }

    [TestCase("<postcondition>Text.</postcondition>", "")]
    [TestCase("""<postcondition condition="">Text.</postcondition>""", "")]
    [TestCase("""<postcondition condition="   ">Text.</postcondition>""", "   ")]
    public void TestInvalidPostconditionCondition(string postcondition, string condition)
    {
        string Method = MethodMember(SampleMembers.MethodFullName, postcondition);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, Method);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid <postcondition> condition '{condition}' in '{SampleMembers.MethodFullName}'."]));
    }

    [Test]
    public void TestChildrenOfTypeIgnored()
    {
        const string Type = $"""
            <member name="T:{SampleMembers.TypeFullName}">
            <precondition/>
            <postcondition/>
            </member>
            """;

        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), Type, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    private static MethodContract ConvertBar(string method)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, method);
        Assert.That(Conversion.Convert(), Is.True);

        return Conversion.ReadOutput().Namespaces[0].Types[0].Methods[0];
    }
}
