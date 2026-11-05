namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;

/// <summary>
/// Maps a namespace name to a <see cref="MemberDictionary"/>.
/// </summary>
internal sealed class TypeAndMemberDictionary() : Dictionary<string, MemberDictionary>(StringComparer.Ordinal);
