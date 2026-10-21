namespace CSharpV.Adpt.Core;

using System.Diagnostics;
using System.Text.Json.Serialization.Metadata;
using CSharpV.Models;

/// <summary>
/// Holds the result of reading the code contract input stream.
/// </summary>
/// <param name="Contract">The deserialized code contract, or <see cref="AssemblyContract.Empty"/> if it cannot be deserialized.</param>
/// <param name="TypeInfo">The type information used to deserialize the code contract, and to serialize the updated one.</param>
/// <param name="ErrorMessage">The reason why the code contract cannot be deserialized, or the empty string if it is deserialized.</param>
[DebuggerDisplay("{ErrorMessage,nq}")]
internal sealed record ContractReadResult(AssemblyContract Contract, JsonTypeInfo TypeInfo, string ErrorMessage);
