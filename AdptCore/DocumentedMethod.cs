namespace CSharpV.Adpt.Core;

using System.Collections.Immutable;
using CSharpV.Models;

/// <summary>
/// Represents the content of a valid <c>&lt;member&gt;</c> element for a method.
/// </summary>
internal sealed record DocumentedMethod
{
    #region Init
    /// <summary>
    /// Gets the method with no parameter, no exception and no inherited documentation.
    /// </summary>
    public static DocumentedMethod Empty { get; } = new();
    #endregion

    #region Properties
    /// <summary>
    /// Gets the parameter names, in documentation order. The default is an empty collection.
    /// </summary>
    public ImmutableArray<string> Parameters { get; init; } = [];

    /// <summary>
    /// Gets the supported exceptions, in documentation order. The default is an empty collection.
    /// </summary>
    public ImmutableArray<DocumentedException> Exceptions { get; init; } = [];

    /// <summary>
    /// Gets the inherited method signature, <see cref="FullMethodName.Empty"/> if the documentation is inherited from a method that is not named, or <see langword="null"/> if the documentation is explicit. The default is <see langword="null"/>.
    /// </summary>
    public FullMethodName? InheritDoc { get; init; }
    #endregion
}
