namespace CSharpV.Adpt.Core;

using System.Collections.Immutable;
using System.Linq;
using CSharpV.Models;

/// <summary>
/// Represents the contract elements of a valid <c>&lt;member&gt;</c> element, with the accessors that each element covers.
/// </summary>
internal sealed record DocumentedContent
{
    #region Init
    /// <summary>
    /// Gets the content with no parameter, no exception and no condition.
    /// </summary>
    public static DocumentedContent Empty { get; } = new();
    #endregion

    #region Properties
    /// <summary>
    /// Gets the parameter names, in documentation order. The default is an empty collection.
    /// </summary>
    public ImmutableArray<string> Parameters { get; init; } = [];

    /// <summary>
    /// Gets the supported exceptions, in documentation order. The default is an empty collection.
    /// </summary>
    public ImmutableArray<CoveredItem<DocumentedException>> Exceptions { get; init; } = [];

    /// <summary>
    /// Gets the preconditions declared with <c>&lt;precondition&gt;</c> elements, in documentation order. The default is an empty collection.
    /// </summary>
    public ImmutableArray<CoveredItem<Precondition>> DeclaredPreconditions { get; init; } = [];

    /// <summary>
    /// Gets the postconditions declared with <c>&lt;postcondition&gt;</c> elements, in documentation order. The default is an empty collection.
    /// </summary>
    public ImmutableArray<CoveredItem<Postcondition>> DeclaredPostconditions { get; init; } = [];

    /// <summary>
    /// Gets the accessors declared not to throw, with a <c>&lt;nothrow&gt;</c> element. The default is <see cref="Accessors.None"/>.
    /// </summary>
    public Accessors NoThrowAccessors { get; init; }

    /// <summary>
    /// Gets the accessors declared to throw an exception other than those of their preconditions, with an <c>&lt;exception&gt;</c> element. The default is <see cref="Accessors.None"/>.
    /// </summary>
    public Accessors ThrowingAccessors { get; init; }
    #endregion

    /// <summary>
    /// Gets the declared preconditions of the elements that cover an accessor.
    /// </summary>
    /// <param name="accessor">The accessor.</param>
    /// <returns>The declared preconditions, in documentation order.</returns>
    public ImmutableArray<Precondition> GetDeclaredPreconditions(Accessors accessor)
        => [.. DeclaredPreconditions.Where(p => p.Accessors.HasFlag(accessor)).Select(p => p.Item)];

    /// <summary>
    /// Gets the declared postconditions of the elements that cover an accessor.
    /// </summary>
    /// <param name="accessor">The accessor.</param>
    /// <returns>The declared postconditions, in documentation order.</returns>
    public ImmutableArray<Postcondition> GetDeclaredPostconditions(Accessors accessor)
        => [.. DeclaredPostconditions.Where(p => p.Accessors.HasFlag(accessor)).Select(p => p.Item)];
}
