namespace CSharpV.Adpt.Core.Test;

using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using CSharpV.Models;

internal sealed class FaultyContractConverter(Exception? readException) : JsonConverter<AssemblyContract>
{
    public override AssemblyContract? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => readException is null
            ? JsonSerializer.Deserialize(ref reader, DataModelJsonContext.Default.AssemblyContract)
            : throw readException;

    public override void Write(Utf8JsonWriter writer, AssemblyContract value, JsonSerializerOptions options)
        => throw new NotSupportedException("Write failure.");
}
