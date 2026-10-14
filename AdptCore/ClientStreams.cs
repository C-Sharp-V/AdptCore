namespace CSharpV.Adpt.Core;

using System.IO;

/// <summary>
/// Holds the input streams of a conversion. They belong to the client, who disposes of them.
/// </summary>
/// <param name="DocumentationInputStream">The stream containing data from the documentation file.</param>
/// <param name="CodeContractInputStream">The stream containing data from the code contract file.</param>
internal sealed record ClientStreams(Stream DocumentationInputStream, Stream CodeContractInputStream);
