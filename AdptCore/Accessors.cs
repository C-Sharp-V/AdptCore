namespace CSharpV.Adpt.Core;

using System;

/// <summary>
/// Represents the accessors of a property that a documentation element covers.
/// </summary>
[Flags]
internal enum Accessors
{
    /// <summary>
    /// No accessor.
    /// </summary>
    None = 0,

    /// <summary>
    /// The <c>get</c> accessor.
    /// </summary>
    Getter = 1,

    /// <summary>
    /// The <c>set</c> or <c>init</c> accessor.
    /// </summary>
    Setter = 2,

    /// <summary>
    /// The getter and the setter. This is also the value of every element of a method.
    /// </summary>
    Both = Getter | Setter,
}
