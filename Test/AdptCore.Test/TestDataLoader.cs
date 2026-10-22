namespace CSharpV.Adpt.Core.Test;

using System.IO;

internal static class TestDataLoader
{
    public const string RealisticDocumentation = "Realistic.xml";
    public const string RealisticContract = "Realistic.contract.json";
    public const string RealisticExpected = "Realistic.expected.json";
    public const string ExtensionsDocumentation = "Extensions.xml";
    public const string Patterns = "Patterns.json";

    public static MemoryStream Load(string name)
    {
        using Stream Resource = typeof(TestDataLoader).Assembly.GetManifestResourceStream($"TestData.{name}")
                                ?? throw new FileNotFoundException($"Embedded test data '{name}' not found.", name);
        MemoryStream Copy = new();

        Resource.CopyTo(Copy);
        Copy.Position = 0;
        return Copy;
    }
}
