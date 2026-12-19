namespace CSharpV.Adpt.Core;

using System;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using CSharpV.Adpt.Pattern;

/// <summary>
/// Represents the options of a conversion.
/// </summary>
[DebuggerDisplay("{Version,nq}")]
public sealed class ConverterOptions
{
    #region Init
    /// <summary>
    /// Gets the options with an empty version, no display of altered contracts, default JSON options, no known pattern, and the culture that is current when this instance is created.
    /// </summary>
    public static ConverterOptions Empty { get; } = new();
    #endregion

    #region Properties
    /// <summary>
    /// Gets the version that overrides the code contract version, or the empty string to keep it. The default is the empty string.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public string Version { get; init => field = value ?? throw new ArgumentNullException(nameof(value)); } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether a message is sent to the client for each added or altered type, method or property contract. The default is <see langword="false"/>.
    /// </summary>
    public bool DisplayAlteredContracts { get; init; }

    /// <summary>
    /// Gets the options used to deserialize and serialize the code contract, or <see langword="null"/> to use default options. The default is <see langword="null"/>.
    /// </summary>
    public JsonSerializerOptions? JsonOptions { get; init; }

    /// <summary>
    /// Gets the known patterns, used to convert exceptions to preconditions. The default is <see cref="PatternList.Empty"/>, with which no exception is converted.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public PatternList Patterns { get; init => field = value ?? throw new ArgumentNullException(nameof(value)); } = PatternList.Empty;

    /// <summary>
    /// Gets the culture used to format the numbers in the messages sent by <see cref="Converter.PrintPatternsAsync"/> and <see cref="Converter.PrintStatsAsync"/>. The default is <see cref="CultureInfo.CurrentCulture"/> when the options are created.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public CultureInfo Culture { get; init => field = value ?? throw new ArgumentNullException(nameof(value)); } = CultureInfo.CurrentCulture;
    #endregion
}
