namespace CSharpV.Adpt.Core.Test;

using System;
using System.Threading.Tasks;
using System.Xml;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;

[TestFixture]
internal sealed class AssemblyParsingTests
{
    [Test]
    public async Task TestAssemblyNameOverwritten()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly());
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Name, Is.EqualTo(AssemblyName));
    }

    [Test]
    public async Task TestNoAssembly()
    {
        using TestConversion Conversion = TestConversion.FromDocument(BuildWithAssembly(string.Empty), ContractBuilder.Assembly());
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Name, Is.EqualTo(ContractBuilder.AssemblyName));
    }

    [TestCase("<assembly></assembly>")]
    [TestCase("<assembly><name>First</name><name>Second</name></assembly>")]
    [TestCase("<assembly><name><b>Name</b></name></assembly>")]
    [TestCase("<assembly><name></name></assembly>")]
    [TestCase("<assembly><name/></assembly>")]
    public async Task TestInvalidAssembly(string assembly)
    {
        using TestConversion Conversion = TestConversion.FromDocument(BuildWithAssembly(assembly), ContractBuilder.Assembly());

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo(["The <assembly> element must contain exactly one <name> element, with a name and no child element."]));
    }

    [Test]
    public async Task TestNoMembers()
    {
        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly());
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.Empty);
    }

    [Test]
    public async Task TestEmptyMembersElement()
    {
        const string Document = $"<doc>{DefaultAssembly}<members/></doc>";

        using TestConversion Conversion = TestConversion.FromDocument(Document, ContractBuilder.Assembly());
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Name, Is.EqualTo(AssemblyName));
    }

    [Test]
    public async Task TestOtherChildrenOfMembersIgnored()
    {
        const string OtherChild = "<other><member name=\"X\"/></other>";

        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), OtherChild, SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestInvalidXml()
    {
        const string InvalidXml = "<doc><members>";

        using TestConversion Conversion = TestConversion.FromDocument(InvalidXml, ContractBuilder.Assembly());

        using IDisposable Scope = Assert.EnterMultipleScope();
        await Assert.ThatAsync(() => Conversion.ConvertAsync(), Throws.TypeOf<XmlException>()).ConfigureAwait(false);
        Assert.That(Conversion.Recorder.ErrorList, Has.One.Items.And.All.StartsWith("The documentation cannot be read: "));
        Assert.That(Conversion.Converter.IsConverted, Is.False);
    }

    [Test]
    public async Task TestInvalidXmlWithThrowingCallback()
    {
        const string InvalidXml = "<doc><members>";

        using TestConversion Conversion = TestConversion.FromDocument(InvalidXml, ContractBuilder.Assembly());
        Conversion.Recorder.IsThrowingOnError = true;

        await Assert.ThatAsync(() => Conversion.ConvertAsync(), Throws.TypeOf<XmlException>()).ConfigureAwait(false);
    }
}
