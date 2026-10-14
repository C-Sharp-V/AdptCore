namespace CSharpV.Adpt.Core;

using System;
using System.IO;
using Microsoft.Extensions.Logging;

/// <summary>
/// Converts documentation to a code contract for one set of streams.
/// </summary>
public sealed class Converter : IDisposable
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
                       Action<LogLevel, string> messageCallback)
    {
        // The arguments are stored when the conversion is implemented.
        _ = documentationInputStream;
        _ = codeContractInputStream;
        _ = options;
        _ = messageCallback;
    }
    #endregion

    #region Properties
    /// <summary>
    /// Gets a value indicating whether <see cref="Convert"/> has been executed successfully.
    /// </summary>
    public bool IsConverted { get; private set; }

    /// <summary>
    /// Gets the stream that contains the updated code contract after <see cref="Convert"/> has been executed successfully.
    /// </summary>
    public Stream CodeContractOutputStream => OutputStream;
    #endregion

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
    public bool Convert()
        => throw new NotImplementedException();

    /// <summary>
    /// Sends the patterns encountered during the conversion to the client, the most frequent first.
    /// </summary>
    /// <param name="maxPatternToDisplay">The maximum number of patterns to send.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxPatternToDisplay"/> is negative.</exception>
    /// <exception cref="InvalidOperationException"><see cref="IsConverted"/> is <see langword="false"/>.</exception>
    public void PrintPatterns(int maxPatternToDisplay)
        => throw new NotImplementedException();

    /// <summary>
    /// Sends statistics about the conversion to the client.
    /// </summary>
    /// <exception cref="InvalidOperationException"><see cref="IsConverted"/> is <see langword="false"/>.</exception>
    public void PrintStats()
        => throw new NotImplementedException();

    /// <inheritdoc/>
    public void Dispose()
        => OutputStream.Dispose();

    private readonly MemoryStream OutputStream = new();
}
