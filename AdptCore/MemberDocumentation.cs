namespace CSharpV.Adpt.Core;

using System.Collections.Immutable;
using CSharpV.Models;

/// <summary>
/// Represents what the documentation states about a method or an accessor, ready to be merged with its member contract.
/// </summary>
internal sealed record MemberDocumentation
{
    #region Init
    /// <summary>
    /// Gets the documentation that states nothing.
    /// </summary>
    public static MemberDocumentation Empty { get; } = new();
    #endregion

    #region Properties
    /// <summary>
    /// Gets the generated preconditions: the declared preconditions, followed by those converted from exceptions. The default is an empty collection.
    /// </summary>
    public ImmutableArray<Precondition> GeneratedPreconditions { get; init; } = [];

    /// <summary>
    /// Gets the declared postconditions. The default is an empty collection.
    /// </summary>
    public ImmutableArray<Postcondition> DeclaredPostconditions { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether the member is declared not to throw. The default is <see langword="false"/>.
    /// </summary>
    public bool IsDeclaredNotToThrow { get; init; }

    /// <summary>
    /// Gets a value indicating whether the member is declared to throw an exception other than those of its preconditions. The default is <see langword="false"/>.
    /// </summary>
    public bool IsDeclaredToThrow { get; init; }
    #endregion
}
