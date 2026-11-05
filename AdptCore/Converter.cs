namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

/// <summary>
/// Converts documentation to a code contract for one set of streams.
/// </summary>
public sealed partial class Converter : IDisposable
{
    #region Init
    /// <summary>
    /// Initializes a new instance of the <see cref="Converter"/> class.
    /// </summary>
    /// <param name="documentationInputStream">The stream containing data from the documentation file.</param>
    /// <param name="codeContractInputStream">The stream containing data from the code contract file.</param>
    /// <param name="options">The options of the conversion.</param>
    /// <param name="messageCallback">The callback that receives messages sent during the conversion.</param>
    internal Converter(Stream documentationInputStream,
                       Stream codeContractInputStream,
                       ConverterOptions options,
                       Func<LogLevel, string, CancellationToken, Task> messageCallback)
    {
        Inputs = new ClientStreams(documentationInputStream, codeContractInputStream);
        Options = options;
        MessageCallback = messageCallback;
    }
    #endregion

    #region Properties
    /// <summary>
    /// Gets a value indicating whether <see cref="ConvertAsync"/> has been executed successfully.
    /// </summary>
    public bool IsConverted => IsConversionDone;

    /// <summary>
    /// Gets the stream that contains the updated code contract after <see cref="ConvertAsync"/> has been executed successfully.
    /// </summary>
    public Stream CodeContractOutputStream => OutputStream;
    #endregion

    /// <inheritdoc/>
    public void Dispose()
        => OutputStream.Dispose();

    private readonly ClientStreams Inputs;
    private readonly ConverterOptions Options;
    private readonly Func<LogLevel, string, CancellationToken, Task> MessageCallback;
    private readonly List<(LogLevel Level, string Text)> QueuedMessageList = [];
    private readonly MemoryStream OutputStream = new();
    private readonly Dictionary<string, int> EncounteredPatternTable = new(StringComparer.Ordinal);
    private volatile bool IsConversionDone;
    private int MethodCount;
    private int PropertyCount;
    private int ConvertedPatternCount;
    private int ConvertedMethodCount;
    private int FullyConvertedMethodCount;
}
