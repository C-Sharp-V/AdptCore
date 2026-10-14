namespace CSharpV.Adpt.Core.Test;

using System;
using System.Text.Json;
using NUnit.Framework;

[TestFixture]
internal sealed class ConverterOptionsTests
{
    [Test]
    public void TestDefaults()
    {
        ConverterOptions Options = new();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Options.Version, Is.Empty);
        Assert.That(Options.DisplayAlteredMethods, Is.False);
        Assert.That(Options.JsonOptions, Is.Null);
    }

    [Test]
    public void TestEmpty()
    {
        ConverterOptions Options = ConverterOptions.Empty;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Options.Version, Is.Empty);
        Assert.That(Options.DisplayAlteredMethods, Is.False);
        Assert.That(Options.JsonOptions, Is.Null);
    }

    [Test]
    public void TestInit()
    {
        const string Version = "2.0.0";

        JsonSerializerOptions JsonOptions = new();
        ConverterOptions Options = new() { Version = Version, DisplayAlteredMethods = true, JsonOptions = JsonOptions };

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Options.Version, Is.EqualTo(Version));
        Assert.That(Options.DisplayAlteredMethods, Is.True);
        Assert.That(Options.JsonOptions, Is.SameAs(JsonOptions));
    }

    [Test]
    public void TestNullVersion()
    {
        string NullVersion = Sample.CreateNull<string>();

        Assert.That(() => new ConverterOptions { Version = NullVersion },
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("value"));
    }
}
