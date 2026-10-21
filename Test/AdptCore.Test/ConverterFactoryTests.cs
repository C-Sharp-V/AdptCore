namespace CSharpV.Adpt.Core.Test;

using System;
using System.Buffers.Text;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using CSharpV.Models;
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
    public async Task TestNonSeekableContractStream()
    {
        using MemoryStream Documentation = DocumentationBuilder.CreateStream();
        using MemoryStream Contract = ContractBuilder.ToStream(ContractBuilder.Assembly());
        using NonSeekableStream NonSeekableContract = new(Contract.ToArray());
        RecordingCallback Recorder = new();

        using Converter Instance = ConverterFactory.Create(Documentation, NonSeekableContract, ConverterOptions.Empty, Recorder.Callback);

        Assert.That(await Instance.ConvertAsync().ConfigureAwait(false), Is.True);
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
        Func<LogLevel, string, CancellationToken, Task> NullCallback = Sample.CreateNull<Func<LogLevel, string, CancellationToken, Task>>();

        Assert.That(() => ConverterFactory.Create(Documentation, Contract, ConverterOptions.Empty, NullCallback),
                    Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("messageCallback"));
    }

    [Test]
    public async Task TestNonSeekableDocumentationStream()
    {
        using MemoryStream Documentation = DocumentationBuilder.CreateStream(SampleMembers.FooType, SampleMembers.BarMethod);
        string ExpectedHash = Base64Url.EncodeToString(SHA256.HashData(Documentation.ToArray()));
        AssemblyContract Expected = SampleMembers.FooContract(SampleMembers.BarContract);

        using TestConversion Conversion = TestConversion.FromStreams(new NonSeekableStream(Documentation.ToArray()),
                                                                     ContractBuilder.ToStream(SampleMembers.FooContract()),
                                                                     ConverterOptions.Empty);
        bool IsSuccess = await Conversion.ConvertAsync().ConfigureAwait(false);
        AssemblyContract Output = Conversion.ReadOutput();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsSuccess, Is.True);
        Assert.That(Output.Hash, Is.EqualTo(ExpectedHash));
        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }
}
