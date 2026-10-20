namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;

/// <summary>
/// Maps a type full name to the type read from the documentation.
/// </summary>
internal sealed class DocumentedTypeDictionary() : Dictionary<string, DocumentedType>(StringComparer.Ordinal);
