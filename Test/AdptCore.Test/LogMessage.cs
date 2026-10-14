namespace CSharpV.Adpt.Core.Test;

using System.Diagnostics;
using Microsoft.Extensions.Logging;

[DebuggerDisplay("{Level}: {Text,nq}")]
internal sealed record LogMessage(LogLevel Level, string Text);
