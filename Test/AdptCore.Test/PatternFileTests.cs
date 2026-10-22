namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

[TestFixture]
internal sealed class PatternFileTests
{
    private const string Version = "1.0";
    private const string PatternText = "The value is wrong.";
    private const string ConditionText = "|P1| > 0";
    private const string Null = "null";
    private const string Number = "1";
    private const string EmptyObject = "{}";
    private const string Entry = $$"""{"Pattern":"{{PatternText}}","Condition":"{{ConditionText}}"}""";
    private const string Valid = $$"""{"FormatVersion":"{{Version}}","Patterns":[{{Entry}}]}""";

    [Test]
    public void TestDefaults()
    {
        PatternFile File = new();
        PatternEntry Item = new();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(File.FormatVersion, Is.Empty);
        Assert.That(File.Patterns, Is.Empty);
        Assert.That(Item.Pattern, Is.Empty);
        Assert.That(Item.Condition, Is.Empty);
    }

    [Test]
    public void TestEmpty()
    {
        PatternFile File = PatternFile.Empty;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(File.FormatVersion, Is.Empty);
        Assert.That(File.Patterns, Is.Empty);
    }

    [Test]
    public void TestInit()
    {
        PatternEntry Item = SamplePatterns.Entry(PatternText, ConditionText);
        PatternFile File = new() { FormatVersion = Version, Patterns = [Item] };

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(File.FormatVersion, Is.EqualTo(Version));
        Assert.That(File.Patterns, Is.EqualTo([Item]));
        Assert.That(Item.Pattern, Is.EqualTo(PatternText));
        Assert.That(Item.Condition, Is.EqualTo(ConditionText));
    }

    [Test]
    public void TestDefaultPatternsReplaced()
    {
        PatternFile File = new() { Patterns = default };

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(File.Patterns.IsDefault, Is.False);
        Assert.That(File.Patterns, Is.Empty);
    }

    [Test]
    public void TestNullValues()
    {
        string NullString = Sample.CreateNull<string>();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => new PatternFile { FormatVersion = NullString },
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("value"));
        Assert.That(() => new PatternEntry { Pattern = NullString },
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("value"));
        Assert.That(() => new PatternEntry { Condition = NullString },
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("value"));
    }

    [Test]
    public async Task TestLoad()
    {
        using MemoryStream Stream = Sample.ToStream(Valid);
        PatternFile File = await PatternFile.LoadAsync(Stream).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(File.FormatVersion, Is.EqualTo(Version));
        Assert.That(File.Patterns, Has.Length.EqualTo(1));
        Assert.That(File.Patterns[0].Pattern, Is.EqualTo(PatternText));
        Assert.That(File.Patterns[0].Condition, Is.EqualTo(ConditionText));
    }

    [Test]
    public async Task TestLoadEmptyPatterns()
    {
        const string Json = $$"""{"FormatVersion":"{{Version}}","Patterns":[]}""";

        using MemoryStream Stream = Sample.ToStream(Json);
        PatternFile File = await PatternFile.LoadAsync(Stream).ConfigureAwait(false);

        Assert.That(File.Patterns, Is.Empty);
    }

    [Test]
    public async Task TestLoadCommentsAndTrailingCommas()
    {
        const string Json = $$"""
            {
              // The version.
              "FormatVersion": "{{Version}}",
              /* The entries. */
              "Patterns": [ {{Entry}}, ],
            }
            """;

        using MemoryStream Stream = Sample.ToStream(Json);
        PatternFile File = await PatternFile.LoadAsync(Stream).ConfigureAwait(false);

        Assert.That(File.Patterns, Has.Length.EqualTo(1));
    }

    [Test]
    public async Task TestLoadWithByteOrderMark()
    {
        using MemoryStream Stream = new([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(Valid)]);
        PatternFile File = await PatternFile.LoadAsync(Stream).ConfigureAwait(false);

        Assert.That(File.FormatVersion, Is.EqualTo(Version));
    }

    [Test]
    public async Task TestLoadFromCurrentPositionWithoutDisposing()
    {
        const string Prefix = "Prefix";

        using MemoryStream Stream = Sample.ToStream($"{Prefix}{Valid}");
        Stream.Position = Prefix.Length;
        PatternFile File = await PatternFile.LoadAsync(Stream).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(File.FormatVersion, Is.EqualTo(Version));
        Assert.That(Stream.CanRead, Is.True);
    }

    [Test]
    public async Task TestLoadNonSeekable()
    {
        using NonSeekableStream Stream = new(Encoding.UTF8.GetBytes(Valid));
        PatternFile File = await PatternFile.LoadAsync(Stream).ConfigureAwait(false);

        Assert.That(File.FormatVersion, Is.EqualTo(Version));
    }

    [Test]
    public async Task TestLoadTestData()
    {
        List<string> ProblemList = [];

        using MemoryStream Stream = TestDataLoader.Load(TestDataLoader.Patterns);
        PatternFile File = await PatternFile.LoadAsync(Stream).ConfigureAwait(false);
        bool IsCreated = PatternList.TryCreate(File, ProblemList.Add, out PatternList List);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsCreated, Is.True);
        Assert.That(ProblemList, Is.Empty);
        Assert.That(List.Count, Is.EqualTo(SamplePatterns.Known.Count));
    }

    [TestCase("Not JSON.")]
    [TestCase("")]
    [TestCase($$"""{"Patterns":[{{Entry}}]}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}"}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}","Patterns":[{"Condition":"{{ConditionText}}"}]}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}","Patterns":[{"Pattern":"{{PatternText}}"}]}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}","Patterns":[],"Other":{{Number}}}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}","Patterns":[{"Pattern":"{{PatternText}}","Condition":"{{ConditionText}}","Other":{{Number}}}]}""")]
    [TestCase($$"""{"formatVersion":"{{Version}}","Patterns":[]}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}","FormatVersion":"{{Version}}","Patterns":[]}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}","Patterns":[{{Entry}}],"Patterns":[]}""")]
    [TestCase($$"""{"FormatVersion":{{Number}},"Patterns":[]}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}","Patterns":{{EmptyObject}}}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}","Patterns":[{{Number}}]}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}","Patterns":[{"Pattern":{{Number}},"Condition":"{{ConditionText}}"}]}""")]
    [TestCase($$"""{"FormatVersion":{{Null}},"Patterns":[]}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}","Patterns":{{Null}}}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}","Patterns":[{"Pattern":{{Null}},"Condition":"{{ConditionText}}"}]}""")]
    [TestCase($$"""{"FormatVersion":"{{Version}}","Patterns":[{"Pattern":"{{PatternText}}","Condition":{{Null}}}]}""")]
    [TestCase($$"""[{{Entry}}]""")]
    public async Task TestInvalidFormat(string json)
    {
        using MemoryStream Stream = Sample.ToStream(json);

        await Assert.ThatAsync(() => PatternFile.LoadAsync(Stream), Throws.InstanceOf<JsonException>()).ConfigureAwait(false);
    }

    [Test]
    public async Task TestNullRoot()
    {
        const string Json = $"{Null}";

        using MemoryStream Stream = Sample.ToStream(Json);

        await Assert.ThatAsync(() => PatternFile.LoadAsync(Stream), Throws.InstanceOf<JsonException>().With.Message.EqualTo("The pattern file is null.")).ConfigureAwait(false);
    }

    [Test]
    public async Task TestNullEntry()
    {
        const string Json = $$"""{"FormatVersion":"{{Version}}","Patterns":[{{Entry}},{{Null}}]}""";

        using MemoryStream Stream = Sample.ToStream(Json);

        await Assert.ThatAsync(() => PatternFile.LoadAsync(Stream), Throws.InstanceOf<JsonException>().With.Message.EqualTo("Patterns[1]: the entry is null.")).ConfigureAwait(false);
    }

    [TestCase("2.0")]
    [TestCase("1.1")]
    [TestCase("1.0.0")]
    [TestCase("")]
    public async Task TestUnsupportedVersion(string version)
    {
        string Json = $$"""{"FormatVersion":"{{version}}","Patterns":[]}""";

        using MemoryStream Stream = Sample.ToStream(Json);

        await Assert.ThatAsync(() => PatternFile.LoadAsync(Stream),
                               Throws.InstanceOf<JsonException>().With.Message.EqualTo($"Unsupported pattern file format version '{version}'.")).ConfigureAwait(false);
    }

    [Test]
    public async Task TestNullStream()
    {
        using Stream NullStream = Sample.CreateNull<Stream>();

        await Assert.ThatAsync(() => PatternFile.LoadAsync(NullStream),
                               Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("stream")).ConfigureAwait(false);
    }

    [Test]
    public async Task TestCanceled()
    {
        using CancellationTokenSource Source = new();
        using CancelingStream Stream = new(Encoding.UTF8.GetBytes(Valid), Source);

        await Assert.ThatAsync(() => PatternFile.LoadAsync(Stream, Source.Token), Throws.InstanceOf<OperationCanceledException>()).ConfigureAwait(false);
    }
}
