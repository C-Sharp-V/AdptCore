namespace CSharpV.Adpt.Core;

using CSharpV.Models;

/// <summary>
/// Represents the content of a valid <c>&lt;member&gt;</c> element for a property or an indexer.
/// </summary>
internal sealed record DocumentedProperty
{
    #region Init
    /// <summary>
    /// Gets the property with no contract element and no inherited documentation.
    /// </summary>
    public static DocumentedProperty Empty { get; } = new();
    #endregion

    #region Properties
    /// <summary>
    /// Gets the contract elements. The default is <see cref="DocumentedContent.Empty"/>.
    /// </summary>
    public DocumentedContent Content { get; init; } = DocumentedContent.Empty;

    /// <summary>
    /// Gets the inherited member name, <see cref="FullMemberName.Empty"/> if the documentation is inherited from a member that is not named, or <see langword="null"/> if the documentation is explicit. The default is <see langword="null"/>.
    /// </summary>
    public FullMemberName? InheritDoc { get; init; }

    /// <summary>
    /// Gets a value indicating whether the documentation is inherited from a member that is not a property, such as a method. The default is <see langword="false"/>.
    /// </summary>
    public bool IsInheritedFromNonProperty { get; init; }
    #endregion
}
