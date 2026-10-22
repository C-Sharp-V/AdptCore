namespace CSharpV.Adpt.Core.Test;

using System;
using System.Globalization;

// Writes each integer between angle brackets, since no culture formats a non-negative integer differently.
internal sealed class MarkingCulture() : CultureInfo(InvariantCulture.Name), ICustomFormatter
{
    public override object? GetFormat(Type? formatType)
        => formatType == typeof(ICustomFormatter) ? this : base.GetFormat(formatType);

    public string Format(string? format, object? arg, IFormatProvider? formatProvider)
        => arg is int ? string.Create(InvariantCulture, $"<{arg}>") : string.Create(InvariantCulture, $"{arg}");
}
