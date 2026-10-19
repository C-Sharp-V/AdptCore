namespace CSharpV.Adpt.Core;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using CSharpV.Models;
using Microsoft.Extensions.Logging;

/// <content>
/// Contains the parsing of the documentation.
/// </content>
public sealed partial class Converter
{
    private bool ParseDocumentationOrReport(ConversionState state)
    {
        try
        {
            return ParseDocumentation(state);
        }
        catch (Exception args)
        {
            // An exception thrown by the callback here is discarded by TryNotify: the original exception is the one rethrown.
            _ = TryNotify(LogLevel.Error, $"The documentation cannot be read: {args.Message}");
            throw;
        }
    }

    private bool ParseDocumentation(ConversionState state)
    {
        using XmlReader Reader = XmlReader.Create(Inputs.DocumentationInputStream, ReaderSettings);
        bool IsSuccess = true;

        _ = Reader.Read();

        while (IsSuccess && !Reader.EOF)
        {
            if (IsElement(Reader, AssemblyElementName))
                IsSuccess = ParseAssembly(state, ReadElement(Reader));
            else if (IsElement(Reader, MembersElementName))
                IsSuccess = ParseMembers(state, Reader);
            else
                _ = Reader.Read();
        }

        return IsSuccess;
    }

    private static bool IsElement(XmlReader reader, string name)
        => reader.NodeType == XmlNodeType.Element && reader.Name == name;

    // Reads the element the reader is on, and moves the reader to the node that follows it.
    private static XElement ReadElement(XmlReader reader)
    {
        XElement Element = LoadSubtree(reader);

        _ = reader.Read();
        return Element;
    }

    private static XElement LoadSubtree(XmlReader reader)
    {
        using XmlReader Subtree = reader.ReadSubtree();
        return XElement.Load(Subtree);
    }

    private bool ParseAssembly(ConversionState state, XElement assembly)
    {
        XElement[] NameList = [.. assembly.Elements(NameElementName)];

        if (NameList.Length != 1 || NameList[0].HasElements || NameList[0].Value.Length == 0)
            return ReportError("The <assembly> element must contain exactly one <name> element, with a name and no child element.");

        state.Contract = state.Contract with { Name = NameList[0].Value };
        return true;
    }

    private bool ParseMembers(ConversionState state, XmlReader reader)
    {
        if (reader.IsEmptyElement)
        {
            _ = reader.Read();
            return true;
        }

        bool IsSuccess = true;

        _ = reader.Read();

        // Every child element is read or skipped whole, so the only end element the loop meets is the one of <members>.
        while (IsSuccess && !reader.EOF && reader.NodeType != XmlNodeType.EndElement)
        {
            if (IsElement(reader, MemberElementName))
                IsSuccess = ParseMember(state, ReadElement(reader));
            else if (reader.NodeType == XmlNodeType.Element)
                reader.Skip();
            else
                _ = reader.Read();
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
        if (TryParseMarkerName(state.CurrentTypeFullName, typeFullName, out string GroupingName))
            return ParseMarker(state, typeFullName, GroupingName, member);

        if (!StringFormatHelper.TryParseDeclaringTypeSignature(typeFullName, out (string NamespaceQualifiedName, string Identifier, int GenericParameterCount) Parts))
            return ReportError($"Unsupported type name '{typeFullName}'.");

        string TypeName = StringFormatHelper.ToTypeName(Parts.Identifier, Parts.GenericParameterCount);

        state.SetCurrentType(Parts.NamespaceQualifiedName, TypeName, Parts.GenericParameterCount, typeFullName);
        return true;
    }

    private bool ParseMethod(ConversionState state, string methodFullName, XElement member)
    {
        if (!TryGetMethodSignature(state, methodFullName, out string Signature))
        {
            Debug.Assert(Signature.Length == 0, "In case of error, the signature is empty.");
            return false;
        }

        if (Signature.StartsWith(GroupingPrefix, StringComparison.Ordinal))
            return ParseSkeleton(state, methodFullName, member);

        if (!TryParseSignature(methodFullName, Signature, state.TypeParameterCount, out int ParameterCount) ||
            !TryParseMethodContent(methodFullName, member, state.CurrentTypeFullName, out DocumentedMethod Method))
        {
            return false;
        }

        if (Method.IsExtensionPropertyAccessor)
            return true;

        MethodCount++;
        state.SetMethodDocumented(Signature);
        MethodLocation Location = state.GetCurrentLocation(Signature);

        if (Method.ExtensionMemberName.Length == 0)
            return MergeMethod(state, Location, Method);

        state.AddPendingMethod(Method.ExtensionMemberName, new PendingMethod { Location = Location, ParameterCount = ParameterCount });
        return true;
    }

    private bool TryGetMethodSignature(ConversionState state, string methodFullName, out string signature)
    {
        string Prefix = $"{state.CurrentTypeFullName}.";
        signature = string.Empty;

        if (state.CurrentTypeFullName.Length == 0 || !methodFullName.StartsWith(Prefix, StringComparison.Ordinal))
            return ReportError($"Method '{methodFullName}' does not belong to the last documented type.");

        signature = methodFullName[Prefix.Length..];
        return true;
    }

    private bool TryParseSignature(string methodFullName, string signature, int typeParameterCount, out int parameterCount)
    {
        parameterCount = 0;

        if (signature.Length == 0 ||
            !StringFormatHelper.TryParseMethodSignature(signature, typeParameterCount, out (string Identifier, int MethodGenericParameterCount, IEnumerable<string> Parameters) Parts))
        {
            return ReportError($"Unsupported method signature in '{methodFullName}'.");
        }

        parameterCount = Parts.Parameters.Count();
        return true;
    }

    // An extension type full name that is not empty allows a cref that names a member of an extension block of this type.
    private bool TryParseMethodContent(string methodFullName, XElement member, string extensionTypeFullName, out DocumentedMethod method)
    {
        method = DocumentedMethod.Empty;

        XElement[] ParamList = [.. member.Elements(ParamElementName)];
        XElement[] ExceptionElementList = [.. member.Elements(ExceptionElementName)];
        XElement[] InheritDocList = [.. member.Elements(InheritDocElementName)];
        List<string> ParameterList = [];
        List<DocumentedException> ExceptionList = [];

        foreach (XElement Param in ParamList)
        {
            if (!TryParseParam(methodFullName, Param, out string ParameterName))
                return false;

            ParameterList.Add(ParameterName);
        }

        foreach (XElement Exception in ExceptionElementList)
        {
            if (!TryParseException(methodFullName, Exception, out DocumentedException Documented, out bool IsSupported))
            {
                Debug.Assert(!IsSupported, "In case of error, the exception is not supported.");
                return false;
            }

            if (IsSupported)
                ExceptionList.Add(Documented);
        }

        if (!TryParseInheritDoc(methodFullName, InheritDocList, ParamList.Length + ExceptionElementList.Length, extensionTypeFullName, out DocumentedMethod Inherited))
            return false;

        method = Inherited with { Parameters = [.. ParameterList], Exceptions = [.. ExceptionList] };
        return true;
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

        if (!Cref.StartsWith(TypePrefix, StringComparison.Ordinal) || !StringFormatHelper.TryParseFullTypeName(Cref[TypePrefix.Length..], out FullTypeName ExceptionType))
            return ReportError($"Invalid <exception> cref '{Cref}' in '{methodFullName}'.");

        string Description = ReadContent(exception).Trim();

        documented = new DocumentedException { Type = ExceptionType, Description = Description };
        isSupported = IsSupportedException(ExceptionType) && Description.Length > 0;
        return true;
    }

    private bool TryParseInheritDoc(string methodFullName, XElement[] inheritDocList, int explicitElementCount, string extensionTypeFullName, out DocumentedMethod inherited)
    {
        inherited = DocumentedMethod.Empty;

        if (inheritDocList.Length == 0)
            return true;

        if (inheritDocList.Length > 1)
            return ReportError($"More than one <inheritdoc> element in '{methodFullName}'.");

        if (explicitElementCount > 0)
            return ReportError($"<inheritdoc> mixed with <param> or <exception> elements in '{methodFullName}'.");

        // An empty <inheritdoc/> does not name the inherited method: the code that uses the contract finds it.
        if (inheritDocList[0].Attribute(CrefAttributeName) is not XAttribute CrefAttribute)
        {
            inherited = new DocumentedMethod { InheritDoc = FullMethodName.Empty };
            return true;
        }

        string Cref = CrefAttribute.Value;

        if (IsExtensionCref(Cref, PropertyPrefix, extensionTypeFullName))
        {
            inherited = new DocumentedMethod { IsExtensionPropertyAccessor = true };
            return true;
        }

        if (IsExtensionCref(Cref, MethodPrefix, extensionTypeFullName))
            return TryParseExtensionCref(methodFullName, Cref, extensionTypeFullName, out inherited);

        if (!Cref.StartsWith(MethodPrefix, StringComparison.Ordinal) || !StringFormatHelper.TryParseFullMethodSignature(Cref[MethodPrefix.Length..], out FullMethodName InheritedMethod))
            return ReportError($"Invalid <inheritdoc> cref '{Cref}' in '{methodFullName}'.");

        inherited = new DocumentedMethod { InheritDoc = InheritedMethod };
        return true;
    }

    private static string ReadContent(XElement element)
        => string.Concat(element.Nodes().Select(p => p.ToString(SaveOptions.DisableFormatting)));

    private static bool IsSupportedException(FullTypeName exceptionType)
        => exceptionType.Namespace == SystemNamespace &&
           exceptionType.TypeName is ArgumentNullExceptionName or ArgumentOutOfRangeExceptionName or ArgumentExceptionName;

    private const string AssemblyElementName = "assembly";
    private const string NameElementName = "name";
    private const string MembersElementName = "members";
    private const string MemberElementName = "member";
    private const string ParamElementName = "param";
    private const string ExceptionElementName = "exception";
    private const string InheritDocElementName = "inheritdoc";
    private const string NameAttributeName = "name";
    private const string CrefAttributeName = "cref";
    private const string TypePrefix = "T:";
    private const string MethodPrefix = "M:";
    private const string PropertyPrefix = "P:";
    private const string SystemNamespace = "System";
    private const string ArgumentNullExceptionName = "ArgumentNullException";
    private const string ArgumentOutOfRangeExceptionName = "ArgumentOutOfRangeException";
    private const string ArgumentExceptionName = "ArgumentException";

    private static readonly XmlReaderSettings ReaderSettings = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
}
