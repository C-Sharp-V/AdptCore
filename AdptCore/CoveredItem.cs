namespace CSharpV.Adpt.Core;

/// <summary>
/// Represents an item obtained from a documentation element, with the accessors that the element covers.
/// </summary>
/// <typeparam name="T">The type of the item.</typeparam>
/// <param name="Item">The item.</param>
/// <param name="Accessors">The accessors that the element covers. For a method, <see cref="Accessors.Both"/>.</param>
internal sealed record CoveredItem<T>(T Item, Accessors Accessors);
