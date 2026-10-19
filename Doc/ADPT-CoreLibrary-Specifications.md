# Assembly Documentation Parser Tool - Core Library - Specifications

This is the specification document for the library that is part of the Assembly Documentation Parser Tool (ADPT).

## Summary

This section is informative only. It provides some context.

The library is a .NET 10, OS-agnostic C# assembly that provides classes and methods to convert documentation to code contract. To avoid depending on file systems it operates only on streams of data. To avoid depending on a GUI it uses a callback to send messages.

The documentation typically comes from XML files formatted according to [Annex D of the C# language definition][csharp-definition-annex-d].

A code contract is defined in [the data model specification][data-model-spec].

The library contains everything that is necessary to perform the conversion.

## Architecture

The library provides three classes:
+ `ConverterFactory`: this class is used to create instances of `Converter`.
+ `Converter`: this class performs the conversion for one set of file streams.
+ `ConverterOptions`: this class holds the options of a conversion.

All classes representing objects manipulated by the ADPT are imported from the data model package, specified in [this document][data-model-spec].

Validation of the data model is done using the data model extensions package, specified in [this document][data-model-extensions-spec].

All classes are grouped in the `CSharpV.Adpt.Core` namespace.

### Versioning

This is the specification of version 1.3 of the core library. It references:
+ Version 1.2 of the [data model][data-model-spec].
+ Version 1.3 of the [data model extensions][data-model-extensions-spec].

Version 1.1 adds support for the empty `<inheritdoc/>` element (see the [Method Parsing](#method-parsing) section). It requires version 1.2 of the data model extensions, in which a `MethodContract` object whose `InheritDoc` member is `FullMethodName.Empty` can be valid.

Version 1.2 adds support for methods with parameters that are arrays, pointers, or passed by reference (see the [Method Parsing](#method-parsing) section). It requires version 1.2 of the data model, which extends the method signature format to represent these parameters, and version 1.3 of the data model extensions, which accepts this format. A documentation file or a code contract that is accepted by version 1.1 is still accepted, and converted with the same result.

Version 1.3 adds support for the extension blocks of C# 14 (see the [Extension Blocks](#extension-blocks) section). It requires no new version of the data model or of the data model extensions: the names that the compiler generates for extension blocks are read from the documentation file, but never written to the code contract. A documentation file or a code contract that is accepted by version 1.2 is still accepted, and converted with the same result.

The version number of this specification isn't tied to the version number of the data model and data model extensions. If one of them changes, but the result is not observable as a change in the core library, the version number of the core library specification stays the same. Updating one of the referenced versions alone does not change the version of this specification.

Future versions of the specification must update the version number as follows:
+ If features are added, only the minor version number is incremented.
+ If existing features are modified or removed, the major version number is incremented, and the minor version number is reset to zero.

## Overall Specifications

The following considerations apply:
+ Unless specified otherwise, classes are thread-compatible:
  * Public methods of a given instance must not be called concurrently; the client is responsible for serializing these calls. The library behavior is unspecified otherwise.
  * Calls may be made from any thread, including threads other than the one that created the instance.
  * Public methods of separate instances can be called concurrently.
+ Properties are thread safe: they can be read at any time, including while a method of the same instance is executing.
+ Unless specified otherwise, all reference types, including `String`, are non-nullable. If a null reference is passed to a public method, the method throws `ArgumentNullException`.
+ Unless specified otherwise, matching two strings is done using ordinal string comparison.
+ For a disposable object, no call to other methods is allowed after `Dispose` (the behavior for that case is unspecified). Calling `Dispose` again has no effect.
+ When a method validates both its arguments and the instance state, arguments are validated first: if both are invalid, the exception thrown is the one for the arguments.

All names for parameters or members are provided in PascalCase format for simplicity. This doesn't preclude the actual name casing in the implementation. For example, camelCase is a usual choice for parameters. This specification doesn't attempt to enforce casing.

## The Factory

The `ConverterFactory` class is a static class with one public method, `Create`. This method takes the following parameters:
+ `DocumentationInputStream`: the stream containing data from the documentation file.
+ `CodeContractInputStream`: the stream containing data from the code contract file.
+ `Options`: a set of options stored in an instance of the `ConverterOptions` class, described in the [ConverterOptions Class](#converteroptions-class).
+ `MessageCallback`: a callback, described in the [Message Callback](#message-callback).

`DocumentationInputStream` must be seekable because its position is reset and it is read twice. If it is not seekable, `Create` throws `ArgumentException`.

It is the responsibility of the caller to ensure that data in `CodeContractInputStream` follows the data model specification of the version specified in this document.

The method creates an instance of the `Converter` class, initializes it with the provided values, and returns that instance.

### `ConverterOptions` Class

This class is public and only contains properties. All properties are set when an instance is created, and cannot be modified later.
+ `Version`: A string that can be the empty string.
+ `DisplayAlteredMethods`: a boolean value.
+ `JsonOptions`: an optional `System.Text.Json.JsonSerializerOptions` object. **This member can be null**.

The meaning of each property is explained in the rest of this document.

### Message Callback

This callback is called by the library to send messages to clients when one of the `Converter` methods is executed. The callback is an `Action<LogLevel, string>` delegate:
+ `LogLevel`: the message log level, an enum of type `Microsoft.Extensions.Logging.LogLevel`. If the library reports an error its value is `LogLevel.Error`. When sending messages that are not errors it represents the level of attention the client should take when receiving the message. The implementation uses `LogLevel.Information` but can send messages with `LogLevel.Debug` to indicate a conversion step is starting or is successful.
+ `string`: the message content.

If the callback throws an exception, the library handles it depending on the method that made the call:
+ `Convert`: the exception is caught, and then:
  * If it happened while notifying the client of some other exception, the exception is ignored (the next statement rethrows the exception being notified).
  * Otherwise `Convert` returns `false` to indicate failure.
+ `PrintPatterns`: the exception is not caught.
+ `PrintStats`: the exception is not caught.
+ `Dispose`: N/A, this method must not call the callback.

## `Converter` Class

The `Converter` class has several public properties and methods.

This class implements `IDisposable` to close streams it creates when disposed.

### Thread Safety

Multiple `Converter` instances can be created and their methods executed concurrently, with the following restrictions:
+ The same input stream must not be given as input to multiple calls of `ConverterFactory.Create`, otherwise this breaks thread-safety. The library behavior in this case is unspecified.
+ The same callback can be used by multiple instances of `Converter`, but then the callback must be thread-safe.

### Constructor

The (only) constructor is internal to make sure only the `ConverterFactory` class can create instances of `Converter`.

It takes as parameters values provided to the `Create` method of `ConverterFactory`.

### Properties

The first property is `IsConverted`. It is initially `false` and is set to `true` when the `Convert` method is executed successfully. This property is get only.

The second property is `CodeContractOutputStream`. This is a stream created during initialization and closed in `Dispose`. This property is get only. Its type is unspecified and could change from one version to another, with two requirements:
+ It must be seekable.
+ It must be held in memory, or be implemented in such a way that no exception occurs when truncating, setting the position or writing valid data into it.

Its content is undefined until the `Convert` method returns success, and then it contains the updated code contract ready to be deserialized.

### Fields

The class maintains the following fields:
+ `EncounteredPatternTable`: a dictionary associating strings to a count, initially empty. The purpose of this field is to list all encountered patterns, and to increment the count if a given pattern is encountered more than once.
+ `MethodCount`: the number of methods found when enumerating `<member>` elements that are methods.
+ `ConvertedPatternCount`: the number of patterns that were found matching a known pattern during the conversion of an `<exception>` tag to a precondition.
+ `ConvertedMethodCount`: the number of methods for which a pattern was found matching a known pattern when enumerating `<member>` elements that are methods.
+ `FullyConvertedMethodCount`: the number of methods for which all patterns were found matching a known pattern when enumerating `<member>` elements that are methods.

Where and how each of these fields is modified is specified in the rest of this document.

### Methods

Most methods are described in their own section. The table below provides a short description for each of them.

| Name | Return | Comment |
| ---- | ------- | ------- |
| `Convert` | `false` in case of error, otherwise `true` | Performs the conversion, described in the [Conversion](#conversion) section. |
| `PrintPatterns` | None | Prints patterns, described in the [Printing Patterns](#printing-patterns) section. |
| `PrintStats` | None | Prints stats, described in the [Printing Stats](#printing-stats) section. |
| `Dispose` | None | Disposes of the code contract output stream. |

Methods may throw exceptions as follows:
+ None of the methods throw an exception by itself. They don't contain explicit `throw` statements except when validating arguments (`null` arguments for instance) or state (the value of the `IsConverted` property).
+ If a call is made to an API that can throw an exception, and this exception is documented in the API, and it is not due to an invalid input from the client (input streams or option properties) the exception must be caught and the call treated as if the API returned an error.
+ Exceptions that occur because of an invalid input (`DocumentationInputStream` contains invalid XML for instance) and do not become an error (as specified in other sections) are just propagated to the client.

In the current version no call falls under the second rule: every API that can throw either operates on client input, is handled as specified in its own section, or is called in a way that cannot fail. The rule is there for future changes, and is best satisfied by choosing an API that reports failure without throwing (a `TryParse` method for instance) rather than by catching the exception.

`StackOverflowException` and `OutOfMemoryException` can be propagated freely to the caller.

## Conversion

This section describes the execution of the `Convert` method.

### Documentation

The documentation of this method must list the reasons for returning `false`. The reasons are:
+ The documentation input stream is valid XML (no exception is thrown while reading it) but some of its content does not match the specification in [Annex D of the C# language definition][csharp-definition-annex-d], or is not supported.
+ A member name in the documentation input stream is not supported. The ADPT library only supports a subset of names.
+ The code contract input stream cannot be deserialized to a valid `AssemblyContract` object.
+ The callback throws an exception.

The documentation of this method must also specify that the callback must be thread safe if `Convert` is called for multiple instances of the converter concurrently.

### State Check

Since `Convert` could be called multiple times, `IsConverted` must be `false` when called. If `IsConverted` is `true` the method throws `InvalidOperationException` immediately.

### Cleanup

Since a client could retry after a previous call to `Convert` that failed, after the state check all fields are reset. Specifically:
+ `EncounteredPatternTable`: `Clear` is called.
+ `MethodCount`: set to zero.
+ `ConvertedPatternCount`: set to zero.
+ `ConvertedMethodCount`: set to zero.
+ `FullyConvertedMethodCount`: set to zero.

It is up to the client to rewind the `CodeContractInputStream` stream.

The position in `DocumentationInputStream` is reset to 0.

The `CodeContractOutputStream` stream is truncated to a length of 0 and its position is reset to 0.

### Code Contract Deserialization

The code contract stream is deserialized using `System.Text.Json`, and using the optional `ConverterOptions.JsonOptions` if provided, from `CodeContractInputStream` as an `AssemblyContract` object (called the code contract in the remainder of this document).

If deserialization fails an error message is issued and the method exits immediately, returning `false`. All forms of failures are included, for instance exceptions due to an invalid `JsonOptions`.

The code contract is then checked for validity using the corresponding property defined in the data model extensions. If invalid, an error message is issued and the method exits immediately, returning `false`. A method contract whose `InheritDoc` member is `FullMethodName.Empty`, as produced by a previous conversion of an empty `<inheritdoc/>` element, is valid. So is a method signature, in the `Signature` member of a method contract or in its `InheritDoc` member, with parameters that are arrays, pointers, or passed by reference.

Next we create several dictionaries. These dictionaries are used to identify types and methods that are no longer documented and should be removed from the code contract.

The dictionaries are created using the following types:
+ `MethodDictionary` maps a type name to a list of `FullMethodName`.
+ `TypeAndMethodDictionary` maps a namespace name to a `MethodDictionary`.
+ `TypeDictionary` maps a namespace name to a list of type names.

The dictionaries below are populated using the deserialized code contract, by enumerating all items in `Namespaces` and using their `Namespace` member as key:
+ A `TypeAndMethodDictionary` called the undocumented method table. In this table elements can be removed from the lists of `FullMethodName`.
+ A `TypeDictionary` called the undocumented type table. In this table elements can be removed from the lists of type names.

A valid `AssemblyContract` object does not allow duplicate namespace names and type names, therefore these dictionaries can always be populated without error.

### Documentation Parsing

The `Convert` method loops through the documentation input stream, assuming XML format, one token at a time.

If an exception other than an exception thrown by the callback occurs during parsing, an error message is issued with details (the exception message for instance) and the exception is rethrown. If the callback itself throws an exception during this notification, that exception is discarded: we want the original exception to be rethrown.

If the method fails an error message is issued with details about the failure, and the method returns `false`.

The next sections describe the parsing of the documentation input stream.

### Assembly Parsing

If the method finds a valid `<assembly>` element it overwrites the code contract `Name` member. A valid `<assembly>` must:
+ Contain exactly one `<name>` element.
+ This element must not contain child elements, must contain a string value and the string must not be empty. This is the string that overwrites the `Name` member in the code contract.

Finding an invalid `<assembly>` is an error.

If the method finds a `<members>` element it enumerates its child elements. Children other than `<member>` are ignored.

We start with some variables that are initially the empty string, or zero:
+ The current namespace name.
+ The current type name.
+ The type parameter count.
+ The current type full name.
+ The current grouping type name and the current receiver name, used for extension blocks (see the [Extension Blocks](#extension-blocks) section).

We also start with an empty pending method table, described in the same section.

### Member Parsing

When the enumeration finds a new `<member>` element, it checks the following:
+ There must be a `name` attribute, the name is checked for validity (see below).
+ There can be zero or more `<param>` child elements.
+ There can be zero or more `<exception>` child elements.
+ There can be zero or more `<inheritdoc>` child elements.

Other children of `<member>` are ignored.

Validity of `name`:
+ The value must be a string of length at least 3 characters.
+ The second character must be `:`.

Finding an invalid `name` is an error.

If the first character is neither `T` nor `M` the `<member>` element is ignored. Otherwise, the substring of its value starting from position 2 is the attribute content.

### Type Parsing

If the first character is `T` the member is a type.

If the attribute content is the name of a marker type, as defined in the [Extension Blocks](#extension-blocks) section, the member is processed as specified in that section, and the rest of this section does not apply. Otherwise, the current grouping type name and the current receiver name are reset to the empty string, and the member is processed as follows.
+ The type full name is then the attribute content, and we know it is not empty.
+ The type full name must follow the format specified in [the data model specification][data-model-spec], *Declaring Type Signature* section, using the `TryParseDeclaringTypeSignature` method from the data model extensions. Having a type full name that does not meet this format is an error.
+ A namespace and type can be extracted from a valid value. They are then saved:
  * `NamespaceQualifiedName` becomes the current namespace name.
  * `Identifier` and `GenericParameterCount` are combined using `ToTypeName` to obtain the current type name.
  * `GenericParameterCount` is saved in the type parameter count and used later to validate method signatures.
  * The type full name is saved as the current type full name.

`<param>`, `<exception>` and `<inheritdoc>` elements are just ignored in this case.

Note that the documentation file does not tell a nested type from a type in a namespace of the same name. The library does not try to: `T:Ns.Outer.Inner` is processed as type `Inner` in namespace `Ns.Outer`.

With the namespace name and type name extracted, if the namespace is a key in the undocumented type table and the type name exists in the associated list, the type name is removed from the list.

### Method Parsing

If the first character is `M` the member is a method.
+ The method full name is then the attribute content, and we know it is not empty.
+ Finding a method full name that does not start with the current type full name followed by a dot, or if the current type full name is empty, is an error.
+ The method signature is then the substring of the content after the current type full name with the dot discarded.
+ Having a method signature that is empty is an error.
+ If the method signature begins with `<G>$`, the member is a skeleton member, processed as specified in the [Extension Blocks](#extension-blocks) section, and the rest of this section does not apply.
+ The method signature must follow the format specified in [the data model specification][data-model-spec], *Method Signature* section. Having a method signature that does not meet this format is an error. When checking the method signature with `TryParseMethodSignature` the count of generic type parameters for the enclosing type is the type parameter count.

Note that the rules on the current type full name matching the beginning of the method full name reject files where a type is not documented. This is expected, only fully documented types are supported.

It also rejects method names that are not identifiers or `#ctor` (the supported method name for constructors, see [the data model specification][data-model-spec] for what exactly is supported), a situation that can arise with undocumented nested types, or methods that are explicit interface implementations.

Also note that the documentation file does not tell an operator or a finalizer from an ordinary method with the same name (`op_Addition`, `Finalize`). The library does not try to: such members are processed as ordinary methods.

The method signature format of the data model follows the format of the documentation IDs written by the C# compiler, including for parameters that are arrays (`System.Int32[]`, `System.Double[0:,0:]`), pointers (`System.Byte*`), or passed by reference (`System.Int32@`, for a parameter declared with `ref`, `ref readonly`, `out` or `in`). The method signature is therefore taken as is from the `name` attribute, without conversion. As a consequence:
+ A method with such parameters is processed like any other method.
+ The documentation file does not tell the `ref`, `ref readonly`, `out` and `in` modifiers apart, and neither does the library.
+ A method signature that the data model extensions reject is an error. This includes parameters whose type is or contains a function pointer, parameter types nested deeper than the limit of the data model extensions, and arrays whose rank exceeds that of .NET.

`<param>`, `<exception>` and `<inheritdoc>` elements are checked for validity.

Validity of `<param>`:
+ This element must contain a `name` attribute with value a string.
+ The string must be a valid identifier according to [the data model specification][data-model-spec] (example: `foo`, `_Foo1234`, but not `@foo`).

Finding an invalid `<param>` is an error.

Validity of `<exception>`:
+ This element must contain a `cref` attribute with value a string.
+ The `cref` string must begin with `T:`, and `TryParseFullTypeName` from the data model extensions must return `true` for what follows. No prefix other than `T:` is supported.

Finding an invalid `<exception>` is an error.

The `FullTypeName` object returned by `TryParseFullTypeName` is called the exception type. In the rest of this document we will use the string equivalent as a shortcut for the exception type, i.e. `System.ArgumentException` for the exception type where `Namespace` is `System` and `TypeName` is `ArgumentException`.

If the exception type is neither `System.ArgumentException`, `System.ArgumentNullException` nor `System.ArgumentOutOfRangeException` the `<exception>` element is ignored.

The value of the `<exception>` element is then read as a string, including all child tags, and trimmed. If this value is the empty string, the element is ignored. Otherwise, this value is called the exception description.

While the exception description may contain child tags, it is treated as plain text in the rest of this document.

Validity of `<inheritdoc>`:
+ There can be at most one `<inheritdoc>` element. More than one is an error.
+ There must be no `<param>` or `<exception>` elements. Mixing inherited and explicit documentation is not supported.
+ This element can have no `cref` attribute. It is then called an empty `<inheritdoc/>` element: the documentation is inherited, but the method it is inherited from is not named.
+ If this element has a `cref` attribute, its value must begin with `M:` followed by a valid full method signature as defined by [the data model extensions specification][data-model-extensions-spec]. This is checked using the `TryParseFullMethodSignature` method of the data model extensions. This method returns a `FullMethodName` object when successful. In particular, an empty `cref` attribute (`cref=""`) is invalid. As for the method signature in the `name` attribute, parameters of the inherited method can be arrays, pointers, or passed by reference.
+ As an exception to the previous rule, a `cref` attribute that begins with `M:` or `P:` followed by the current type full name and `.<G>$` names a member of an extension block. Its validity is checked as specified in the [Extension Blocks](#extension-blocks) section.

The `<inheritdoc>` element value is ignored, only the `cref` attribute is considered.

Finding an invalid `<inheritdoc>` is an error.

If the `<inheritdoc>` is valid, the inherited method signature is:
+ For an empty `<inheritdoc/>` element, `FullMethodName.Empty`, as specified in [the data model specification][data-model-spec]. The library does not try to find the method the documentation is inherited from, typically in the base class or in an implemented interface: the documentation file does not contain the information needed to do so. This is left to the code that uses the code contract.
+ For a `cref` attribute that names a member of an extension block, there is no inherited method signature. The method is an implementation method or an extension property accessor, processed as specified in the [Extension Blocks](#extension-blocks) section.
+ Otherwise, the `FullMethodName` object obtained from parsing the part that follows `M:` in the `cref` attribute.

### Valid Method Parsing

If a `<member>` element is a valid method, then according to the rules of the preceding section:
+ We know the current namespace name and the current type name and they are not empty.
+ We know the method signature from the `name` attribute of `<member>` and it is not empty.
+ The method has zero or more parameters, obtained from `<param>` elements, that are valid identifiers as defined in the data model specification.
+ The method has zero or more exception descriptors, and for each of them:
  * The exception type is either `System.ArgumentException`, `System.ArgumentNullException` or `System.ArgumentOutOfRangeException`.
  * The exception description is a non-empty string.
+ The method may have an inherited method signature, possibly `FullMethodName.Empty`, in which case the lists of parameters and exceptions are empty.

The `MethodCount` field is incremented. This count encompasses all valid methods, whether they have an explicit or inherited documentation.

With the namespace name, the type name and the method signature, we check if the method exists in the list of methods in the undocumented method table. If it exists the method is removed from the list.

If the method is an implementation method, it is added to the pending method table, and we loop to consider the next member: the search and the merge described below are deferred until the corresponding skeleton member is read (see the [Extension Blocks](#extension-blocks) section). For any other method, they take place now.

We look in the code contract for all namespaces, types and methods for a match:
+ For a `NamespaceContract` object the value of `Namespace` must match the current namespace name.
+ For a `TypeContract` object the value of `Signature` must match the current type full name.
+ For a `MethodContract` object the value of `Signature` must match the current method signature.

If we find a match for the namespace, the current namespace code contract is the `NamespaceContract` object found in the code contract. Otherwise, it's a default `NamespaceContract` object created with the following:
+ `Namespace` is the current namespace name from the parsing result.
+ `Types` is an empty collection.

If we find a match for the type, the current type code contract is the `TypeContract` object found in the namespace code contract. Otherwise, it's a default `TypeContract` object created with the following:
+ `Signature` is the current type full name from the parsing result.
+ `Methods` is an empty collection.

If we find a match for the method, the current method code contract is the `MethodContract` object found in the type code contract. Otherwise, it's a default `MethodContract` object created with the following:
+ `Signature` is the method signature from the parsing result.
+ `InheritDoc` is set to `null` (this member is nullable).
+ `Preconditions`, `Postconditions` and `Exceptions` are empty collections.
+ `NoThrow` is `false`.

Note that the search is done in the code contract as updated by previous members, so a method documented twice appears only once.

### Method Contract Merge

If there is an inherited method signature the `InheritDoc` of the `MethodContract` object is replaced in the current method code contract, the `Preconditions`, `Postconditions` and `Exceptions` members are cleared, and `NoThrow` is set to `false`, removing the previous contract. This form of merge doesn't fail. This applies to an empty `<inheritdoc/>` element as well: `InheritDoc` is then set to `FullMethodName.Empty`.

Otherwise preconditions in this method contract are merged with parameters and exceptions from the `<member>` element, and with the receiver for an instance member of an extension block. This merge preserves every existing precondition that does not match a new one by `Exception` and `Description`, whether it was written by hand or generated by a previous conversion.

If the preconditions merge is successful the result is a new collection of `Precondition` items. The new preconditions replace old ones in the current method code contract. In this case, `InheritDoc` is set to `null`; `Postconditions`, `Exceptions` and `NoThrow` members are left untouched.

### After Merge

If the merge failed (for example if there is no inherited method signature and the list of exceptions is empty) we just loop to consider the next member. Existing preconditions and inherited method signature are kept as is, even if the documentation switched from inherited to explicit. This includes the case where all `<exception>` elements were removed from the documentation.

Otherwise, if the method was a match in the type code contract, the type code contract is updated with the new `MethodContract` object, otherwise this object is added to the list of methods for that type. We do the same replace-or-add operations for the `TypeContract` and `NamespaceContract` objects, to obtain the updated code contract.

If `DisplayAlteredMethods` is `true` in options, and the merge was successful, we send a message to the client with `LogLevel.Information` and the following content verbatim: `<namespace>.<type>.<method>.` where `<namespace>`, `<type>` and `<method>` are replaced with the current namespace name, current type name and current method signature, respectively.

We then loop to consider the next member.

### Extension Blocks

C# 14 adds extension blocks, declared in a static class with `extension(Type receiver) { ... }`. The compiler writes several `<member>` elements for each member of an extension block. The rest of this section is informative until the [Names](#names) subsection.

#### Documentation File Format

For the following source code:

```csharp
namespace Ns;

public static class E
{
    /// <param name="s">The receiver.</param>
    extension(string s)
    {
        /// <param name="count">The count.</param>
        /// <exception cref="System.ArgumentNullException"><paramref name="s"/> is null.</exception>
        /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="count"/> is negative or zero.</exception>
        public string Repeat(int count) => s;

        /// <param name="value">The value.</param>
        /// <exception cref="System.ArgumentNullException"><paramref name="value"/> is null.</exception>
        public static string Make(string value) => value;

        /// <summary>Gets the length.</summary>
        public int Len => s.Length;
    }
}
```

The compiler of the .NET 10 SDK writes the following documentation (`<summary>` elements are omitted):

```xml
<member name="T:Ns.E">
</member>
<member name="M:Ns.E.Repeat(System.String,System.Int32)">
    <inheritdoc cref="M:Ns.E.&lt;G&gt;$34505F560D9EACF86A87F3ED1F85E448.Repeat(System.Int32)"/>
</member>
<member name="M:Ns.E.Make(System.String)">
    <inheritdoc cref="M:Ns.E.&lt;G&gt;$34505F560D9EACF86A87F3ED1F85E448.Make(System.String)"/>
</member>
<member name="M:Ns.E.get_Len(System.String)">
    <inheritdoc cref="P:Ns.E.&lt;G&gt;$34505F560D9EACF86A87F3ED1F85E448.Len"/>
</member>
<member name="T:Ns.E.&lt;G&gt;$34505F560D9EACF86A87F3ED1F85E448.&lt;M&gt;$E31DE6B380D238974A52AE2E6A456BB0">
    <param name="s">The receiver.</param>
</member>
<member name="M:Ns.E.&lt;G&gt;$34505F560D9EACF86A87F3ED1F85E448.Repeat(System.Int32)">
    <param name="count">The count.</param>
    <exception cref="T:System.ArgumentNullException"><paramref name="s"/> is null.</exception>
    <exception cref="T:System.ArgumentOutOfRangeException"><paramref name="count"/> is negative or zero.</exception>
</member>
<member name="M:Ns.E.&lt;G&gt;$34505F560D9EACF86A87F3ED1F85E448.Make(System.String)">
    <param name="value">The value.</param>
    <exception cref="T:System.ArgumentNullException"><paramref name="value"/> is null.</exception>
</member>
<member name="P:Ns.E.&lt;G&gt;$34505F560D9EACF86A87F3ED1F85E448.Len">
</member>
```

In this section, names are given as they are read from the XML, after `&lt;` and `&gt;` are replaced with `<` and `>`.

The `<member>` elements are:
+ An implementation method in the static class, for each documented method of the block. It is the method that callers bind to. For an instance member, its first parameter is the receiver. Its documentation only contains an `<inheritdoc>` element whose `cref` attribute names the skeleton member.
+ For a property, its accessors are written as implementation methods (`get_Len(System.String)`), with a `P:` prefix in the `cref` attribute.
+ After all other members of the static class, a marker type for each block that has a documentation comment. It holds the documentation of the block, in particular the `<param>` element of the receiver. A block without a documentation comment has no marker type.
+ After each marker type, a skeleton member for each documented member of the block. It holds the documentation written on the member, without the receiver: its signature doesn't include the receiver parameter. The skeleton member doesn't tell a static member from an instance member.

The marker type and the skeleton members are members of a grouping type, `<G>$` followed by a hash, that is not documented. Several blocks with the same receiver type share one grouping type, and therefore the same name prefix for their skeleton members, but each documented block has its own marker type. Their receivers can have different names. The grouping type of a generic block has type parameters, and its name ends with `` `n ``, with `n` the number of type parameters.

The library writes a contract for the implementation method, which is the one callers bind to. It reads the marker types and the skeleton members to get the documentation, but never adds them to the code contract.

#### Names

The rest of this section is normative.

A grouping type name is a string made of `<G>$`, followed by one or more ASCII letters or digits, optionally followed by `` ` `` and a decimal number greater than zero with no leading zero. This number is the grouping arity. If it is absent, the grouping arity is zero.

A marker type name is a string made of `<M>$`, followed by one or more ASCII letters or digits.

The name of a marker type is the current type full name, followed by a dot, a grouping type name, a dot and a marker type name. The current type full name must not be empty.

The name of an extension member is the current type full name, followed by a dot, a grouping type name, a dot and a method signature. The method signature must follow the format specified in [the data model specification][data-model-spec], *Method Signature* section, and is checked with `TryParseMethodSignature` with the grouping arity as the count of generic type parameters for the enclosing type. This method signature is called the skeleton signature.

Only the format of the compiler of the .NET 10 SDK is supported. A type name that contains `<G>$` but is not the name of a marker type is rejected as specified in the [Type Parsing](#type-parsing) section, and is therefore an error.

#### Pending Method Table

The pending method table maps a string, the name of an extension member, to a list of pending methods. A pending method holds the following:
+ The current namespace name, current type name and current type full name when the implementation method was read.
+ The method signature of the implementation method.
+ The number of parameters of the implementation method, obtained from `TryParseMethodSignature`.

#### Marker Types

When a type member is a marker type:
+ There can be zero or one `<param>` child element. More than one is an error. If there is one, it is checked for validity as specified in the [Method Parsing](#method-parsing) section.
+ `<exception>` and `<inheritdoc>` elements are ignored.
+ The grouping type name in the name of the marker type becomes the current grouping type name.
+ The value of the `name` attribute of the `<param>` element becomes the current receiver name. Without a `<param>` element, the current receiver name is the empty string.

The current namespace name, the current type name, the type parameter count, the current type full name and the undocumented type table are not changed. The marker type is not added to the code contract.

#### Implementation Methods

A method whose `<inheritdoc>` element has a `cref` attribute that begins with `M:` followed by the current type full name and `.<G>$` is an implementation method. The rest of the `cref` attribute after `M:` must be the name of an extension member, otherwise it is an error.

An implementation method is a valid method, processed as specified in the [Valid Method Parsing](#valid-method-parsing) section: the `MethodCount` field is incremented and the method is removed from the undocumented method table. Then a pending method is created from it and added at the end of the list associated with the name of the extension member in the pending method table. If the table has no entry for this name, one is created with an empty list first.

Note that this also applies to an ordinary method of the static class that inherits its documentation from an extension member of the same class: it receives the documentation of that member.

#### Extension Property Accessors

A method whose `<inheritdoc>` element has a `cref` attribute that begins with `P:` followed by the current type full name and `.<G>$` is an extension property accessor. The rest of the `cref` attribute is not checked.

An extension property accessor is ignored, like a property: the [Valid Method Parsing](#valid-method-parsing) section does not apply. The `MethodCount` field is not incremented, the undocumented method table is not changed, and nothing is added to the code contract. As a consequence, a method contract for this accessor in the code contract input stream is removed when [closing up](#closing-up).

The `<member>` elements of extension properties themselves, with a `P:` prefix, are ignored as specified in the [Member Parsing](#member-parsing) section.

#### Skeleton Members

When a method member is a skeleton member:
+ The attribute content must be the name of an extension member, otherwise it is an error.
+ `<param>`, `<exception>` and `<inheritdoc>` elements are checked for validity as specified in the [Method Parsing](#method-parsing) section, and the inherited method signature, if any, is obtained the same way. A `cref` attribute of `<inheritdoc>` that names a member of an extension block is an error: inheriting the documentation of an extension member from another extension member is not supported.
+ The receiver name of the skeleton member is the current receiver name if the grouping type name in the name of the extension member is the current grouping type name. Otherwise, it is the empty string.
+ The attribute content must be a key of the pending method table, otherwise it is an error. The entry is removed from the table, and its list of pending methods is processed in order.

A skeleton member is not a valid method in the sense of the [Valid Method Parsing](#valid-method-parsing) section: the `MethodCount` field is not incremented, the undocumented method table is not changed, and the skeleton member is not added to the code contract.

For each pending method, the number of parameters of the implementation method is compared to the number of parameters of the skeleton signature:
+ If it is greater by one, the member is an instance member, and the first parameter of the implementation method is the receiver.
+ If they are equal, the member is a static member.
+ Otherwise it is an error.

The parameters of the pending method are the parameters of the skeleton member, obtained from its `<param>` elements. The receiver is not one of them: for an instance member, the receiver name of the skeleton member is used as the receiver of the pending method, as specified in the [Converting Exceptions To Preconditions](#converting-exceptions-to-preconditions) section. For a static member, or if the receiver name is the empty string, the pending method has no receiver.

The exceptions and the inherited method signature of the pending method are those of the skeleton member.

The pending method is then processed as specified in the [Valid Method Parsing](#valid-method-parsing) section, from the search in the code contract onward, using the namespace name, type name, type full name and method signature of the pending method instead of the current values. This includes the [Method Contract Merge](#method-contract-merge) and the [After Merge](#after-merge) sections, except that we don't loop to consider the next member until all pending methods of the list have been processed. In particular, when the skeleton member has explicit documentation, `InheritDoc` is set to `null` in the method contract of the implementation method, and the message sent when `DisplayAlteredMethods` is `true` names the implementation method.

For example, the documentation file in the [Documentation File Format](#documentation-file-format) section produces:
+ For `Repeat(System.String,System.Int32)`, the receiver `s` and the parameter `count`, and the preconditions `s is not null` and `count > 0`, from the patterns `<paramref name="|R|"/> is null.` and `<paramref name="|P1|"/> is negative or zero.`.
+ For `Make(System.String)`, the parameter `value`, and the precondition `value is not null`.
+ Nothing for `get_Len(System.String)`.

Note that a block without a documentation comment has no marker type. The receiver name of its skeleton members is then the receiver name of the last marker type read, if it has the same grouping type name, or the empty string. In both cases, a pattern that names the receiver of this block is not converted, because it contains a `<paramref>` element that was not replaced.

### Closing Up

After all members have been enumerated, the pending method table must be empty. A pending method left in the table, for which no skeleton member was found, is an error.

The documentation stream is reset back to position 0, then we calculate the byte-based hash from start to end using SHA256. The hash is then converted to a string in Base64URL format with no padding and the code contract is updated with this new hash.

The library does not try to handle the case where the documentation stream is modified between the parsing phase and the hash calculation phase. It is the responsibility of the caller to avoid this situation.

If `Version` from the `ConverterOptions` object is not empty, its content overrides the code contract version.

The undocumented type table is also enumerated:
+ For a given namespace, for all type names existing in the list of types from that namespace:
  * We locate the `NamespaceContract` entry by its namespace name, and in that object the `TypeContract` entry by its type full name formed from the namespace name and the type name. This entry is removed from the `Types` list.
  * If the `Types` list becomes empty after a removal, the `NamespaceContract` is removed from the `Namespaces` list. Existing empty lists are left untouched.

The undocumented method table is enumerated:
+ For a given namespace, for all type names in the `MethodDictionary`, for all `FullMethodName`:
  * We locate the `NamespaceContract` entry by its namespace name, and in that object the `TypeContract` entry by its type full name.
  * If the `NamespaceContract` or the `TypeContract` cannot be found it has been removed by the previous step. Otherwise in that object we locate the `MethodContract` by its signature. This entry is removed from the `Methods` list.

After these two removal operations any namespace, type or method no longer documented should have been removed from the code contract. Types that are documented, but no longer contain any documented methods are not removed, though now the `Methods` collection is empty for them.

The updated code contract is then serialized to JSON format, using the serializer from the `System.Text.Json` namespace and options from the `JsonOptions` member of `ConverterOptions`. The serialized result is written in the `CodeContractOutputStream` stream, then the stream's position is reset to 0. Given the requirements on the output stream, any exception thrown can only be due to an invalid `JsonOptions`, a client error, and is not caught.

Finally, the `Convert` method sets the `IsConverted` property to `true` and returns `true` to indicate success.

## Merging Preconditions

This section describes how preconditions that already exist in a method code contract are merged with new ones from `<param>` and `<exception>` elements found during the parsing of the documentation stream.

We begin with the following:
+ A list of `Precondition` items.
+ A list of parameters. Each parameter is a valid identifier as defined in the data model specification.
+ An optional receiver, for an instance member of an extension block (see the [Extension Blocks](#extension-blocks) section). The receiver is a valid identifier as defined in the data model specification.
+ A list of exceptions. Each exception has a type that is either `System.ArgumentException`, `System.ArgumentNullException` or `System.ArgumentOutOfRangeException`, and a non-empty description string.

If the list of exceptions is empty, the merge fails immediately.

Otherwise, we loop through all exceptions, and for each of them do the following.

First we try to obtain a new `Precondition` object from the parameters, the receiver if any, and this exception. How to obtain it is described in the [Converting Exceptions To Preconditions](#converting-exceptions-to-preconditions) section.

If we can obtain the new precondition we try to find a match in the existing list of `Precondition` items. A match is found if:
+ The `Exception` member in the existing `Precondition` matches the exception type: the `Namespace` and `TypeName` members both match.
+ The `Description` member in the existing `Precondition` matches the exception description.

If a match is found, the first matching `Precondition` item in the list is replaced by the new one; other matching items are left untouched. Otherwise, the new one is added at the end.

We then process the next exception.

Note that the library cannot tell a hand-made precondition from one generated by a previous conversion, and never removes a precondition it cannot match.

As a consequence, a generated precondition outlives the documentation it came from:
+ If the text of an `<exception>` element changes, the precondition generated from the old text is kept and a new one is added.
+ If an `<exception>` element is removed, the precondition generated from it is kept.

This is intended. Removing preconditions that are no longer relevant is left to whoever maintains the code contract.

If at least one exception was converted to a precondition successfully, the `ConvertedMethodCount` field is incremented. In this case, if all exceptions could be converted successfully as well then the `FullyConvertedMethodCount` field is also incremented.

If no exception was converted, the merge fails.

With all exceptions processed and at least one converted, the updated list of `Precondition` items is sorted, using the following orders:
+ The `Exception` member, with `System.ArgumentNullException` first then `System.ArgumentOutOfRangeException` then `System.ArgumentException`. All other exception types are ordered after them, `Namespace` first, then `TypeName` for identical namespaces, using ordinal string comparison.
+ The `Description` member, with non-empty descriptions before empty ones (this section doesn't add preconditions with an empty description, but there can be some in the list we start with).

Note that the `Condition` member is not mentioned in the sorting order. The library will use a sorting algorithm that leaves the existing ordering unchanged for items that are neither lesser nor greater than others. The order of existing preconditions thus remains untouched if it doesn't conflict with added preconditions.

The sorted collection is then returned as the merged list of preconditions.

## Converting Exceptions To Preconditions

The conversion takes place with the following data taken from parsing the documentation stream:
+ A list of parameters. Each parameter is a valid identifier as defined in the data model specification.
+ An optional receiver, a valid identifier as defined in the data model specification.
+ An exception.
  * The exception type that is either `System.ArgumentException`, `System.ArgumentNullException` or `System.ArgumentOutOfRangeException`.
  * The exception description is a non-empty string.

For each parameter, we try to find a corresponding `<paramref name="parameter"/>` (with `"parameter"` replaced with the parameter identifier, keeping quotes). If found, we replace the occurrence in the description with `<paramref name="|Pn|"/>` where `n` is the nth parameter, starting at one. For example, the replacement for a reference to the first parameter will be with the string `<paramref name="|P1|"/>`.

If there is a receiver, after the parameters we try to find a corresponding `<paramref name="receiver"/>` in the same way, with `"receiver"` replaced with the receiver identifier, and if found we replace the occurrence with `<paramref name="|R|"/>`. The receiver is not numbered: in `Repeat(int count)`, a member of `extension(string s)`, `count` is `|P1|` and `s` is `|R|`.

Any whitespace between `"` and `/>` in the source string is discarded before trying to find the corresponding parameter or receiver. Other formatting that would be a valid `paramref` element in the documentation, such as a line break, is not supported.

Then, each occurrence of `<see langword="keyword"/>` where `"keyword"` is either `"true"`, `"false"` or `"null"` is replaced with `true`, `false` and `null`, respectively. For example, `<see langword="true"/>` is replaced with `true`.

Any whitespace between `"` and `/>` in the source string is discarded when considering occurrences of `<see langword`. Other formatting that would be a valid `see` element in the documentation, such as a line break, is not supported.

Note that undocumented parameters and unsupported keywords result in incomplete replacement, and when compared to known patterns (see below) will never match. This is expected, only well-documented methods -- and only a limited set of keywords -- are supported.

All replacements are repeated to replace all existing occurrences, not just the first.

Once `paramref` and `see langword` have been replaced, formatting is normalized:
+ All line breaks are replaced with a single whitespace.
+ All contiguous occurrences of whitespace are replaced with a single whitespace.
+ The result is trimmed on both sides.

The result is a (normalized) sentence, now called a pattern, that is compared to a list of known patterns, each pattern being associated to a condition.

A known pattern that contains `|R|` is only considered if there is a receiver. Without a receiver, a description cannot produce such a pattern unless it contains `<paramref name="|R|"/>` literally, and this rule keeps the result of a conversion without receiver the same as in version 1.2.

If a match is found, the `ConvertedPatternCount` field is incremented.

In any case, whether a match is found or not, `EncounteredPatternTable` is updated. If the pattern already exists in `EncounteredPatternTable` we increment its count; otherwise, we add the pattern to that table, with the initial count value set to one.

The table below provides the list of known patterns and their associated condition.

| Pattern | Condition |
| ------- | --------- |
| `<paramref name="\|P1\|"/> is null.` | `\|P1\| is not null` |
| `<paramref name="\|P2\|"/> is null.` | `\|P2\| is not null` |
| `<paramref name="\|R\|"/> is null.` | `\|R\| is not null` |
| `<paramref name="\|P2\|"/> was outside the bounds of <paramref name="\|P1\|"/>, or <paramref name="\|P3\|"/> was negative, or the range specified by the combination of <paramref name="\|P2\|"/> and <paramref name="\|P3\|"/> exceed the length of <paramref name="\|P1\|"/>.` | `\|P2\| >= 0 && \|P3\| >= 0 && \|P2\| + \|P3\| <= \|P1\|.Length` |
| `<paramref name="\|P2\|"/> is outside the bounds of <paramref name="\|P1\|"/>. -or- <paramref name="\|P3\|"/> is negative. -or- The range specified by the combination of <paramref name="\|P2\|"/> and <paramref name="\|P3\|"/> exceeds the length of <paramref name="\|P1\|"/>.` | `\|P2\| >= 0 && \|P3\| >= 0 && \|P2\| + \|P3\| <= \|P1\|.Length` |
| `The sum of <paramref name="\|P2\|"/> and <paramref name="\|P3\|"/> is larger than the <paramref name="\|P1\|"/> length.` | `\|P2\| + \|P3\| <= \|P1\|.Length` |
| `<paramref name="\|P2\|"/> or <paramref name="\|P3\|"/> is negative.` | `\|P2\| >= 0 && \|P3\| >= 0` |
| `<paramref name="\|P1\|"/> is negative or zero.` | `\|P1\| > 0` |
| `<paramref name="\|P2\|"/> is negative, or is greater than the length of <paramref name="\|P1\|"/>.` | `\|P2\| >= 0 && \|P2\| <= \|P1\|.Length` |

If the pattern matches one of them, we take the corresponding condition and generate a new `Precondition` object:
+ The `Condition` member is the condition found when looking for the pattern. Any occurrence of `|Pn|` with `n` the n-th parameter is replaced with the parameter name, and any occurrence of `|R|` with the receiver name. For example, if the name of the second parameter is `buffer` and the pattern `<paramref name="|P2|"/> is null.` is found, the condition should read `buffer is not null`. When the parameter or receiver name is a keyword, as listed by the `keyword` production in the [*Keywords* section of the C# language definition][csharp-definition-keywords], the substitution adds a `@` prefix: if the parameter name is `class` then the resulting condition is `@class is not null`. Contextual keywords are not prefixed.
+ The `Exception` member is the exception type.
+ The `Description` member is the exception description, before any replacement.

This is the `Precondition` object returned for a successful conversion.

## Printing Patterns

This section describes the execution of the `PrintPatterns` method. This method can be called more than once, though in this case the result may not be user-friendly.

`PrintPatterns` takes one parameter: `MaxPatternToDisplay`, an int value that must be equal to or greater than zero, otherwise `ArgumentOutOfRangeException` is thrown.

The value of `IsConverted` must be `true`, otherwise the method throws `InvalidOperationException`.

The `EncounteredPatternTable` field contains for each key an associated count. The method performs the following:
+ Create a new list from the list of keys.
+ Sort this list with the patterns having the highest count first. If two patterns have the same count, they are sorted in descending order using ordinal string comparison. Since keys are distinct, this comparison never finds two patterns equal, and the final order is always the same.
+ The list is then clipped according to the `MaxPatternToDisplay` parameter.
+ Finally, each remaining key is sent to the client, with `LogLevel.Information`, as a message of the following form `Pattern '<key>' found <count> time(s).` where `<key>` is the key and `<count>` the count used to sort patterns, formatted using the current culture.

## Printing Stats

This section describes the execution of the `PrintStats` method. This method can be called more than once, though in this case the result may not be user-friendly. The value of `IsConverted` must be `true`, otherwise the method throws `InvalidOperationException`.

We calculate the value of the number of patterns not converted as follows:
+ Take the sum of all counts from the `EncounteredPatternTable` dictionary.
+ Subtract the value of `ConvertedPatternCount`.

This value is called the non-converted pattern count.

The method sends messages back to the client. Each message uses `LogLevel.Information` and takes the form `<message>: <value>.`.

For each message the value at the end is taken from the non-converted pattern count or from a field, as specified in the following table:

| Message | Value |
| ------- | ----- |
| `Number of methods` | `MethodCount` |
| `Number of patterns converted` | `ConvertedPatternCount` |
| `Number of patterns not converted` | non-converted pattern count |
| `Number of methods for which at least one pattern was converted` | `ConvertedMethodCount` |
| `Number of methods for which all patterns were converted` | `FullyConvertedMethodCount` |

For example the first message is `Number of methods: 12.` (12 is a made-up number for our example).

The table above also specifies the order in which messages are sent.

The value is formatted using the current culture.

## Features That May Be Considered In The Future

If developers have room to make some design choices, they can use this section as a guideline. Features described below are not required to be available in the current version of the ADPT library.

### Anonymous Parameter Names

Sometimes the same condition is duplicated for different parameters. For example `<paramref name="|P1|"/> is null.`, `<paramref name="|P2|"/> is null.` and so on. Instead of duplicating the condition for each parameter, we could use a single condition with anonymous parameter names. In this case, our example could become `<paramref name="|P#|"/> is null.` instead, with `#` a placeholder for any parameter number.

### Associating Multiple Patterns And Multiple Conditions

Sometimes different patterns can be associated with the same condition. And sometimes the condition is a logical AND of several independent conditions. Instead of duplicating the condition for each pattern, and to make conditions simpler, we could associate a list of patterns to a list of conditions.

### Async Conversion

Since `Convert` works on streams we should use async methods to read and write data. This would require the `Convert` method to be async. For completeness the callback should be async as well.

### External Pattern List

To let the list of patterns and conditions evolve without having to recompile the library, we could store them in an external file. This file would be read once by the factory (from a stream) and its content reused by each instance of the converter.

### Support Of Other Prefixes

The core library currently only supports the `T` or `M` prefixes in the `name` attribute of a `<member>` element. This support could be extended to more prefixes such as `E` and `F`.

### Extension Properties

Extension properties are ignored, like ordinary properties (see the [Extension Blocks](#extension-blocks) section). If properties become supported, the accessors of extension properties could be supported the same way as extension methods.

### Inheriting From Extension Members

The core library only supports an `<inheritdoc>` element that names an extension member in a method of the same static class. Inheriting the documentation of an extension member from a method of another type, or from another extension member, could be supported by resolving the `cref` attribute the same way, through the pending method table.

### Culture Option

The core library currently uses the current culture to format messages in `PrintPatterns` and `PrintStats`. The client should be able to specify which culture to use, keeping the current culture the default.

### Description normalization

The exception description depends on how the implementation reads the content of the `<exception>` element. We should normalize the way child tags are read, to keep the whitespace before `/>` consistent, for instance.

[csharp-definition-annex-d]: https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/documentation-comments
[csharp-definition-keywords]: https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/lexical-structure#644-keywords
[data-model-spec]: https://github.com/C-Sharp-V/DataModel/blob/master/Doc/DataModel-Specification.md
[data-model-extensions-spec]: https://github.com/C-Sharp-V/DataModelExtensions/blob/master/Doc/DataModelExtensions-Specification.md
