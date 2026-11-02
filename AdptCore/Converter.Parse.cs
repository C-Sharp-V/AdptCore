namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using CSharpV.Models;
using Microsoft.Extensions.Logging;

/// <content>
/// Contains the parsing of the documentation.
/// </content>
public sealed partial class Converter
{
    private async Task<bool> ParseDocumentationOrReportAsync(ConversionState state, Stream documentation, CancellationToken cancellationToken)
    {
        Task<bool> Parsing = ParseDocumentationAsync(state, documentation, cancellationToken);

        try
        {
            return await Parsing.ConfigureAwait(false);
        }
        catch (Exception args) when (!IsCancellation(args, cancellationToken))
        {
            _ = ReportError($"The documentation cannot be read: {args.Message}");
        }

        // A failure of the callback here is discarded: the original exception is the one rethrown, by awaiting the faulted task again.
        _ = await SendQueuedMessagesAsync(cancellationToken).ConfigureAwait(false);
        return await Parsing.ConfigureAwait(false);
    }

    private async Task<bool> ParseDocumentationAsync(ConversionState state, Stream documentation, CancellationToken cancellationToken)
    {
        using XmlReader Reader = XmlReader.Create(documentation, ReaderSettings);
        bool IsSuccess = true;

        _ = await Reader.ReadAsync().ConfigureAwait(false);

        while (IsSuccess && !Reader.EOF)
        {
            if (IsElement(Reader, AssemblyElementName))
            {
                XElement Assembly = await ReadElementAsync(Reader, cancellationToken).ConfigureAwait(false);
                IsSuccess = await CompleteStepAsync(ParseAssembly(state, Assembly), cancellationToken).ConfigureAwait(false);
            }
            else if (IsElement(Reader, MembersElementName))
            {
                IsSuccess = await ParseMembersAsync(state, Reader, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                _ = await Reader.ReadAsync().ConfigureAwait(false);
            }
        }

        return IsSuccess;
    }

    private static bool IsElement(XmlReader reader, string name)
        => reader.NodeType == XmlNodeType.Element && reader.Name == name;

    // Reads the element the reader is on, and moves the reader to the node that follows it.
    private static async Task<XElement> ReadElementAsync(XmlReader reader, CancellationToken cancellationToken)
    {
        XElement Element = await LoadSubtreeAsync(reader, cancellationToken).ConfigureAwait(false);

        _ = await reader.ReadAsync().ConfigureAwait(false);
        return Element;
    }

    private static async Task<XElement> LoadSubtreeAsync(XmlReader reader, CancellationToken cancellationToken)
    {
        using XmlReader Subtree = reader.ReadSubtree();
        return await XElement.LoadAsync(Subtree, LoadOptions.None, cancellationToken).ConfigureAwait(false);
    }

    private bool ParseAssembly(ConversionState state, XElement assembly)
    {
        XElement[] NameList = [.. assembly.Elements(NameElementName)];

        if (NameList.Length != 1 || NameList[0].HasElements || NameList[0].Value.Length == 0)
            return ReportError("The <assembly> element must contain exactly one <name> element, with a name and no child element.");

        state.Contract = state.Contract with { Name = NameList[0].Value };
        return true;
    }

    private async Task<bool> ParseMembersAsync(ConversionState state, XmlReader reader, CancellationToken cancellationToken)
    {
        if (reader.IsEmptyElement)
        {
            _ = await reader.ReadAsync().ConfigureAwait(false);
            return true;
        }

        bool IsSuccess = true;

        _ = await reader.ReadAsync().ConfigureAwait(false);

        // Every child element is read or skipped whole, so the only end element the loop meets is the one of <members>.
        while (IsSuccess && !reader.EOF && reader.NodeType != XmlNodeType.EndElement)
        {
            if (IsElement(reader, MemberElementName))
            {
                XElement Member = await ReadElementAsync(reader, cancellationToken).ConfigureAwait(false);
                IsSuccess = await CompleteStepAsync(ParseMember(state, Member), cancellationToken).ConfigureAwait(false);
            }
            else if (reader.NodeType == XmlNodeType.Element)
            {
                await reader.SkipAsync().ConfigureAwait(false);
            }
            else
            {
                _ = await reader.ReadAsync().ConfigureAwait(false);
            }
        }

        return IsSuccess;
    }

    private bool ParseMember(ConversionState state, XElement member)
    {
        string Name = member.Attribute(NameAttributeName)?.Value ?? string.Empty;

        if (Name.Length < 3 || Name[1] != ':')
            return ReportError($"Invalid member name '{Name}'.");

        string Content = Name[2..];

        return Name[0] switch
        {
            'T' => ParseType(state, Content, member),
            'M' => ParseMethod(state, Content, member),
            _ => true,
        };
    }

    private bool ParseType(ConversionState state, string typeFullName, XElement member)
    {
        // A marker type follows all the members of its static class, including nested types: it can belong to any documented type.
        if (state.TryFindDeclaringType(typeFullName, out string MarkerTypeFullName) &&
            TryParseMarkerName(MarkerTypeFullName, typeFullName, out string GroupingName))
        {
            return ParseMarker(state, typeFullName, GroupingName, member);
        }

        if (!StringFormatHelper.TryParseDeclaringTypeSignature(typeFullName, out (string NamespaceQualifiedName, ImmutableArray<TypeSegment> Segments, int GenericParameterCount) Parts))
            return ReportError($"Unsupported type name '{typeFullName}'.");

        string TypeName = StringFormatHelper.ToTypeName(Parts.Segments.AsSpan());

        state.AddDocumentedType(Parts.NamespaceQualifiedName, TypeName, Parts.GenericParameterCount, typeFullName);
        return true;
    }

    private bool ParseMethod(ConversionState state, string methodFullName, XElement member)
    {
        if (!TryGetMethodSignature(state, methodFullName, out string WrittenSignature))
        {
            Debug.Assert(WrittenSignature.Length == 0, "In case of error, the signature is empty.");
            return false;
        }

        if (WrittenSignature.StartsWith(GroupingPrefix, StringComparison.Ordinal))
            return ParseSkeleton(state, methodFullName, member);

        string Signature = NormalizeExplicitImplementationName(WrittenSignature);

        // A documentation file may contain names that no data model can represent without being invalid: the other methods are still converted.
        if (!TryParseSignature(Signature, state.TypeParameterCount, out int ParameterCount))
            return QueueMessage(LogLevel.Warning, $"Unsupported method signature in '{methodFullName}', the method is skipped.");

        if (!TryParseMethodContent(methodFullName, member, state.CurrentTypeFullName, isExtensionCrefAllowed: true, out DocumentedMethod Method))
            return false;

        if (Method.IsExtensionPropertyAccessor)
            return true;

        state.SetMethodDocumented(Signature);

        // The method may have a hand-written contract: it is kept, since the method is no longer undocumented.
        if (Method.IsInheritedFromNonMethod)
            return true;

        MethodCount++;
        MethodLocation Location = state.GetCurrentLocation(Signature);

        if (Method.ExtensionMemberName.Length == 0)
            return MergeMethod(state, Location, Method);

        state.AddPendingMethod(Method.ExtensionMemberName, new PendingMethod { Location = Location, ParameterCount = ParameterCount });
        return true;
    }

    // A nested type and its members are written between the members of the type that contains it, so the declaring type is not always the last type read.
    private bool TryGetMethodSignature(ConversionState state, string methodFullName, out string signature)
    {
        signature = string.Empty;

        if (!state.TrySetCurrentType(methodFullName))
            return ReportError($"Method '{methodFullName}' does not belong to a documented type.");

        signature = methodFullName[(state.CurrentTypeFullName.Length + 1)..];
        return true;
    }

    // The reference packs separate the type arguments of an implemented interface with '@', or put them in angle brackets, where the compiler writes ',' and curly brackets.
    // The parameters are left out, since '@' follows a parameter passed by reference, and so are names without '#', since they are not explicit implementations.
    private static string NormalizeExplicitImplementationName(string signature)
    {
        int NameLength = signature.IndexOf('(', StringComparison.Ordinal);

        // Stryker disable once Equality : a signature that starts with '(' is rejected whether or not it is normalized.
        if (NameLength < 0)
            NameLength = signature.Length;

        string Name = signature[..NameLength];

        if (!Name.Contains('#', StringComparison.Ordinal))
            return signature;

        string NormalizedName = Name.Replace('@', ',').Replace('<', '{').Replace('>', '}');
        return $"{NormalizedName}{signature[NameLength..]}";
    }

    private static bool TryParseSignature(string signature, int typeParameterCount, out int parameterCount)
    {
        parameterCount = 0;

        if (signature.Length == 0 ||
            !StringFormatHelper.TryParseMethodSignature(signature, typeParameterCount, out (string Identifier, int MethodGenericParameterCount, ImmutableArray<string> Parameters, string ReturnType) Parts))
        {
            return false;
        }

        parameterCount = Parts.Parameters.Length;
        return true;
    }

    private bool TryParseMethodContent(string methodFullName, XElement member, string typeFullName, bool isExtensionCrefAllowed, out DocumentedMethod method)
    {
        method = DocumentedMethod.Empty;

        XElement[] ParamList = [.. member.Elements(ParamElementName)];
        XElement[] ExceptionElementList = [.. member.Elements(ExceptionElementName)];
        XElement[] PreconditionElementList = [.. member.Elements(PreconditionElementName)];
        XElement[] PostconditionElementList = [.. member.Elements(PostconditionElementName)];
        XElement[] NoThrowElementList = [.. member.Elements(NoThrowElementName)];
        XElement[] InheritDocList = [.. member.Elements(InheritDocElementName)];
        int ExplicitElementCount = ParamList.Length + ExceptionElementList.Length + PreconditionElementList.Length + PostconditionElementList.Length + NoThrowElementList.Length;

        if (!TryParseParams(methodFullName, ParamList, out List<string> ParameterList) ||
            !TryParseExceptions(methodFullName, ExceptionElementList, out List<DocumentedException> ExceptionList, out bool IsDeclaredToThrow) ||
            !TryParsePreconditions(methodFullName, PreconditionElementList, out List<Precondition> PreconditionList) ||
            !TryParsePostconditions(methodFullName, PostconditionElementList, out List<Postcondition> PostconditionList) ||
            !TryParseNoThrow(methodFullName, NoThrowElementList, ExceptionElementList.Length, out bool IsDeclaredNotToThrow) ||
            !TryParseInheritDoc(methodFullName, InheritDocList, ExplicitElementCount, typeFullName, isExtensionCrefAllowed, out DocumentedMethod Inherited))
        {
            return false;
        }

        method = Inherited with
        {
            Parameters = [.. ParameterList],
            Exceptions = [.. ExceptionList],
            DeclaredPreconditions = [.. PreconditionList],
            DeclaredPostconditions = [.. PostconditionList],
            IsDeclaredNotToThrow = IsDeclaredNotToThrow,
            IsDeclaredToThrow = IsDeclaredToThrow,
        };

        return true;
    }

    private bool TryParseParams(string methodFullName, XElement[] paramList, out List<string> parameterList)
    {
        parameterList = [];

        foreach (XElement Param in paramList)
        {
            if (!TryParseParam(methodFullName, Param, out string ParameterName))
                return false;

            parameterList.Add(ParameterName);
        }

        return true;
    }

    private bool TryParseExceptions(string methodFullName, XElement[] exceptionElementList, out List<DocumentedException> exceptionList, out bool isDeclaredToThrow)
    {
        exceptionList = [];
        isDeclaredToThrow = false;

        foreach (XElement Exception in exceptionElementList)
        {
            if (!TryParseException(methodFullName, Exception, out DocumentedException Documented, out bool IsSupported))
            {
                Debug.Assert(!IsSupported, "In case of error, the exception is not supported.");
                return false;
            }

            if (IsSupported)
                exceptionList.Add(Documented);

            // An unresolved cref leaves the empty type, which cannot be shown to be the exception of a precondition either.
            if (!IsSupportedException(Documented.Type))
                isDeclaredToThrow = true;
        }

        return true;
    }

    private bool TryParseNoThrow(string methodFullName, XElement[] noThrowElementList, int exceptionElementCount, out bool isDeclaredNotToThrow)
    {
        isDeclaredNotToThrow = false;

        if (noThrowElementList.Length == 0)
            return true;

        if (noThrowElementList.Length > 1)
            return ReportError($"More than one <{NoThrowElementName}> element in '{methodFullName}'.");

        XElement NoThrow = noThrowElementList[0];

        if (NoThrow.HasAttributes || NoThrow.HasElements || NoThrow.Value.Trim().Length > 0)
            return ReportError($"Invalid <{NoThrowElementName}> element in '{methodFullName}'.");

        // A method that throws only the exceptions of its preconditions documents them with <precondition> elements.
        if (exceptionElementCount > 0)
            return ReportError($"<{NoThrowElementName}> mixed with <exception> elements in '{methodFullName}'.");

        isDeclaredNotToThrow = true;
        return true;
    }

    private bool TryParsePreconditions(string methodFullName, XElement[] preconditionElementList, out List<Precondition> preconditionList)
    {
        preconditionList = [];

        foreach (XElement Element in preconditionElementList)
        {
            if (!TryParsePrecondition(methodFullName, Element, out Precondition Declared, out bool IsSupported))
            {
                Debug.Assert(!IsSupported, "In case of error, the precondition is not supported.");
                return false;
            }

            if (IsSupported)
                preconditionList.Add(Declared);
        }

        return true;
    }

    private bool TryParsePostconditions(string methodFullName, XElement[] postconditionElementList, out List<Postcondition> postconditionList)
    {
        postconditionList = [];

        foreach (XElement Element in postconditionElementList)
        {
            if (!TryParseCondition(methodFullName, Element, PostconditionElementName, out string Condition))
                return false;

            postconditionList.Add(new Postcondition(Condition, ReadContent(Element).Trim(), ConditionSource.Declared));
        }

        return true;
    }

    private bool TryParsePrecondition(string methodFullName, XElement element, out Precondition declared, out bool isSupported)
    {
        string Cref = element.Attribute(CrefAttributeName)?.Value ?? string.Empty;
        declared = Precondition.Empty;
        isSupported = false;

        // The compiler already reports an unresolved cref with warning CS1574.
        if (Cref.StartsWith(UnresolvedPrefix, StringComparison.Ordinal))
            return true;

        if (!Cref.StartsWith(TypePrefix, StringComparison.Ordinal) ||
            !StringFormatHelper.TryParseFullTypeName(Cref[TypePrefix.Length..], out FullTypeName ExceptionType) ||
            !IsSupportedException(ExceptionType))
        {
            return ReportError($"Invalid <{PreconditionElementName}> cref '{Cref}' in '{methodFullName}'.");
        }

        if (!TryParseCondition(methodFullName, element, PreconditionElementName, out string Condition))
            return false;

        declared = new Precondition(Condition, ExceptionType, ReadContent(element).Trim(), ConditionSource.Declared);
        isSupported = true;
        return true;
    }

    // The XML reader has already replaced the escaped characters of the attribute, such as &lt; and &amp;.
    private bool TryParseCondition(string methodFullName, XElement element, string elementName, out string condition)
    {
        string Value = element.Attribute(ConditionAttributeName)?.Value ?? string.Empty;
        condition = Value.Trim();

        return condition.Length > 0 ||
               ReportError($"Invalid <{elementName}> condition '{Value}' in '{methodFullName}'.");
    }

    private bool TryParseParam(string methodFullName, XElement param, out string parameterName)
    {
        parameterName = param.Attribute(NameAttributeName)?.Value ?? string.Empty;

        return IdentifierHelper.IsValidIdentifier(parameterName) ||
               ReportError($"Invalid <param> name '{parameterName}' in '{methodFullName}'.");
    }

    private bool TryParseException(string methodFullName, XElement exception, out DocumentedException documented, out bool isSupported)
    {
        string Cref = exception.Attribute(CrefAttributeName)?.Value ?? string.Empty;
        documented = DocumentedException.Empty;
        isSupported = false;

        // The compiler already reports an unresolved cref with warning CS1574.
        if (Cref.StartsWith(UnresolvedPrefix, StringComparison.Ordinal))
            return true;

        if (!Cref.StartsWith(TypePrefix, StringComparison.Ordinal) || !StringFormatHelper.TryParseFullTypeName(Cref[TypePrefix.Length..], out FullTypeName ExceptionType))
            return ReportError($"Invalid <exception> cref '{Cref}' in '{methodFullName}'.");

        string Description = ReadContent(exception).Trim();

        documented = new DocumentedException { Type = ExceptionType, Description = Description };
        isSupported = IsSupportedException(ExceptionType) && Description.Length > 0;
        return true;
    }

    private bool TryParseInheritDoc(string methodFullName, XElement[] inheritDocList, int explicitElementCount, string typeFullName, bool isExtensionCrefAllowed, out DocumentedMethod inherited)
    {
        inherited = DocumentedMethod.Empty;

        if (inheritDocList.Length == 0)
            return true;

        if (inheritDocList.Length > 1)
            return ReportError($"More than one <inheritdoc> element in '{methodFullName}'.");

        if (explicitElementCount > 0)
            return ReportError($"<inheritdoc> mixed with <param>, <exception>, <precondition>, <postcondition> or <nothrow> elements in '{methodFullName}'.");

        // An empty <inheritdoc/> does not name the inherited method: the code that uses the contract finds it.
        if (inheritDocList[0].Attribute(CrefAttributeName) is not XAttribute CrefAttribute)
        {
            inherited = new DocumentedMethod { InheritDoc = FullMethodName.Empty };
            return true;
        }

        string Cref = CrefAttribute.Value;

        if (IsExtensionCref(Cref, PropertyPrefix, typeFullName) || IsExtensionCref(Cref, MethodPrefix, typeFullName))
        {
            return isExtensionCrefAllowed
                ? TryParseExtensionInheritDoc(methodFullName, Cref, typeFullName, out inherited)
                : ReportError($"Invalid <inheritdoc> cref '{Cref}' in '{methodFullName}'.");
        }

        // A method contract cannot name a member that is not a method as the source of the documentation.
        if (IsNonMethodCref(Cref))
        {
            inherited = new DocumentedMethod { IsInheritedFromNonMethod = true };
            return true;
        }

        if (!Cref.StartsWith(MethodPrefix, StringComparison.Ordinal) ||
            !StringFormatHelper.TryParseFullMethodSignature(NormalizeExplicitImplementationName(Cref[MethodPrefix.Length..]), out FullMethodName InheritedMethod))
        {
            return ReportError($"Invalid <inheritdoc> cref '{Cref}' in '{methodFullName}'.");
        }

        inherited = new DocumentedMethod { InheritDoc = InheritedMethod };
        return true;
    }

    private static string ReadContent(XElement element)
        => string.Concat(element.Nodes().Select(p => p.ToString(SaveOptions.DisableFormatting)));

    private static bool IsNonMethodCref(string cref)
        => cref.StartsWith(PropertyPrefix, StringComparison.Ordinal) ||
           cref.StartsWith(TypePrefix, StringComparison.Ordinal) ||
           cref.StartsWith(FieldPrefix, StringComparison.Ordinal) ||
           cref.StartsWith(EventPrefix, StringComparison.Ordinal);

    private static bool IsSupportedException(FullTypeName exceptionType)
        => exceptionType.Namespace == SystemNamespace &&
           exceptionType.TypeName is ArgumentNullExceptionName or ArgumentOutOfRangeExceptionName or ArgumentExceptionName;

    private const string AssemblyElementName = "assembly";
    private const string NameElementName = "name";
    private const string MembersElementName = "members";
    private const string MemberElementName = "member";
    private const string ParamElementName = "param";
    private const string ExceptionElementName = "exception";
    private const string PreconditionElementName = "precondition";
    private const string PostconditionElementName = "postcondition";
    private const string NoThrowElementName = "nothrow";
    private const string InheritDocElementName = "inheritdoc";
    private const string NameAttributeName = "name";
    private const string CrefAttributeName = "cref";
    private const string ConditionAttributeName = "condition";
    private const string TypePrefix = "T:";
    private const string MethodPrefix = "M:";
    private const string PropertyPrefix = "P:";
    private const string FieldPrefix = "F:";
    private const string EventPrefix = "E:";
    private const string UnresolvedPrefix = "!:";
    private const string SystemNamespace = "System";
    private const string ArgumentNullExceptionName = "ArgumentNullException";
    private const string ArgumentOutOfRangeExceptionName = "ArgumentOutOfRangeException";
    private const string ArgumentExceptionName = "ArgumentException";

    private static readonly XmlReaderSettings ReaderSettings = new() { Async = true, DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
}
