namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using CSharpV.Models;

/// <summary>
/// Maps a type name to a list of full method names.
/// </summary>
internal sealed class MethodDictionary() : Dictionary<string, List<FullMethodName>>(StringComparer.Ordinal);
