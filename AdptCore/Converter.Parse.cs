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
using CSharpV.StrykerTools;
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
            'P' => ParseProperty(state, Content, member),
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

        if (IsUndocumentedMarkerName(typeFullName))
            return SkipUndocumentedMarker(state, typeFullName);

        if (!StringFormatHelper.TryParseDeclaringTypeSignature(typeFullName, out (string NamespaceQualifiedName, ImmutableArray<TypeSegment> Segments, int GenericParameterCount) Parts))
            return ReportError($"Unsupported type name '{typeFullName}'.");

        string TypeName = StringFormatHelper.ToTypeName(Parts.Segments.AsSpan());

        state.AddDocumentedType(Parts.NamespaceQualifiedName, TypeName, Parts.GenericParameterCount, typeFullName);

        if (!TryParseInvariants(typeFullName, member, out List<Invariant> InvariantList))
            return false;

        MemberLocation Location = new() { Namespace = Parts.NamespaceQualifiedName, TypeName = TypeName, TypeFullName = typeFullName };

        return MergeType(state, Location, [.. InvariantList]);
    }

    // Only the <invariant> elements of a type are read: its other contract elements are those of its primary constructor, if any, converted from the method member.
    private bool TryParseInvariants(string typeFullName, XElement member, out List<Invariant> invariantList)
    {
        XElement[] InvariantElementList = [.. member.Elements(InvariantElementName)];

        invariantList = [];

        // The accessor attribute is checked before the other checks of the element.
        if (!TryParseAccessors(typeFullName, InvariantElementList, isProperty: false, out _))
            return false;

        foreach (XElement Element in InvariantElementList)
        {
            if (!TryParseCondition(typeFullName, Element, InvariantElementName, out string Condition))
                return false;

            invariantList.Add(new Invariant(Condition, ReadContent(Element).Trim(), ConditionSource.Declared));
        }

        return true;
    }

    private bool ParseMethod(ConversionState state, string methodFullName, XElement member)
    {
        if (!state.TrySetCurrentType(methodFullName))
            return SkipUndocumentedMember(state, methodFullName, isProperty: false);

        string WrittenSignature = GetWrittenSignature(state, methodFullName);

        if (WrittenSignature.StartsWith(GroupingPrefix, StringComparison.Ordinal))
            return ParseSkeleton(state, methodFullName, member);

        string Signature = NormalizeExplicitImplementationName(WrittenSignature);

        // A documentation file may contain names that no data model can represent without being invalid: the other methods are still converted.
        if (!TryParseSignature(Signature, state.TypeParameterCount, out int ParameterCount))
            return QueueMessage(LogLevel.Warning, $"Unsupported method signature in '{methodFullName}', the method is skipped.");

        // Operators and finalizers cannot be told from ordinary methods in the documentation file, but static constructors can.
        if (Signature == StaticConstructorSignature && HasConditionElement(member))
            return ReportError($"Contract elements are not supported in static constructor '{methodFullName}'.");

        if (!TryParseMethodContent(methodFullName, member, state.CurrentTypeFullName, isExtensionCrefAllowed: true, out DocumentedMethod Method))
            return false;

        if (Method.IsExtensionPropertyAccessor)
            return true;

        state.SetMethodDocumented(Signature);

        // The method may have a hand-written contract: it is kept, since the method is no longer undocumented.
        if (Method.IsInheritedFromNonMethod)
            return true;

        MethodCount++;
        MemberLocation Location = state.GetCurrentLocation(Signature);

        if (Method.ExtensionMemberName.Length == 0)
            return MergeMethod(state, Location, Method);

        state.AddPendingMethod(Method.ExtensionMemberName, new PendingMethod { Location = Location, ParameterCount = ParameterCount });
        return true;
    }

    private bool ParseProperty(ConversionState state, string propertyFullName, XElement member)
    {
        if (!state.TrySetCurrentType(propertyFullName))
            return SkipUndocumentedMember(state, propertyFullName, isProperty: true);

        string WrittenSignature = GetWrittenSignature(state, propertyFullName);

        // Extension properties are not supported: their accessors are ignored as well.
        if (WrittenSignature.StartsWith(GroupingPrefix, StringComparison.Ordinal))
            return true;

        string Signature = NormalizeExplicitImplementationName(WrittenSignature);

        if (Signature.Length == 0 || !StringFormatHelper.TryParsePropertySignature(Signature, state.TypeParameterCount, out _))
            return QueueMessage(LogLevel.Warning, $"Unsupported property signature in '{propertyFullName}', the property is skipped.");

        if (!TryParsePropertyContent(propertyFullName, member, state.CurrentTypeFullName, out DocumentedProperty Property))
            return false;

        state.SetPropertyDocumented(Signature);

        // The property may have a hand-written contract: it is kept, since the property is no longer undocumented.
        if (Property.IsInheritedFromNonProperty)
            return true;

        PropertyCount++;
        return MergeProperty(state, state.GetCurrentLocation(Signature), Property);
    }

    // The current type is the declaring type of the member.
    // A nested type and its members are written between the members of the type that contains it, so the declaring type is not always the last type read.
    private static string GetWrittenSignature(ConversionState state, string memberFullName)
        => memberFullName[(state.CurrentTypeFullName.Length + 1)..];

    // The documentation files of the .NET reference packs document many members of types that are not documented: the other members are still converted.
    // The member may have a contract in a type contract that the previous conversion obtained when the type was documented: both are kept.
    private bool SkipUndocumentedMember(ConversionState state, string memberFullName, bool isProperty)
    {
        if (state.TryKeepUndocumentedType(memberFullName, out MemberLocation Location))
        {
            MemberLocation Normalized = Location with { Signature = NormalizeExplicitImplementationName(Location.Signature) };

            if (isProperty)
                state.SetPropertyDocumented(Normalized);
            else
                state.SetMethodDocumented(Normalized);
        }

        string MemberKind = isProperty ? "property" : "method";

        return QueueMessage(LogLevel.Warning, $"Undocumented declaring type in '{memberFullName}', the {MemberKind} is skipped.");
    }

    // The reference packs separate the type arguments of an implemented interface with '@', or put them in angle brackets, where the compiler writes ',' and curly brackets.
    // The parameters are left out, since '@' follows a parameter passed by reference, and so are names without '#', since they are not explicit implementations.
    private static string NormalizeExplicitImplementationName(string signature)
    {
        int NameLength = signature.IndexOf('(', StringComparison.Ordinal);

        if (!NameLength.IsFound)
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

        XElement[] InheritDocList = [.. member.Elements(InheritDocElementName)];

        if (!TryParseContractElements(methodFullName, member, isProperty: false, out DocumentedContent Content) ||
            !TryParseInheritDoc(methodFullName, InheritDocList, HasLocalElement(member), typeFullName, isExtensionCrefAllowed, out DocumentedMethod Inherited))
        {
            return false;
        }

        // Every element of a method covers the method itself.
        method = Inherited with
        {
            Parameters = Content.Parameters,
            Exceptions = [.. Content.Exceptions.Select(p => p.Item)],
            DeclaredPreconditions = [.. Content.DeclaredPreconditions.Select(p => p.Item)],
            DeclaredPostconditions = [.. Content.DeclaredPostconditions.Select(p => p.Item)],
            IsDeclaredNotToThrow = Content.NoThrowAccessors != Accessors.None,
            IsDeclaredToThrow = Content.ThrowingAccessors != Accessors.None,
        };

        return true;
    }

    private bool TryParsePropertyContent(string propertyFullName, XElement member, string typeFullName, out DocumentedProperty property)
    {
        property = DocumentedProperty.Empty;

        XElement[] InheritDocList = [.. member.Elements(InheritDocElementName)];

        if (!TryParseContractElements(propertyFullName, member, isProperty: true, out DocumentedContent Content) ||
            !TryParsePropertyInheritDoc(propertyFullName, InheritDocList, HasLocalElement(member), typeFullName, out DocumentedProperty Inherited))
        {
            return false;
        }

        property = Inherited with { Content = Content };
        return true;
    }

    private static bool HasLocalElement(XElement member)
        => member.Elements().Any(p => LocalElementNameList.Contains(p.Name));

    private static bool HasConditionElement(XElement member)
        => member.Elements().Any(p => ConditionElementNameList.Contains(p.Name));

    private bool TryParseContractElements(string memberFullName, XElement member, bool isProperty, out DocumentedContent content)
    {
        content = DocumentedContent.Empty;

        XElement[] ParamList = [.. member.Elements(ParamElementName)];
        XElement[] ExceptionElementList = [.. member.Elements(ExceptionElementName)];
        XElement[] PreconditionElementList = [.. member.Elements(PreconditionElementName)];
        XElement[] PostconditionElementList = [.. member.Elements(PostconditionElementName)];
        XElement[] NoThrowElementList = [.. member.Elements(NoThrowElementName)];

        // The accessor attribute is checked before the other checks of the element.
        if (!TryParseAccessors(memberFullName, ExceptionElementList, isProperty, out List<Accessors> ExceptionAccessorList) ||
            !TryParseAccessors(memberFullName, PreconditionElementList, isProperty, out List<Accessors> PreconditionAccessorList) ||
            !TryParseAccessors(memberFullName, PostconditionElementList, isProperty, out List<Accessors> PostconditionAccessorList) ||
            !TryParseAccessors(memberFullName, NoThrowElementList, isProperty, out List<Accessors> NoThrowAccessorList))
        {
            return false;
        }

        if (!TryParseParams(memberFullName, ParamList, out List<string> ParameterList) ||
            !TryParseExceptions(memberFullName, ExceptionElementList, ExceptionAccessorList, out List<CoveredItem<DocumentedException>> ExceptionList, out Accessors ThrowingAccessors) ||
            !TryParsePreconditions(memberFullName, PreconditionElementList, PreconditionAccessorList, out List<CoveredItem<Precondition>> PreconditionList) ||
            !TryParsePostconditions(memberFullName, PostconditionElementList, PostconditionAccessorList, out List<CoveredItem<Postcondition>> PostconditionList) ||
            !TryParseNoThrow(memberFullName, isProperty, NoThrowElementList, NoThrowAccessorList, ExceptionAccessorList, out Accessors NoThrowAccessors))
        {
            return false;
        }

        content = new DocumentedContent
        {
            Parameters = [.. ParameterList],
            Exceptions = [.. ExceptionList],
            DeclaredPreconditions = [.. PreconditionList],
            DeclaredPostconditions = [.. PostconditionList],
            NoThrowAccessors = NoThrowAccessors,
            ThrowingAccessors = ThrowingAccessors,
        };

        return true;
    }

    // An element without the attribute covers every accessor, or the method itself.
    private bool TryParseAccessors(string memberFullName, XElement[] elementList, bool isProperty, out List<Accessors> accessorsList)
    {
        accessorsList = [];

        foreach (XElement Element in elementList)
        {
            if (Element.Attribute(AccessorAttributeName) is not XAttribute Attribute)
            {
                accessorsList.Add(Accessors.Both);
                continue;
            }

            if (!isProperty)
                return ReportError($"Attribute '{AccessorAttributeName}' in '{memberFullName}' is only valid in a property.");

            Accessors Covered = Attribute.Value switch
            {
                GetAccessorValue => Accessors.Getter,
                SetAccessorValue => Accessors.Setter,
                _ => Accessors.None,
            };

            if (Covered == Accessors.None)
                return ReportError($"Invalid {AccessorAttributeName} '{Attribute.Value}' in '{memberFullName}'.");

            accessorsList.Add(Covered);
        }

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

    private bool TryParseExceptions(string methodFullName,
                                    XElement[] exceptionElementList,
                                    List<Accessors> accessorsList,
                                    out List<CoveredItem<DocumentedException>> exceptionList,
                                    out Accessors throwingAccessors)
    {
        exceptionList = [];
        throwingAccessors = Accessors.None;

        for (int i = 0; i < exceptionElementList.Length; i++)
        {
            if (!TryParseException(methodFullName, exceptionElementList[i], out DocumentedException Documented, out bool IsSupported))
            {
                Debug.Assert(!IsSupported, "In case of error, the exception is not supported.");
                return false;
            }

            if (IsSupported)
                exceptionList.Add(new CoveredItem<DocumentedException>(Documented, accessorsList[i]));

            // An unresolved cref leaves the empty type, which cannot be shown to be the exception of a precondition either.
            if (!IsSupportedException(Documented.Type))
                throwingAccessors |= accessorsList[i];
        }

        return true;
    }

    // The rules are checked for each accessor of a property, considering only the elements that cover it.
    private bool TryParseNoThrow(string memberFullName,
                                 bool isProperty,
                                 XElement[] noThrowElementList,
                                 List<Accessors> accessorsList,
                                 List<Accessors> exceptionAccessorsList,
                                 out Accessors noThrowAccessors)
    {
        noThrowAccessors = Accessors.None;

        foreach (Accessors Covered in accessorsList)
        {
            if ((noThrowAccessors & Covered) is not Accessors.None and Accessors Duplicate)
                return ReportError($"More than one <{NoThrowElementName}> element{ForAccessor(isProperty, Duplicate)} in '{memberFullName}'.");

            // Stryker disable once Assignment : The guard above ensures the operands never overlap, so | and ^ are equivalent.
            noThrowAccessors |= Covered;
        }

        foreach (XElement NoThrow in noThrowElementList)
            if (NoThrow.Attributes().Any(p => p.Name != AccessorAttributeName) || NoThrow.HasElements || NoThrow.Value.Trim().Length > 0)
                return ReportError($"Invalid <{NoThrowElementName}> element in '{memberFullName}'.");

        Accessors ExceptionAccessors = exceptionAccessorsList.Aggregate(Accessors.None, (p, q) => p | q);

        // A member that throws only the exceptions of its preconditions documents them with <precondition> elements.
        Accessors Conflict = noThrowAccessors & ExceptionAccessors;

        return Conflict == Accessors.None ||
               ReportError($"<{NoThrowElementName}> mixed with <exception> elements{ForAccessor(isProperty, Conflict)} in '{memberFullName}'.");
    }

    // When several accessors are concerned, the getter is named.
    private static string ForAccessor(bool isProperty, Accessors accessors)
        => !isProperty
            ? string.Empty
            : accessors.HasFlag(Accessors.Getter) ? " for the getter" : " for the setter";

    private bool TryParsePreconditions(string methodFullName, XElement[] preconditionElementList, List<Accessors> accessorsList, out List<CoveredItem<Precondition>> preconditionList)
    {
        preconditionList = [];

        for (int i = 0; i < preconditionElementList.Length; i++)
        {
            if (!TryParsePrecondition(methodFullName, preconditionElementList[i], out Precondition Declared, out bool IsSupported))
            {
                Debug.Assert(!IsSupported, "In case of error, the precondition is not supported.");
                return false;
            }

            if (IsSupported)
                preconditionList.Add(new CoveredItem<Precondition>(Declared, accessorsList[i]));
        }

        return true;
    }

    private bool TryParsePostconditions(string methodFullName, XElement[] postconditionElementList, List<Accessors> accessorsList, out List<CoveredItem<Postcondition>> postconditionList)
    {
        postconditionList = [];

        for (int i = 0; i < postconditionElementList.Length; i++)
        {
            XElement Element = postconditionElementList[i];

            if (!TryParseCondition(methodFullName, Element, PostconditionElementName, out string Condition))
                return false;

            postconditionList.Add(new CoveredItem<Postcondition>(new Postcondition(Condition, ReadContent(Element).Trim(), ConditionSource.Declared), accessorsList[i]));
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

    private bool TryParseInheritDoc(string methodFullName, XElement[] inheritDocList, bool hasLocalElement, string typeFullName, bool isExtensionCrefAllowed, out DocumentedMethod inherited)
    {
        inherited = DocumentedMethod.Empty;

        if (!TryGetInheritDoc(methodFullName, inheritDocList, out XElement? InheritDoc))
            return false;

        if (InheritDoc is null)
            return true;

        // An empty <inheritdoc/> does not name the inherited method: the code that uses the contract finds it.
        if (InheritDoc.Attribute(CrefAttributeName) is not XAttribute CrefAttribute)
        {
            inherited = new DocumentedMethod { InheritDoc = FullMemberName.Empty };
            return true;
        }

        return TryParseInheritDocCref(methodFullName, CrefAttribute.Value, hasLocalElement, typeFullName, isExtensionCrefAllowed, out inherited);
    }

    private bool TryParseInheritDocCref(string methodFullName, string cref, bool hasLocalElement, string typeFullName, bool isExtensionCrefAllowed, out DocumentedMethod inherited)
    {
        inherited = DocumentedMethod.Empty;

        if (IsExtensionCref(cref, PropertyPrefix, typeFullName) || IsExtensionCref(cref, MethodPrefix, typeFullName))
        {
            if (!isExtensionCrefAllowed)
                return ReportError($"Invalid <inheritdoc> cref '{cref}' in '{methodFullName}'.");

            // The compiler writes the documentation of an implementation method or of an extension property accessor itself, with no local element.
            return TryParseExtensionInheritDoc(methodFullName, cref, typeFullName, out inherited) &&
                   (!hasLocalElement || ReportMixedInheritDoc(cref, methodFullName));
        }

        // A method contract cannot inherit the contract of a member that is not a method, such as a property, whose contract is made of one contract per accessor.
        // The method is skipped, so a local contract would be lost.
        if (IsOtherMemberCref(cref, MethodPrefix))
        {
            inherited = new DocumentedMethod { IsInheritedFromNonMethod = true };
            return !hasLocalElement || ReportMixedInheritDoc(cref, methodFullName);
        }

        if (!TryParseInheritedMember(cref, MethodPrefix, out FullMemberName InheritedMethod))
            return ReportError($"Invalid <inheritdoc> cref '{cref}' in '{methodFullName}'.");

        inherited = new DocumentedMethod { InheritDoc = InheritedMethod };
        return true;
    }

    private bool TryParsePropertyInheritDoc(string propertyFullName, XElement[] inheritDocList, bool hasLocalElement, string typeFullName, out DocumentedProperty inherited)
    {
        inherited = DocumentedProperty.Empty;

        if (!TryGetInheritDoc(propertyFullName, inheritDocList, out XElement? InheritDoc))
            return false;

        if (InheritDoc is null)
            return true;

        // An empty <inheritdoc/> does not name the inherited property: the code that uses the contract finds it.
        if (InheritDoc.Attribute(CrefAttributeName) is not XAttribute CrefAttribute)
        {
            inherited = new DocumentedProperty { InheritDoc = FullMemberName.Empty };
            return true;
        }

        return TryParsePropertyInheritDocCref(propertyFullName, CrefAttribute.Value, hasLocalElement, typeFullName, out inherited);
    }

    private bool TryParsePropertyInheritDocCref(string propertyFullName, string cref, bool hasLocalElement, string typeFullName, out DocumentedProperty inherited)
    {
        inherited = DocumentedProperty.Empty;

        // Inheriting the documentation of an extension member is only supported in a method of the same static class.
        if (IsExtensionCref(cref, PropertyPrefix, typeFullName) || IsExtensionCref(cref, MethodPrefix, typeFullName))
            return ReportError($"Invalid <inheritdoc> cref '{cref}' in '{propertyFullName}'.");

        // A property contract cannot inherit the contract of a member that is not a property, such as a method, which has a single contract.
        // The property is skipped, so a local contract would be lost.
        if (IsOtherMemberCref(cref, PropertyPrefix))
        {
            inherited = new DocumentedProperty { IsInheritedFromNonProperty = true };
            return !hasLocalElement || ReportMixedInheritDoc(cref, propertyFullName);
        }

        if (!TryParseInheritedMember(cref, PropertyPrefix, out FullMemberName InheritedProperty))
            return ReportError($"Invalid <inheritdoc> cref '{cref}' in '{propertyFullName}'.");

        inherited = new DocumentedProperty { InheritDoc = InheritedProperty };
        return true;
    }

    // Upon success, the element is null if the member has no <inheritdoc> element.
    private bool TryGetInheritDoc(string memberFullName, XElement[] inheritDocList, out XElement? inheritDoc)
    {
        inheritDoc = null;

        if (inheritDocList.Length == 0)
            return true;

        if (inheritDocList.Length > 1)
            return ReportError($"More than one <inheritdoc> element in '{memberFullName}'.");

        inheritDoc = inheritDocList[0];
        return true;
    }

    private bool ReportMixedInheritDoc(string cref, string memberFullName)
        => ReportError($"<inheritdoc> cref '{cref}' mixed with <param>, <exception>, <precondition>, <postcondition> or <nothrow> elements in '{memberFullName}'.");

    private static bool TryParseInheritedMember(string cref, string prefix, out FullMemberName inheritedMember)
    {
        inheritedMember = FullMemberName.Empty;

        return cref.StartsWith(prefix, StringComparison.Ordinal) &&
               StringFormatHelper.TryParseFullMemberSignature(NormalizeExplicitImplementationName(cref[prefix.Length..]), out inheritedMember);
    }

    private static string ReadContent(XElement element)
        => string.Concat(element.Nodes().Select(p => p.ToString(SaveOptions.DisableFormatting)));

    // A cref that names a method, a property, a type, a field or an event, other than the kind of the documented member.
    private static bool IsOtherMemberCref(string cref, string memberPrefix)
        => MemberPrefixList.Any(p => p != memberPrefix && cref.StartsWith(p, StringComparison.Ordinal));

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
    private const string InvariantElementName = "invariant";
    private const string InheritDocElementName = "inheritdoc";
    private const string NameAttributeName = "name";
    private const string CrefAttributeName = "cref";
    private const string ConditionAttributeName = "condition";
    private const string AccessorAttributeName = "accessor";
    private const string GetAccessorValue = "get";
    private const string SetAccessorValue = "set";
    private const string StaticConstructorSignature = "#cctor";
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

    private static readonly string[] MemberPrefixList = [MethodPrefix, PropertyPrefix, TypePrefix, FieldPrefix, EventPrefix];
    private static readonly XName[] ConditionElementNameList = [PreconditionElementName, PostconditionElementName, NoThrowElementName];
    private static readonly XName[] LocalElementNameList = [ParamElementName, ExceptionElementName, .. ConditionElementNameList];
    private static readonly XmlReaderSettings ReaderSettings = new() { Async = true, DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
}
