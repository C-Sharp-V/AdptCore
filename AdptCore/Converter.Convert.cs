namespace CSharpV.Adpt.Core;

using System;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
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
    /// <item>A member name in the documentation input stream is not supported.</item>
    /// <item>The code contract input stream cannot be deserialized to a valid code contract.</item>
    /// <item>The message callback throws an exception.</item>
    /// </list>
    /// <para>If this method is called for several converters concurrently and they share the same message callback, the callback must be thread safe.</para>
    /// </remarks>
    /// <returns><see langword="true"/> if the conversion succeeded; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="InvalidOperationException"><see cref="IsConverted"/> is <see langword="true"/>.</exception>
    /// <exception cref="System.Xml.XmlException">The documentation input stream does not contain valid XML.</exception>
    /// <exception cref="NotSupportedException">The serialization of the updated code contract fails because of <see cref="ConverterOptions.JsonOptions"/>.</exception>
    public bool Convert()
    {
        if (IsConverted)
            throw new InvalidOperationException("The conversion has already been performed.");

        Reset();

        if (!TryReadContract(out AssemblyContract Contract, out JsonTypeInfo TypeInfo))
            return false;

        ConversionState State = new(Contract);

        if (!ParseDocumentationOrReport(State))
            return false;

        CloseUp(State);
        JsonSerializer.Serialize(OutputStream, State.Contract, TypeInfo);
        OutputStream.Position = 0;

        IsConversionDone = true;
        return true;
    }

    private void Reset()
    {
        EncounteredPatternTable.Clear();
        MethodCount = 0;
        ConvertedPatternCount = 0;
        ConvertedMethodCount = 0;
        FullyConvertedMethodCount = 0;

        Inputs.DocumentationInputStream.Position = 0;
        OutputStream.SetLength(0);
        OutputStream.Position = 0;
    }

    private bool TryReadContract(out AssemblyContract contract, out JsonTypeInfo typeInfo)
    {
        return TryDeserializeContract(out contract, out typeInfo, out string ErrorMessage)
            ? contract.IsValid || ReportError("The code contract is not valid.")
            : ReportError($"The code contract cannot be deserialized: {ErrorMessage}");
    }

    // The specification requires every failure to deserialize the code contract, including one due to the client options, to be reported as an error.
    // An OutOfMemoryException is not a conversion failure: it propagates, as the specification allows.
    private bool TryDeserializeContract(out AssemblyContract contract, out JsonTypeInfo typeInfo, out string errorMessage)
    {
        contract = EmptyContract;
        typeInfo = DataModelJsonContext.Default.AssemblyContract;
        errorMessage = string.Empty;

        try
        {
            typeInfo = GetTypeInfo(Options.JsonOptions);

            if (JsonSerializer.Deserialize(Inputs.CodeContractInputStream, typeInfo) is AssemblyContract Deserialized)
            {
                contract = Deserialized;
                return true;
            }

            errorMessage = "The stream does not contain a code contract.";
            return false;
        }
        catch (Exception args) when (args is not OutOfMemoryException)
        {
            errorMessage = args.Message;
            return false;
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

    private void CloseUp(ConversionState state)
    {
        Inputs.DocumentationInputStream.Position = 0;
        string Hash = Base64Url.EncodeToString(SHA256.HashData(Inputs.DocumentationInputStream));

        state.Contract = state.Contract with { Hash = Hash };

        if (Options.Version.Length > 0)
            state.Contract = state.Contract with { Version = Options.Version };

        state.RemoveUndocumentedTypes();
        state.RemoveUndocumentedMethods();
    }

    private bool ReportError(string message)
    {
        _ = TryNotify(LogLevel.Error, message);
        return false;
    }

    // The specification requires any exception thrown by the client callback during a conversion to be caught.
    // An OutOfMemoryException is not a callback failure: it propagates, as the specification allows.
    private bool TryNotify(LogLevel level, string message)
    {
        try
        {
            MessageCallback(level, message);
            return true;
        }
        catch (Exception args) when (args is not OutOfMemoryException)
        {
            return false;
        }
    }

    private static readonly AssemblyContract EmptyContract = new(string.Empty, string.Empty, string.Empty, []);
}
