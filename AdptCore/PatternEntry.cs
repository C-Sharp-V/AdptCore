namespace CSharpV.Adpt.Core;

using System;
using System.Diagnostics;
using System.Text.Json.Serialization;

/// <summary>
/// Represents an entry of a pattern file: a pattern and its condition, as read from the file.
/// </summary>
[DebuggerDisplay("{Pattern,nq}")]
public sealed class PatternEntry
{
    #region Properties
    /// <summary>
    /// Gets the pattern, not normalized. The default is the empty string.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    [JsonRequired]
    public string Pattern { get; init => field = value ?? throw new ArgumentNullException(nameof(value)); } = string.Empty;

    /// <summary>
    /// Gets the condition, not normalized. The default is the empty string.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    [JsonRequired]
    public string Condition { get; init => field = value ?? throw new ArgumentNullException(nameof(value)); } = string.Empty;
    #endregion
}
