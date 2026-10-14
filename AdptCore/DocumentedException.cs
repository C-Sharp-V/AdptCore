namespace CSharpV.Adpt.Core;

using System.Diagnostics;
using CSharpV.Models;

/// <summary>
/// Represents a supported <c>&lt;exception&gt;</c> element of a documented method.
/// </summary>
[DebuggerDisplay("{Type.TypeName,nq}: {Description,nq}")]
internal sealed record DocumentedException
{
    #region Init
    /// <summary>
    /// Gets the exception with an empty type and an empty description.
    /// </summary>
    public static DocumentedException Empty { get; } = new();
    #endregion

    #region Properties
    /// <summary>
    /// Gets the exception type. The default has an empty namespace and type name.
    /// </summary>
    public FullTypeName Type { get; init; } = new(string.Empty, string.Empty);

    /// <summary>
    /// Gets the exception description, trimmed. The default is the empty string.
    /// </summary>
    public string Description { get; init; } = string.Empty;
    #endregion
}
