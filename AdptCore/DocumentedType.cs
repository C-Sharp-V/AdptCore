namespace CSharpV.Adpt.Core;

using System.Diagnostics;

/// <summary>
/// Represents a type read from a <c>&lt;member&gt;</c> element of the documentation.
/// </summary>
[DebuggerDisplay("{Namespace,nq}.{TypeName,nq}")]
internal sealed record DocumentedType
{
    #region Properties
    /// <summary>
    /// Gets the namespace name. The default is the empty string.
    /// </summary>
    public string Namespace { get; init; } = string.Empty;

    /// <summary>
    /// Gets the type name, including the types that contain it. The default is the empty string.
    /// </summary>
    public string TypeName { get; init; } = string.Empty;

    /// <summary>
    /// Gets the total number of type parameters of the type and of the types that contain it. The default is zero.
    /// </summary>
    public int TypeParameterCount { get; init; }
    #endregion
}
