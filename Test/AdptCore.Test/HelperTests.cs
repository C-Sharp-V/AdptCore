namespace CSharpV.Adpt.Core.Test;

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using CSharpV.Models;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

[TestFixture]
internal sealed class HelperTests
{
    [Test]
    public void TestCreateNull()
        => Assert.That(Sample.CreateNull<string>(), Is.Null);

    [Test]
    public void TestNonSeekableStream()
    {
        using NonSeekableStream Stream = new([1, 2, 3]);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Stream.CanSeek, Is.False);
        Assert.That(Stream.CanRead, Is.True);
    }

    [Test]
    public void TestChunkedStream()
    {
        using ChunkedStream Stream = new([1, 2, 3, 4, 5], chunkSize: 2);
        byte[] Buffer = new byte[4];
        int FirstCount = Stream.Read(Buffer, 0, Buffer.Length);
        int SecondCount = Stream.Read(Buffer.AsSpan());

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Stream.CanSeek, Is.False);
        Assert.That(FirstCount, Is.EqualTo(2));
        Assert.That(SecondCount, Is.EqualTo(2));
        Assert.That(Buffer, Is.EqualTo(new byte[] { 3, 4, 0, 0 }));
    }

    [Test]
    public async Task TestRecordingCallbackRecords()
    {
        const string Text = "Message";
        const string ErrorText = "Error";

        RecordingCallback Recorder = new();
        using CancellationTokenSource Source = new();

        await Recorder.Callback(LogLevel.Information, Text, CancellationToken.None).ConfigureAwait(false);
        await Recorder.Callback(LogLevel.Error, ErrorText, Source.Token).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Recorder.MessageList, Is.EqualTo([new LogMessage(LogLevel.Information, Text), new LogMessage(LogLevel.Error, ErrorText)]));
        Assert.That(Recorder.InformationList, Is.EqualTo([Text]));
        Assert.That(Recorder.HasErrors, Is.True);
        Assert.That(Recorder.ReceivedToken, Is.EqualTo(Source.Token));
    }

    [Test]
    public async Task TestRecordingCallbackClear()
    {
        const string Text = "Message";

        RecordingCallback Recorder = new();

        await Recorder.Callback(LogLevel.Error, Text, CancellationToken.None).ConfigureAwait(false);
        Recorder.Clear();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Recorder.MessageList, Is.Empty);
        Assert.That(Recorder.HasErrors, Is.False);
    }

    [Test]
    public async Task TestRecordingCallbackThrows()
    {
        const string Text = "Message";

        RecordingCallback Recorder = new();

        await Recorder.Callback(LogLevel.Information, Text, CancellationToken.None).ConfigureAwait(false);
        Recorder.IsThrowing = true;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => { _ = Recorder.Callback(LogLevel.Information, Text, CancellationToken.None); }, Throws.TypeOf<CallbackException>().With.Message.EqualTo($"Callback failed on: {Text}"));
        Assert.That(Recorder.MessageList, Has.Count.EqualTo(2));
    }

    [Test]
    public void TestRecordingCallbackFaults()
    {
        const string Text = "Message";

        RecordingCallback Recorder = new() { IsThrowing = true, IsFaulting = true };
        Task Result = Recorder.Callback(LogLevel.Information, Text, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.IsFaulted, Is.True);
        Assert.That(Result.Exception?.InnerException, Is.TypeOf<CallbackException>().With.Message.EqualTo($"Callback failed on: {Text}"));
    }

    [Test]
    public async Task TestRecordingCallbackThrowsOnError()
    {
        const string Text = "Message";

        RecordingCallback Recorder = new() { IsThrowingOnError = true };

        using IDisposable Scope = Assert.EnterMultipleScope();
        await Assert.ThatAsync(() => Recorder.Callback(LogLevel.Information, Text, CancellationToken.None), Throws.Nothing).ConfigureAwait(false);
        Assert.That(() => { _ = Recorder.Callback(LogLevel.Error, Text, CancellationToken.None); }, Throws.TypeOf<CallbackException>().With.Message.EqualTo($"Callback failed on: {Text}"));
    }

    [Test]
    public async Task TestRecordingCallbackCancels()
    {
        const string Text = "Message";

        using CancellationTokenSource Source = new();
        RecordingCallback Recorder = new() { SourceToCancel = Source };

        using IDisposable Scope = Assert.EnterMultipleScope();
        await Assert.ThatAsync(() => Recorder.Callback(LogLevel.Information, Text, Source.Token), Throws.Nothing).ConfigureAwait(false);
        Assert.That(Source.IsCancellationRequested, Is.True);
    }

    [Test]
    public async Task TestRecordingCallbackCancelsAndChecks()
    {
        const string Text = "Message";

        using CancellationTokenSource Source = new();
        RecordingCallback Recorder = new() { SourceToCancel = Source, IsCheckingCancellation = true };

        await Assert.ThatAsync(() => Recorder.Callback(LogLevel.Information, Text, Source.Token), Throws.InstanceOf<OperationCanceledException>()).ConfigureAwait(false);
    }

    [Test]
    public void TestDocumentationBuilder()
    {
        using MemoryStream Stream = DocumentationBuilder.CreateStream(SampleMembers.FooType, SampleMembers.BarMethod);
        byte FirstByte = Stream.ToArray()[0];
        XDocument Document = XDocument.Load(Stream);
        XElement Root = Document.Root ?? new XElement("none");
        XElement[] MemberList = [.. Root.Element("members")?.Elements("member") ?? []];

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(FirstByte, Is.EqualTo((byte)'<'));
        Assert.That(Root.Name.LocalName, Is.EqualTo("doc"));
        Assert.That(Root.Element("assembly")?.Element("name")?.Value, Is.EqualTo(DocumentationBuilder.AssemblyName));
        Assert.That(MemberList.Select(p => p.Attribute("name")?.Value), Is.EqualTo([$"T:{SampleMembers.TypeFullName}", $"M:{SampleMembers.MethodFullName}"]));
        Assert.That(MemberList[1].Element("exception")?.Attribute("cref")?.Value, Is.EqualTo(DocumentationBuilder.ArgumentNullCref));
    }

    [Test]
    public void TestConditionTags()
    {
        const string Condition = """a < b && c > "d" """;
        const string Description = "The <b>description</b>.";

        XElement Precondition = XElement.Parse(DocumentationBuilder.PreconditionTag(DocumentationBuilder.ArgumentCref, Condition, Description));
        XElement Postcondition = XElement.Parse(DocumentationBuilder.PostconditionTag(Condition, Description));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Precondition.Name.LocalName, Is.EqualTo("precondition"));
        Assert.That(Precondition.Attribute("exception")?.Value, Is.EqualTo(DocumentationBuilder.ArgumentCref));
        Assert.That(Precondition.Attribute("condition")?.Value, Is.EqualTo(Condition));
        Assert.That(Precondition.Value, Is.EqualTo("The description."));
        Assert.That(Postcondition.Name.LocalName, Is.EqualTo("postcondition"));
        Assert.That(Postcondition.Attribute("condition")?.Value, Is.EqualTo(Condition));
        Assert.That(Postcondition.Value, Is.EqualTo("The description."));
    }

    [Test]
    public void TestConditionBuilders()
    {
        const string Condition = "text is not null";
        const string Description = "Description.";

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(ContractBuilder.Precondition(Condition, nameof(ArgumentNullException), Description).Source, Is.EqualTo(ConditionSource.Inferred));
        Assert.That(ContractBuilder.DeclaredPrecondition(Condition, nameof(ArgumentNullException), Description).Source, Is.EqualTo(ConditionSource.Declared));
        Assert.That(ContractBuilder.ManualPrecondition(Condition, nameof(ArgumentNullException), Description).Source, Is.EqualTo(ConditionSource.Manual));
        Assert.That(ContractBuilder.DeclaredPostcondition(Condition, Description).Source, Is.EqualTo(ConditionSource.Declared));
        Assert.That(ContractBuilder.ManualPostcondition(Condition, Description).Source, Is.EqualTo(ConditionSource.Manual));
    }

    [Test]
    public void TestContractRoundTrip()
    {
        AssemblyContract Contract = SampleMembers.FooContract(SampleMembers.BarContract);

        using MemoryStream Stream = ContractBuilder.ToStream(Contract);

        Assert.That(ContractBuilder.FromStream(Stream), Is.EqualTo(Contract));
    }

    [Test]
    public void TestContractRoundTripWithOptions()
    {
        AssemblyContract Contract = SampleMembers.FooContract(SampleMembers.BarContract);
        JsonSerializerOptions Options = new() { WriteIndented = true };

        using MemoryStream Stream = ContractBuilder.ToStream(Contract, Options);
        bool HasLineBreak = Stream.ToArray().Contains((byte)'\n');

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(ContractBuilder.FromStream(Stream, Options), Is.EqualTo(Contract));
        Assert.That(HasLineBreak, Is.True);
        Assert.That(Options.IsReadOnly, Is.False);
    }

    [Test]
    public void TestContractRoundTripWithContextOptions()
    {
        AssemblyContract Contract = SampleMembers.FooContract(SampleMembers.BarContract);
        JsonSerializerOptions Options = DataModelJsonContext.Default.Options;

        using MemoryStream Stream = ContractBuilder.ToStream(Contract, Options);

        Assert.That(ContractBuilder.FromStream(Stream, Options), Is.EqualTo(Contract));
    }

    [Test]
    public void TestContractFromNullJson()
    {
        const string Null = "null";

        using MemoryStream Stream = Sample.ToStream(Null);

        Assert.That(() => ContractBuilder.FromStream(Stream), Throws.TypeOf<JsonException>().With.Message.EqualTo("The stream does not contain a code contract."));
    }

    [Test]
    public void TestFaultyConverterOnRead()
    {
        AssemblyContract Contract = SampleMembers.FooContract();
        JsonSerializerOptions Options = new() { Converters = { new FaultyContractConverter(new NotSupportedException("Read failure.")) } };

        using MemoryStream Stream = ContractBuilder.ToStream(Contract);

        Assert.That(() => ContractBuilder.FromStream(Stream, Options), Throws.TypeOf<NotSupportedException>().With.Message.StartsWith("Read failure."));
    }

    [Test]
    public void TestFaultyConverterOnWrite()
    {
        AssemblyContract Contract = SampleMembers.FooContract();
        JsonSerializerOptions Options = new() { Converters = { new FaultyContractConverter(readException: null) } };

        using MemoryStream Stream = ContractBuilder.ToStream(Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(ContractBuilder.FromStream(Stream, Options), Is.EqualTo(Contract));
        Assert.That(() => ContractBuilder.ToStream(Contract, Options), Throws.TypeOf<NotSupportedException>().With.Message.StartsWith("Write failure."));
    }
}
