namespace CSharpV.Adpt.Core;

using System;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using CSharpV.Models;
using Microsoft.Extensions.Logging;

/// <content>
/// Contains the conversion steps.
/// </content>
public sealed partial class Converter
{
    /// <summary>
    /// Converts the documentation to a code contract, and writes the result in <see cref="CodeContractOutputStream"/>.
    /// </summary>
    /// <remarks>
    /// <para>The conversion fails, and the method returns <see langword="false"/>, if:</para>
    /// <list type="bullet">
    /// <item>The documentation input stream is valid XML, but some of its content does not match Annex D of the C# language definition, or is not supported.</item>
    /// <item>A member name in the documentation input stream is not supported, other than a method or property signature: such a method or property is skipped with a warning.</item>
    /// <item>The code contract input stream cannot be deserialized to a valid code contract.</item>
    /// <item>The message callback fails.</item>
    /// </list>
    /// <para>A cancellation throws <see cref="OperationCanceledException"/> instead of returning <see langword="false"/>.</para>
    /// <para>If this method is called for several converters concurrently and they share the same message callback, the callback must be thread safe.</para>
    /// </remarks>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns><see langword="true"/> if the conversion succeeded; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="InvalidOperationException"><see cref="IsConverted"/> is <see langword="true"/>.</exception>
    /// <exception cref="System.Xml.XmlException">The documentation input stream does not contain valid XML.</exception>
    /// <exception cref="NotSupportedException">The serialization of the updated code contract fails because of <see cref="ConverterOptions.JsonOptions"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
    public async Task<bool> ConvertAsync(CancellationToken cancellationToken = default)
    {
        if (IsConverted)
            throw new InvalidOperationException("The conversion has already been performed.");

        Reset();

        ContractReadResult ReadResult = await ReadContractAsync(cancellationToken).ConfigureAwait(false);

        if (!await CompleteStepAsync(CheckContract(ReadResult), cancellationToken).ConfigureAwait(false))
            return false;

        ConversionState State = new(ReadResult.Contract);
        using HashingStream Documentation = new(Inputs.DocumentationInputStream, cancellationToken);

        if (!await ParseDocumentationOrReportAsync(State, Documentation, cancellationToken).ConfigureAwait(false) ||
            !await CompleteStepAsync(CheckNoPendingMethod(State), cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        CloseUp(State, await Documentation.ReadToEndAndGetHashAsync().ConfigureAwait(false));
        await JsonSerializer.SerializeAsync(OutputStream, State.Contract, ReadResult.TypeInfo, cancellationToken).ConfigureAwait(false);
        OutputStream.Position = 0;

        IsConversionDone = true;
        return true;
    }

    private void Reset()
    {
        EncounteredPatternTable.Clear();
        MethodCount = 0;
        PropertyCount = 0;
        ConvertedPatternCount = 0;
        ConvertedMethodCount = 0;
        FullyConvertedMethodCount = 0;

        OutputStream.SetLength(0);
        OutputStream.Position = 0;
    }

    private bool CheckContract(ContractReadResult readResult)
    {
        return readResult.ErrorMessage.Length == 0
            ? readResult.Contract.IsValid || ReportError("The code contract is not valid.")
            : ReportError($"The code contract cannot be deserialized: {readResult.ErrorMessage}");
    }

    // The specification requires every failure to deserialize the code contract, including one due to the client options, to be reported as an error.
    // An OutOfMemoryException is not a conversion failure, and a cancellation is not reported: both propagate, as the specification allows.
    private async Task<ContractReadResult> ReadContractAsync(CancellationToken cancellationToken)
    {
        JsonTypeInfo TypeInfo = DataModelJsonContext.Default.AssemblyContract;

        try
        {
            TypeInfo = GetTypeInfo(Options.JsonOptions);

            return await JsonSerializer.DeserializeAsync(Inputs.CodeContractInputStream, TypeInfo, cancellationToken).ConfigureAwait(false) is AssemblyContract Deserialized
                ? new ContractReadResult(Deserialized, TypeInfo, string.Empty)
                : new ContractReadResult(AssemblyContract.Empty, TypeInfo, "The stream does not contain a code contract.");
        }
        catch (Exception args) when (args is not OutOfMemoryException && !IsCancellation(args, cancellationToken))
        {
            return new ContractReadResult(AssemblyContract.Empty, TypeInfo, args.Message);
        }
    }

    private static JsonTypeInfo GetTypeInfo(JsonSerializerOptions? jsonOptions)
    {
        if (jsonOptions is null)
            return DataModelJsonContext.Default.AssemblyContract;

        // Copy the client options so they are neither modified nor made read-only, and add the context unless they already use it.
        JsonSerializerOptions CombinedOptions = new(jsonOptions);

        if (!CombinedOptions.TypeInfoResolverChain.Contains(DataModelJsonContext.Default))
            CombinedOptions.TypeInfoResolverChain.Add(DataModelJsonContext.Default);

        return CombinedOptions.GetTypeInfo(typeof(AssemblyContract));
    }

    private void CloseUp(ConversionState state, string hash)
    {
        state.Contract = state.Contract with { Hash = hash };

        if (Options.Version.Length > 0)
            state.Contract = state.Contract with { Version = Options.Version };

        state.RemoveUndocumentedTypes();
        state.RemoveUndocumentedMethods();
        state.RemoveUndocumentedProperties();
    }

    private bool ReportError(string message)
    {
        _ = QueueMessage(LogLevel.Error, message);
        return false;
    }

    // Messages are produced by the synchronous parts of the conversion, and sent to the callback when the step that produced them is complete.
    private bool QueueMessage(LogLevel level, string message)
    {
        QueuedMessageList.Add((level, message));
        return true;
    }

    private async Task<bool> CompleteStepAsync(bool isSuccess, CancellationToken cancellationToken)
        => await SendQueuedMessagesAsync(cancellationToken).ConfigureAwait(false) && isSuccess;

    // The specification requires any exception thrown by the client callback during a conversion to be caught, except a cancellation.
    // An OutOfMemoryException is not a callback failure: it propagates, as the specification allows.
    private async Task<bool> SendQueuedMessagesAsync(CancellationToken cancellationToken)
    {
        try
        {
            foreach ((LogLevel Level, string Text) in QueuedMessageList)
                await MessageCallback(Level, Text, cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (Exception args) when (args is not OutOfMemoryException && !IsCancellation(args, cancellationToken))
        {
            return false;
        }
        finally
        {
            QueuedMessageList.Clear();
        }
    }

    private static bool IsCancellation(Exception exception, CancellationToken cancellationToken)
        => exception is OperationCanceledException && cancellationToken.IsCancellationRequested;
}
