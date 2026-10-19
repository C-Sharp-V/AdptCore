namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;

/// <summary>
/// Maps the name of an extension member to the list of implementation methods that inherit its documentation.
/// </summary>
internal sealed class PendingMethodDictionary() : Dictionary<string, List<PendingMethod>>(StringComparer.Ordinal);
