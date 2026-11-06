namespace CSharpV.Adpt.Core.Test;

using System;
using System.Globalization;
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
        Assert.That(Options.DisplayAlteredContracts, Is.False);
        Assert.That(Options.JsonOptions, Is.Null);
        Assert.That(Options.Patterns, Is.SameAs(PatternList.Empty));
        Assert.That(Options.Culture, Is.SameAs(CultureInfo.CurrentCulture));
    }

    [Test]
    public void TestEmpty()
    {
        ConverterOptions Options = ConverterOptions.Empty;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Options.Version, Is.Empty);
        Assert.That(Options.DisplayAlteredContracts, Is.False);
        Assert.That(Options.JsonOptions, Is.Null);
        Assert.That(Options.Patterns, Is.SameAs(PatternList.Empty));
        Assert.That(Options.Culture.Name, Is.EqualTo(CultureInfo.CurrentCulture.Name));
    }

    [Test]
    public void TestInit()
    {
        const string Version = "2.0.0";

        JsonSerializerOptions JsonOptions = new();
        MarkingCulture Culture = new();
        ConverterOptions Options = new() { Version = Version, DisplayAlteredContracts = true, JsonOptions = JsonOptions, Patterns = SamplePatterns.Known, Culture = Culture };

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Options.Version, Is.EqualTo(Version));
        Assert.That(Options.DisplayAlteredContracts, Is.True);
        Assert.That(Options.JsonOptions, Is.SameAs(JsonOptions));
        Assert.That(Options.Patterns, Is.SameAs(SamplePatterns.Known));
        Assert.That(Options.Culture, Is.SameAs(Culture));
    }

    [Test]
    public void TestCultureReadAtCreation()
    {
        CultureInfo SavedCulture = CultureInfo.CurrentCulture;
        MarkingCulture Culture = new();
        ConverterOptions Options;

        try
        {
            CultureInfo.CurrentCulture = Culture;
            Options = new();
        }
        finally
        {
            CultureInfo.CurrentCulture = SavedCulture;
        }

        Assert.That(Options.Culture, Is.SameAs(Culture));
    }

    [Test]
    public void TestNullVersion()
    {
        string NullVersion = Sample.CreateNull<string>();

        Assert.That(() => new ConverterOptions { Version = NullVersion },
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("value"));
    }

    [Test]
    public void TestNullPatterns()
    {
        PatternList NullPatterns = Sample.CreateNull<PatternList>();

        Assert.That(() => new ConverterOptions { Patterns = NullPatterns },
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("value"));
    }

    [Test]
    public void TestNullCulture()
    {
        CultureInfo NullCulture = Sample.CreateNull<CultureInfo>();

        Assert.That(() => new ConverterOptions { Culture = NullCulture },
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("value"));
    }
}
