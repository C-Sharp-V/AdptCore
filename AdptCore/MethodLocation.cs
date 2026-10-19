namespace CSharpV.Adpt.Core;

using System.Diagnostics;

/// <summary>
/// Represents the namespace, type and signature that locate a method in the code contract.
/// </summary>
[DebuggerDisplay("{TypeFullName,nq}.{Signature,nq}")]
internal sealed record MethodLocation
{
    #region Init
    /// <summary>
    /// Gets the location with an empty namespace, type and signature.
    /// </summary>
    public static MethodLocation Empty { get; } = new();
    #endregion

    #region Properties
    /// <summary>
    /// Gets the namespace name. The default is the empty string.
    /// </summary>
    public string Namespace { get; init; } = string.Empty;

    /// <summary>
    /// Gets the type name. The default is the empty string.
    /// </summary>
    public string TypeName { get; init; } = string.Empty;

    /// <summary>
    /// Gets the type full name. The default is the empty string.
    /// </summary>
    public string TypeFullName { get; init; } = string.Empty;

    /// <summary>
    /// Gets the method signature. The default is the empty string.
    /// </summary>
    public string Signature { get; init; } = string.Empty;
    #endregion
}
