namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.IO;

internal static class DocumentationBuilder
{
    public const string AssemblyName = "TestAssembly";
    public const string DefaultAssembly = $"<assembly><name>{AssemblyName}</name></assembly>";
    public const string ArgumentCref = "T:System.ArgumentException";
    public const string ArgumentNullCref = "T:System.ArgumentNullException";
    public const string ArgumentOutOfRangeCref = "T:System.ArgumentOutOfRangeException";
    public const string InvalidOperationCref = "T:System.InvalidOperationException";
    public const string NoThrowTag = "<nothrow/>";

    public static string Build(params IEnumerable<string> members)
        => BuildWithAssembly(DefaultAssembly, members);

    public static string BuildWithAssembly(string assembly, params IEnumerable<string> members)
        => $"""
            <?xml version="1.0"?>
            <doc>
            {assembly}
            <members>
            {string.Join(Environment.NewLine, members)}
            </members>
            </doc>
            """;

    public static MemoryStream CreateStream(params IEnumerable<string> members)
        => Sample.ToStream(Build(members));

    public static string TypeMember(string fullName, params IEnumerable<string> children)
        => $"""<member name="T:{fullName}"><summary>Type.</summary>{string.Concat(children)}</member>""";

    public static string MethodMember(string fullName, params IEnumerable<string> children)
        => $"""<member name="M:{fullName}"><summary>Method.</summary>{string.Concat(children)}</member>""";

    public static string PropertyMember(string fullName, params IEnumerable<string> children)
        => $"""<member name="P:{fullName}"><summary>Property.</summary>{string.Concat(children)}</member>""";

    // Adds the attribute right after the name of the element, as in <nothrow accessor="get"/>.
    public static string OnAccessor(string accessor, string tag)
    {
        int NameEnd = tag.IndexOfAny([' ', '/', '>'], 1);
        return $"""{tag[..NameEnd]} accessor="{accessor}"{tag[NameEnd..]}""";
    }

    public static string Param(string name)
        => $"""<param name="{name}">Parameter.</param>""";

    public static string ExceptionTag(string cref, string description)
        => $"""<exception cref="{cref}">{description}</exception>""";

    public static string InheritDocTag(string cref)
        => $"""<inheritdoc cref="{cref}"/>""";

    public static string PreconditionTag(string exceptionCref, string condition, string description)
        => $"""<precondition cref="{exceptionCref}" condition="{EscapeAttribute(condition)}">{description}</precondition>""";

    public static string PostconditionTag(string condition, string description)
        => $"""<postcondition condition="{EscapeAttribute(condition)}">{description}</postcondition>""";

    public static string InvariantTag(string condition, string description)
        => $"""<invariant condition="{EscapeAttribute(condition)}">{description}</invariant>""";

    // Conditions are C# expressions, which can contain characters that XML escapes in attributes.
    private static string EscapeAttribute(string value)
        => value.Replace("&", "&amp;", StringComparison.Ordinal)
                .Replace("<", "&lt;", StringComparison.Ordinal)
                .Replace(">", "&gt;", StringComparison.Ordinal)
                .Replace("\"", "&quot;", StringComparison.Ordinal);
}
