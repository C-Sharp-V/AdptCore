namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CSharpV.Models;

internal sealed class TestConversion : IDisposable
{
    #region Init
    public static TestConversion Create(AssemblyContract contract, params IEnumerable<string> members)
        => Create(SamplePatterns.Options, contract, members);

    public static TestConversion Create(ConverterOptions options, AssemblyContract contract, params IEnumerable<string> members)
        => new(DocumentationBuilder.CreateStream(members), ContractBuilder.ToStream(contract, options.JsonOptions), options);

    public static TestConversion FromDocument(string document, AssemblyContract contract)
        => new(Sample.ToStream(document), ContractBuilder.ToStream(contract), SamplePatterns.Options);

    public static TestConversion FromContractText(string contractText, ConverterOptions options, params IEnumerable<string> members)
        => new(DocumentationBuilder.CreateStream(members), Sample.ToStream(contractText), options);

    public static TestConversion FromStreams(MemoryStream documentationStream, MemoryStream contractStream, ConverterOptions options)
        => new(documentationStream, contractStream, options);

    private TestConversion(MemoryStream documentationStream, MemoryStream contractStream, ConverterOptions options)
    {
        DocumentationStream = documentationStream;
        ContractStream = contractStream;
        Options = options;
        Converter = ConverterFactory.Create(documentationStream, contractStream, options, Recorder.Callback);
    }
    #endregion

    #region Properties
    public MemoryStream DocumentationStream { get; }

    public MemoryStream ContractStream { get; }

    public ConverterOptions Options { get; }

    public RecordingCallback Recorder { get; } = new();

    public Converter Converter { get; }
    #endregion

    public Task<bool> ConvertAsync(CancellationToken cancellationToken = default)
        => Converter.ConvertAsync(cancellationToken);

    public AssemblyContract ReadOutput()
        => ContractBuilder.FromStream(Converter.CodeContractOutputStream, Options.JsonOptions);

    public string ReadOutputText()
    {
        Stream Output = Converter.CodeContractOutputStream;
        Output.Position = 0;

        using StreamReader Reader = new(Output, leaveOpen: true);
        return Reader.ReadToEnd();
    }

    public void Dispose()
    {
        Converter.Dispose();
        DocumentationStream.Dispose();
        ContractStream.Dispose();
    }
}
