namespace CSharpV.Adpt.Core.Test;

using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;

// These tests download a real documentation file from the C-Sharp-V/AdptCore.TestData repository. They need network access and only run when selected explicitly.
[TestFixture]
[Explicit]
[Category(ManualCategory)]
internal sealed class HttpEndToEndTests
{
    private const string ManualCategory = "Manual";
    private const string TestDataCommit = "07362ed4dc00f5ce1873b8afae6a562d8ebdae0f";
    private const string SystemCollectionsUrl = $"https://raw.githubusercontent.com/C-Sharp-V/AdptCore.TestData/{TestDataCommit}/Microsoft.NETCore.App.Ref/10.0.13/System.Collections.xml";

    [Test]
    public async Task TestSystemCollectionsOverHttp()
    {
        const string ExpectedName = "System.Collections";
        const string ExpectedHash = "v8teQDst9fCfQZy6Rt72EeIt8XwIXKudG5-y19fNFy4";

        using HttpClient Client = new();
        using Stream Documentation = await Client.GetStreamAsync(new Uri(SystemCollectionsUrl)).ConfigureAwait(false);
        using MemoryStream Contract = ContractBuilder.ToStream(ContractBuilder.Assembly());
        RecordingCallback Recorder = new();
        using Converter Instance = ConverterFactory.Create(Documentation, Contract, ConverterOptions.Empty, Recorder.Callback);

        bool IsSuccess = await Instance.ConvertAsync().ConfigureAwait(false);
        AssemblyContract Output = ContractBuilder.FromStream(Instance.CodeContractOutputStream);
        bool HasErrors = Recorder.HasErrors;
        int WarningCount = Recorder.WarningList.Count;
        Recorder.Clear();
        await Instance.PrintStatsAsync().ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Documentation.CanSeek, Is.False);
        Assert.That(IsSuccess, Is.True);
        Assert.That(Output.Name, Is.EqualTo(ExpectedName));
        Assert.That(Output.Hash, Is.EqualTo(ExpectedHash));
        Assert.That(Output.IsValid, Is.True);
        Assert.That(Recorder.InformationList, Has.Member("Number of methods: 540."));
        Assert.That(HasErrors, Is.False);
        Assert.That(WarningCount, Is.Zero);
    }
}
