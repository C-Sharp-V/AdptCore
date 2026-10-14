namespace CSharpV.Adpt.Core.Test;

using System;
using System.IO;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

[TestFixture]
internal sealed class ConverterFactoryTests
{
    [Test]
    public void TestCreate()
    {
        using MemoryStream Documentation = DocumentationBuilder.CreateStream();
        using MemoryStream Contract = ContractBuilder.ToStream(ContractBuilder.Assembly());
        RecordingCallback Recorder = new();

        using Converter Instance = ConverterFactory.Create(Documentation, Contract, ConverterOptions.Empty, Recorder.Callback);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Instance.IsConverted, Is.False);
        Assert.That(Instance.CodeContractOutputStream.CanSeek, Is.True);
        Assert.That(Recorder.MessageList, Is.Empty);
    }

    [Test]
    public void TestNonSeekableContractStream()
    {
        using MemoryStream Documentation = DocumentationBuilder.CreateStream();
        using MemoryStream Contract = ContractBuilder.ToStream(ContractBuilder.Assembly());
        using NonSeekableStream NonSeekableContract = new(Contract.ToArray());
        RecordingCallback Recorder = new();

        using Converter Instance = ConverterFactory.Create(Documentation, NonSeekableContract, ConverterOptions.Empty, Recorder.Callback);

        Assert.That(Instance.Convert(), Is.True);
    }

    [Test]
    public void TestNullDocumentationStream()
    {
        using Stream NullStream = Sample.CreateNull<Stream>();
        using MemoryStream Contract = ContractBuilder.ToStream(ContractBuilder.Assembly());
        RecordingCallback Recorder = new();

        Assert.That(() => ConverterFactory.Create(NullStream, Contract, ConverterOptions.Empty, Recorder.Callback),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("documentationInputStream"));
    }

    [Test]
    public void TestNullContractStream()
    {
        using MemoryStream Documentation = DocumentationBuilder.CreateStream();
        using Stream NullStream = Sample.CreateNull<Stream>();
        RecordingCallback Recorder = new();

        Assert.That(() => ConverterFactory.Create(Documentation, NullStream, ConverterOptions.Empty, Recorder.Callback),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("codeContractInputStream"));
    }

    [Test]
    public void TestNullOptions()
    {
        using MemoryStream Documentation = DocumentationBuilder.CreateStream();
        using MemoryStream Contract = ContractBuilder.ToStream(ContractBuilder.Assembly());
        ConverterOptions NullOptions = Sample.CreateNull<ConverterOptions>();
        RecordingCallback Recorder = new();

        Assert.That(() => ConverterFactory.Create(Documentation, Contract, NullOptions, Recorder.Callback),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("options"));
    }

    [Test]
    public void TestNullCallback()
    {
        using MemoryStream Documentation = DocumentationBuilder.CreateStream();
        using MemoryStream Contract = ContractBuilder.ToStream(ContractBuilder.Assembly());
        Action<LogLevel, string> NullCallback = Sample.CreateNull<Action<LogLevel, string>>();

        Assert.That(() => ConverterFactory.Create(Documentation, Contract, ConverterOptions.Empty, NullCallback),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("messageCallback"));
    }

    [Test]
    public void TestNonSeekableDocumentationStream()
    {
        using MemoryStream Documentation = DocumentationBuilder.CreateStream();
        using NonSeekableStream NonSeekableDocumentation = new(Documentation.ToArray());
        using MemoryStream Contract = ContractBuilder.ToStream(ContractBuilder.Assembly());
        RecordingCallback Recorder = new();

        Assert.That(() => ConverterFactory.Create(NonSeekableDocumentation, Contract, ConverterOptions.Empty, Recorder.Callback),
                    Throws.ArgumentException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("documentationInputStream")
                                            .And.Message.StartsWith("The documentation input stream must be seekable."));
    }
}
