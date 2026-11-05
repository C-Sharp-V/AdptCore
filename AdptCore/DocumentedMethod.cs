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
    /// Gets the preconditions declared with <c>&lt;precondition&gt;</c> elements, in documentation order. The default is an empty collection.
    /// </summary>
    public ImmutableArray<Precondition> DeclaredPreconditions { get; init; } = [];

    /// <summary>
    /// Gets the postconditions declared with <c>&lt;postcondition&gt;</c> elements, in documentation order. The default is an empty collection.
    /// </summary>
    public ImmutableArray<Postcondition> DeclaredPostconditions { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether the method is declared not to throw, with a <c>&lt;nothrow&gt;</c> element. The default is <see langword="false"/>.
    /// </summary>
    public bool IsDeclaredNotToThrow { get; init; }

    /// <summary>
    /// Gets a value indicating whether the method is declared to throw an exception other than those of its preconditions, with an <c>&lt;exception&gt;</c> element. The default is <see langword="false"/>.
    /// </summary>
    public bool IsDeclaredToThrow { get; init; }

    /// <summary>
    /// Gets the inherited method signature, <see cref="FullMemberName.Empty"/> if the documentation is inherited from a method that is not named, or <see langword="null"/> if the documentation is explicit. The default is <see langword="null"/>.
    /// </summary>
    public FullMemberName? InheritDoc { get; init; }

    /// <summary>
    /// Gets the receiver name of an instance member of an extension block. The default is the empty string, for a method without receiver.
    /// </summary>
    public string Receiver { get; init; } = string.Empty;

    /// <summary>
    /// Gets the name of the extension member that the documentation is inherited from, for an implementation method. The default is the empty string.
    /// </summary>
    public string ExtensionMemberName { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the method is an accessor of an extension property. The default is <see langword="false"/>.
    /// </summary>
    public bool IsExtensionPropertyAccessor { get; init; }

    /// <summary>
    /// Gets a value indicating whether the documentation is inherited from a member that is not a method, such as a property. The default is <see langword="false"/>.
    /// </summary>
    public bool IsInheritedFromNonMethod { get; init; }
    #endregion
}
