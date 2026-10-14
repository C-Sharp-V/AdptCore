namespace CSharpV.Adpt.Core.Test;

using System;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class MemberParsingTests
{
    [TestCase("<member/>", "")]
    [TestCase("""<member name=""/>""", "")]
    [TestCase("""<member name="T"/>""", "T")]
    [TestCase("""<member name="T:"/>""", "T:")]
    [TestCase("""<member name="TxNs.Foo"/>""", "TxNs.Foo")]
    [TestCase("""<member name="MxNs.Foo.Bar"/>""", "MxNs.Foo.Bar")]
    public void TestInvalidMemberName(string member, string name)
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), member);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"Invalid member name '{name}'."]));
    }

    [TestCase("""<member name="P:Ns.Foo.Prop"/>""")]
    [TestCase("""<member name="F:Ns.Foo.Field"/>""")]
    [TestCase("""<member name="E:Ns.Foo.Changed"/>""")]
    [TestCase("""<member name="N:Ns"/>""")]
    [TestCase("""<member name="P:x"/>""")]
    [TestCase("""<member name="!:Anything at all"/>""")]
    public void TestIgnoredMember(string member)
    {
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), member, SampleMembers.FooType, member, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestOtherChildrenIgnored()
    {
        const string Returns = "<returns>Something.</returns>";
        const string Remarks = "<remarks>Remarks.</remarks>";
        const string TypeParam = """<typeparam name="@invalid">Not checked.</typeparam>""";

        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);
        string Method = MethodMember(SampleMembers.MethodFullName,
                                     Param(SampleMembers.ParamName),
                                     Returns,
                                     Remarks,
                                     TypeParam,
                                     ExceptionTag(ArgumentNullCref, SampleMembers.NullDescription));

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, Method);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }
}
