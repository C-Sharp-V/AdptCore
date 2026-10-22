namespace CSharpV.Adpt.Core;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Provides the metadata used to read pattern files.
/// </summary>
[JsonSourceGenerationOptions(AllowDuplicateProperties = false,
                             AllowTrailingCommas = true,
                             ReadCommentHandling = JsonCommentHandling.Skip,
                             RespectNullableAnnotations = true,
                             UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(PatternFile))]
internal sealed partial class PatternJsonContext : JsonSerializerContext;
