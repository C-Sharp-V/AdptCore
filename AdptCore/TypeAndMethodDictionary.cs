namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;

/// <summary>
/// Maps a namespace name to a <see cref="MethodDictionary"/>.
/// </summary>
internal sealed class TypeAndMethodDictionary() : Dictionary<string, MethodDictionary>(StringComparer.Ordinal);
