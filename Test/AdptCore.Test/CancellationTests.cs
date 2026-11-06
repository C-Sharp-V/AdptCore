namespace CSharpV.Adpt.Core.Test;

using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal sealed class CancellationTests
{
    [Test]
    public async Task TestCanceledBeforeConversion()
    {
        using CancellationTokenSource Source = new();
        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);

        await Source.CancelAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        await Assert.ThatAsync(() => Conversion.ConvertAsync(Source.Token), Throws.InstanceOf<OperationCanceledException>()).ConfigureAwait(false);
        Assert.That(Conversion.Converter.IsConverted, Is.False);
        Assert.That(Conversion.Recorder.MessageList, Is.Empty);
    }

    [Test]
    public async Task TestCanceledBetweenMembers()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };
        using CancellationTokenSource Source = new();
        string BazMethod = DocumentationBuilder.MethodMember($"{SampleMembers.TypeFullName}.Baz(System.String)",
                                                             DocumentationBuilder.Param(SampleMembers.ParamName),
                                                             DocumentationBuilder.ExceptionTag(DocumentationBuilder.ArgumentNullCref, SampleMembers.NullDescription));

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod, BazMethod);
        Conversion.Recorder.SourceToCancel = Source;

        using IDisposable Scope = Assert.EnterMultipleScope();
        await Assert.ThatAsync(() => Conversion.ConvertAsync(Source.Token), Throws.InstanceOf<OperationCanceledException>()).ConfigureAwait(false);
        Assert.That(Conversion.Recorder.InformationList, Is.EqualTo([$"{SampleMembers.MethodFullName}."]));
        Assert.That(Conversion.Recorder.HasErrors, Is.False);
        Assert.That(Conversion.Converter.IsConverted, Is.False);
    }

    [Test]
    public async Task TestCanceledByCallback()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };
        using CancellationTokenSource Source = new();

        using TestConversion Conversion = TestConversion.Create(Options, SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        Conversion.Recorder.SourceToCancel = Source;
        Conversion.Recorder.IsCheckingCancellation = true;

        using IDisposable Scope = Assert.EnterMultipleScope();
        await Assert.ThatAsync(() => Conversion.ConvertAsync(Source.Token), Throws.InstanceOf<OperationCanceledException>()).ConfigureAwait(false);
        Assert.That(Conversion.Recorder.HasErrors, Is.False);
    }

    [Test]
    public async Task TestCanceledWhileReadingDocumentation()
    {
        using CancellationTokenSource Source = new();
        using MemoryStream Documentation = DocumentationBuilder.CreateStream(SampleMembers.FooType, SampleMembers.BarMethod);
        using MemoryStream Contract = ContractBuilder.ToStream(SampleMembers.FooContract());
        RecordingCallback Recorder = new();
        using CancelingStream CancelingDocumentation = new(Documentation.ToArray(), Source);
        using Converter Instance = ConverterFactory.Create(CancelingDocumentation, Contract, ConverterOptions.Empty, Recorder.Callback);

        using IDisposable Scope = Assert.EnterMultipleScope();
        await Assert.ThatAsync(() => Instance.ConvertAsync(Source.Token), Throws.InstanceOf<OperationCanceledException>()).ConfigureAwait(false);
        Assert.That(Recorder.MessageList, Is.Empty);
    }

    [Test]
    public async Task TestRetryAfterCancellation()
    {
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);
        using CancellationTokenSource Source = new();

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        await Source.CancelAsync().ConfigureAwait(false);
        await Assert.ThatAsync(() => Conversion.ConvertAsync(Source.Token), Throws.InstanceOf<OperationCanceledException>()).ConfigureAwait(false);
        Conversion.ContractStream.Position = 0;
        Conversion.DocumentationStream.Position = 0;
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Conversion.ReadOutput().Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestCallbackOperationCanceledWithoutCancellation()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };

        using MemoryStream Documentation = DocumentationBuilder.CreateStream(SampleMembers.FooType, SampleMembers.BarMethod);
        using MemoryStream Contract = ContractBuilder.ToStream(ContractBuilder.Assembly());
        using Converter Instance = ConverterFactory.Create(Documentation, Contract, Options, (_, _, _) => throw new OperationCanceledException());

        Assert.That(await Instance.ConvertAsync().ConfigureAwait(false), Is.False);
    }

    [Test]
    public async Task TestDeserializationOperationCanceledWithoutCancellation()
    {
        const string Message = "Not a cancellation.";

        JsonSerializerOptions JsonOptions = new() { Converters = { new FaultyContractConverter(new OperationCanceledException(Message)) } };
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, JsonOptions = JsonOptions };

        using TestConversion Conversion = TestConversion.FromContractText("{}", Options, SampleMembers.FooType);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.False);
        Assert.That(Conversion.Recorder.ErrorList, Is.EqualTo([$"The code contract cannot be deserialized: {Message}"]));
    }

    [Test]
    public async Task TestPrintStatsCanceled()
    {
        using CancellationTokenSource Source = new();

        using TestConversion Conversion = TestConversion.Create(SampleMembers.FooContract(), SampleMembers.FooType, SampleMembers.BarMethod);
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.SourceToCancel = Source;
        Conversion.Recorder.IsCheckingCancellation = true;

        await Assert.ThatAsync(() => Conversion.Converter.PrintStatsAsync(Source.Token), Throws.InstanceOf<OperationCanceledException>()).ConfigureAwait(false);
    }

    [Test]
    public async Task TestPrintPatternsCanceled()
    {
        using CancellationTokenSource Source = new();

        using TestConversion Conversion = TestConversion.Create(ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.TextMethod("Bar", SampleMembers.UnknownDescription));
        Assert.That(await Conversion.ConvertAsync().ConfigureAwait(false), Is.True);
        Conversion.Recorder.SourceToCancel = Source;
        Conversion.Recorder.IsCheckingCancellation = true;

        await Assert.ThatAsync(() => Conversion.Converter.PrintPatternsAsync(maxPatternToDisplay: 1, Source.Token), Throws.InstanceOf<OperationCanceledException>()).ConfigureAwait(false);
    }

    [Test]
    public async Task TestCallbackReceivesToken()
    {
        ConverterOptions Options = new() { Patterns = SamplePatterns.Known, DisplayAlteredContracts = true };
        using CancellationTokenSource Source = new();

        using TestConversion Conversion = TestConversion.Create(Options, ContractBuilder.Assembly(), SampleMembers.FooType, SampleMembers.BarMethod);
        bool IsSuccess = await Conversion.ConvertAsync(Source.Token).ConfigureAwait(false);
        CancellationToken ConvertToken = Conversion.Recorder.ReceivedToken;

        using CancellationTokenSource PrintSource = new();
        await Conversion.Converter.PrintStatsAsync(PrintSource.Token).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(ConvertToken, Is.EqualTo(Source.Token));
        Assert.That(Conversion.Recorder.ReceivedToken, Is.EqualTo(PrintSource.Token));
    }
}
