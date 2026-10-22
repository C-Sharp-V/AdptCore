namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Represents the content of a pattern file, as read from the file.
/// </summary>
[DebuggerDisplay("{FormatVersion,nq}")]
public sealed class PatternFile
{
    #region Init
    /// <summary>
    /// Gets the content with an empty format version and no entry.
    /// </summary>
    public static PatternFile Empty { get; } = new();

    /// <summary>
    /// Reads a pattern file from a stream, without checking the values of its entries.
    /// </summary>
    /// <param name="stream">The stream, read from its current position to its end. It does not have to be seekable, and is not disposed.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The content of the pattern file.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
    /// <exception cref="JsonException">The content is not valid JSON, does not follow the format of a pattern file, or its format version is not supported.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    public static async Task<PatternFile> LoadAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        PatternFile Content = await JsonSerializer.DeserializeAsync(stream, PatternJsonContext.Default.PatternFile, cancellationToken).ConfigureAwait(false) ??
                              throw new JsonException("The pattern file is null.");

        if (Content.FormatVersion != SupportedFormatVersion)
            throw new JsonException($"Unsupported pattern file format version '{Content.FormatVersion}'.");

        // System.Text.Json does not apply nullable annotations to the items of a collection.
        return TryFindNullEntry(Content.Patterns, out int Index)
            ? throw new JsonException(NullEntryMessage(Index))
            : Content;
    }
    #endregion

    #region Properties
    /// <summary>
    /// Gets the format version. The default is the empty string.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    [JsonRequired]
    public string FormatVersion { get; init => field = value ?? throw new ArgumentNullException(nameof(value)); } = string.Empty;

    /// <summary>
    /// Gets the entries. The default is an empty array, and a default array is replaced with an empty array.
    /// </summary>
    [JsonRequired]
    public ImmutableArray<PatternEntry> Patterns { get; init => field = value.IsDefault ? [] : value; } = [];
    #endregion

    /// <summary>
    /// Gets the message of a <see langword="null"/> entry.
    /// </summary>
    /// <param name="index">The index of the entry.</param>
    /// <returns>The message.</returns>
    internal static string NullEntryMessage(int index)
        => PatternList.ProblemMessage(index, "the entry is null.");

    private static bool TryFindNullEntry(ImmutableArray<PatternEntry> patterns, out int index)
    {
        for (index = 0; index < patterns.Length; index++)
            if (patterns[index] is null)
                return true;

        return false;
    }

    private const string SupportedFormatVersion = "1.0";
}
