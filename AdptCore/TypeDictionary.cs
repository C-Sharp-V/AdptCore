namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;

/// <summary>
/// Maps a namespace name to a list of type names.
/// </summary>
internal sealed class TypeDictionary() : Dictionary<string, List<string>>(StringComparer.Ordinal);
