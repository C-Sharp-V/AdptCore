namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using CSharpV.Models;

/// <summary>
/// Maps a type name to a list of full member names.
/// </summary>
internal sealed class MemberDictionary() : Dictionary<string, List<FullMemberName>>(StringComparer.Ordinal);
