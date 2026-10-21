namespace CSharpV.Adpt.Core;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

/// <summary>
/// Creates instances of the <see cref="Converter"/> class.
/// </summary>
public static class ConverterFactory
{
    /// <summary>
    /// Creates a converter for one set of streams.
    /// </summary>
    /// <param name="documentationInputStream">The stream containing data from the documentation file. It does not have to be seekable, and is read once, from its current position to its end.</param>
    /// <param name="codeContractInputStream">The stream containing data from the code contract file.</param>
    /// <param name="options">The options of the conversion.</param>
    /// <param name="messageCallback">The callback that receives messages sent during the conversion, with the cancellation token of the method that sends them.</param>
    /// <returns>The new converter.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="documentationInputStream"/>, <paramref name="codeContractInputStream"/>, <paramref name="options"/> or <paramref name="messageCallback"/> is <see langword="null"/>.</exception>
    public static Converter Create(Stream documentationInputStream,
                                   Stream codeContractInputStream,
                                   ConverterOptions options,
                                   Func<LogLevel, string, CancellationToken, Task> messageCallback)
    {
        ArgumentNullException.ThrowIfNull(documentationInputStream);
        ArgumentNullException.ThrowIfNull(codeContractInputStream);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(messageCallback);

        return new Converter(documentationInputStream, codeContractInputStream, options, messageCallback);
    }
}
