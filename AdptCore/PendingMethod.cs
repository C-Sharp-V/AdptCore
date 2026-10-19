namespace CSharpV.Adpt.Core;

/// <summary>
/// Represents an implementation method of an extension block, waiting for the skeleton member that holds its documentation.
/// </summary>
internal sealed record PendingMethod
{
    #region Properties
    /// <summary>
    /// Gets the location of the implementation method. The default is <see cref="MethodLocation.Empty"/>.
    /// </summary>
    public MethodLocation Location { get; init; } = MethodLocation.Empty;

    /// <summary>
    /// Gets the number of parameters of the implementation method, including the receiver of an instance member. The default is zero.
    /// </summary>
    public int ParameterCount { get; init; }
    #endregion
}
