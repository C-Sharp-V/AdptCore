namespace CSharpV.Adpt.Core.Test;

using System;
using System.Xml;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class AssemblyParsingTests
{
    [Test]
    public void TestAssemblyNameOverwritten()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly());
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Name, Is.EqualTo(AssemblyName));
    }

    [Test]
    public void TestNoAssembly()
    {
        using TestConversion Conversion = TestConversion.FromDocument(BuildWithAssembly(string.Empty), ContractBuilder.Assembly());
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Name, Is.EqualTo(ContractBuilder.AssemblyName));
    }

    [TestCase("<assembly></assembly>")]
    [TestCase("<assembly><name>First</name><name>Second</name></assembly>")]
    [TestCase("<assembly><name><b>Name</b></name></assembly>")]
    [TestCase("<assembly><name></name></assembly>")]
    [TestCase("<assembly><name/></assembly>")]
    public void TestInvalidAssembly(string assembly)
    {
        using TestConversion Conversion = TestConversion.FromDocument(BuildWithAssembly(assembly), ContractBuilder.Assembly());

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert(), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["The <assembly> element must contain exactly one <name> element, with a name and no child element."]));
    }

    [Test]
    public void TestNoMembers()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly());
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public void TestEmptyMembersElement()
    {
        const string Document = $"<doc>{DefaultAssembly}<members/></doc>";

        using TestConversion Conversion = TestConversion.FromDocument(Document, ContractBuilder.Assembly());
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Name, Is.EqualTo(AssemblyName));
    }

    [Test]
    public void TestOtherChildrenOfMembersIgnored()
    {
        const string OtherChild = "<other><member name=\"X\"/></other>";

        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), OtherChild, SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = Conversion.Convert();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestInvalidXml()
    {
        const string InvalidXml = "<doc><members>";

        using TestConversion Conversion = TestConversion.FromDocument(InvalidXml, ContractBuilder.Assembly());

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Conversion.Convert, Throws.TypeOf<XmlException>());
        Assert.That(Conversion.Recorder.ErrorList, Has.One.Items.And.All.StartsWith("The documentation cannot be read: "));
        Assert.That(Conversion.Converter.IsConverted, Is.False);
    }

    [Test]
    public void TestInvalidXmlWithThrowingCallback()
    {
        const string InvalidXml = "<doc><members>";

        using TestConversion Conversion = TestConversion.FromDocument(InvalidXml, ContractBuilder.Assembly());
        Conversion.Recorder.IsThrowingOnError = true;

        Assert.That(Conversion.Convert, Throws.TypeOf<XmlException>());
    }
}
