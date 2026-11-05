namespace CSharpV.Adpt.Core.Test;

using System;
using CSharpV.Models;
using NUnit.Framework;

[TestFixture]
internal sealed class ConversionStateTests
{
    private const string Namespace = "Ns";
    private const string OtherNamespace = "Other";
    private const string FooName = "Foo";
    private const string FooFullName = "Ns.Foo";
    private const string GenericName = "Bar`1";
    private const string GenericFullName = "Ns.Bar`1";
    private const string OtherName = "Baz";
    private const string OtherFullName = "Other.Baz";
    private const string RunSignature = "Run()";
    private const string StopSignature = "Stop()";

    [Test]
    public void TestCreate()
    {
        AssemblyContract Contract = CreateContract();

        ConversionState State = new(Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(State.Contract, Is.SameAs(Contract));
        Assert.That(State.CurrentNamespace, Is.Empty);
        Assert.That(State.CurrentTypeName, Is.Empty);
        Assert.That(State.TypeParameterCount, Is.Zero);
        Assert.That(State.CurrentTypeFullName, Is.Empty);
        Assert.That(State.DocumentedTypeTable, Is.Empty);
        Assert.That(State.CurrentGroupingName, Is.Empty);
        Assert.That(State.CurrentReceiverName, Is.Empty);
        Assert.That(State.PendingMethodTable, Is.Empty);
    }

    [Test]
    public void TestCreateUndocumentedTypes()
    {
        ConversionState State = new(CreateContract());

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(State.UndocumentedTypeTable.Keys, Is.EquivalentTo([Namespace, OtherNamespace]));
        Assert.That(State.UndocumentedTypeTable[Namespace], Is.EqualTo([FooName, GenericName]));
        Assert.That(State.UndocumentedTypeTable[OtherNamespace], Is.EqualTo([OtherName]));
    }

    [Test]
    public void TestCreateUndocumentedMethods()
    {
        ConversionState State = new(CreateContract());

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(State.UndocumentedMethodTable.Keys, Is.EquivalentTo([Namespace, OtherNamespace]));
        Assert.That(State.UndocumentedMethodTable[Namespace].Keys, Is.EquivalentTo([FooName, GenericName]));
        Assert.That(State.UndocumentedMethodTable[Namespace][FooName],
                    Is.EqualTo([new FullMemberName(Namespace, FooName, RunSignature), new FullMemberName(Namespace, FooName, StopSignature)]));
        Assert.That(State.UndocumentedMethodTable[Namespace][GenericName], Is.EqualTo([new FullMemberName(Namespace, GenericName, RunSignature)]));
    }

    [Test]
    public void TestCreateEmptyNamespace()
    {
        ConversionState State = new(ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace)));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(State.UndocumentedTypeTable[Namespace], Is.Empty);
        Assert.That(State.UndocumentedMethodTable[Namespace], Is.Empty);
    }

    [Test]
    public void TestCreateNestedType()
    {
        const string NestedName = "Outer`1.Inner`1";
        const string NestedFullName = "Ns.Outer`1.Inner`1";

        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace, ContractBuilder.Type(NestedFullName, ContractBuilder.Method("Run(`1)"))));

        ConversionState State = new(Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(State.UndocumentedTypeTable[Namespace], Is.EqualTo([NestedName]));
        Assert.That(State.UndocumentedMethodTable[Namespace][NestedName], Is.EqualTo([new FullMemberName(Namespace, NestedName, "Run(`1)")]));
    }

    [Test]
    public void TestCreateInvalidTypeSignatureIgnored()
    {
        AssemblyContract Contract = ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace,
                                                                                       ContractBuilder.Type("Ns.Foo`", ContractBuilder.Method(RunSignature)),
                                                                                       ContractBuilder.Type(FooFullName, ContractBuilder.Method(RunSignature))));

        ConversionState State = new(Contract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(State.UndocumentedTypeTable[Namespace], Is.EqualTo([FooName]));
        Assert.That(State.UndocumentedMethodTable[Namespace].Keys, Is.EquivalentTo([FooName]));
    }

    [Test]
    public void TestAddDocumentedType()
    {
        ConversionState State = new(CreateContract());

        State.AddDocumentedType(Namespace, GenericName, typeParameterCount: 1, GenericFullName);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(State.CurrentNamespace, Is.Empty);
        Assert.That(State.CurrentTypeName, Is.Empty);
        Assert.That(State.TypeParameterCount, Is.Zero);
        Assert.That(State.CurrentTypeFullName, Is.Empty);
        Assert.That(State.UndocumentedTypeTable[Namespace], Is.EqualTo([FooName]));
    }

    [Test]
    public void TestAddDocumentedTypeUnknownNamespace()
    {
        const string UnknownNamespace = "Unknown";
        const string UnknownFullName = "Unknown.Foo";

        ConversionState State = new(CreateContract());

        State.AddDocumentedType(UnknownNamespace, FooName, typeParameterCount: 0, UnknownFullName);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(State.UndocumentedTypeTable[Namespace], Is.EqualTo([FooName, GenericName]));
        Assert.That(State.UndocumentedTypeTable.Keys, Is.EquivalentTo([Namespace, OtherNamespace]));
    }

    [Test]
    public void TestAddDocumentedTypeResetsMarker()
    {
        ConversionState State = new(CreateContract());
        State.SetCurrentMarker("<G>$AB12", "s");

        State.AddDocumentedType(Namespace, FooName, typeParameterCount: 0, FooFullName);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(State.CurrentGroupingName, Is.Empty);
        Assert.That(State.CurrentReceiverName, Is.Empty);
    }

    [Test]
    public void TestAddDocumentedTypeTwice()
    {
        ConversionState State = new(CreateContract());
        State.AddDocumentedType(Namespace, GenericName, typeParameterCount: 1, GenericFullName);

        State.AddDocumentedType(Namespace, GenericName, typeParameterCount: 2, GenericFullName);
        bool IsFound = State.TrySetCurrentType($"{GenericFullName}.{RunSignature}");

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(State.TypeParameterCount, Is.EqualTo(2));
    }

    [Test]
    public void TestTrySetCurrentType()
    {
        ConversionState State = new(CreateContract());
        State.AddDocumentedType(Namespace, FooName, typeParameterCount: 0, FooFullName);
        State.AddDocumentedType(Namespace, GenericName, typeParameterCount: 1, GenericFullName);

        bool IsFound = State.TrySetCurrentType($"{FooFullName}.{RunSignature}");

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(State.CurrentNamespace, Is.EqualTo(Namespace));
        Assert.That(State.CurrentTypeName, Is.EqualTo(FooName));
        Assert.That(State.TypeParameterCount, Is.Zero);
        Assert.That(State.CurrentTypeFullName, Is.EqualTo(FooFullName));
    }

    [Test]
    public void TestTrySetCurrentTypeNested()
    {
        const string OuterName = "Outer`1";
        const string OuterFullName = "Ns.Outer`1";
        const string InnerName = "Outer`1.Inner`1";
        const string InnerFullName = "Ns.Outer`1.Inner`1";

        ConversionState State = new(CreateContract());
        State.AddDocumentedType(Namespace, OuterName, typeParameterCount: 1, OuterFullName);
        State.AddDocumentedType(Namespace, InnerName, typeParameterCount: 2, InnerFullName);

        bool IsInnerFound = State.TrySetCurrentType($"{InnerFullName}.Run(`1)");
        string InnerTypeName = State.CurrentTypeName;
        int InnerTypeParameterCount = State.TypeParameterCount;
        string InnerTypeFullName = State.CurrentTypeFullName;
        bool IsOuterFound = State.TrySetCurrentType($"{OuterFullName}.{StopSignature}");

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsInnerFound, Is.True);
        Assert.That(InnerTypeName, Is.EqualTo(InnerName));
        Assert.That(InnerTypeParameterCount, Is.EqualTo(2));
        Assert.That(InnerTypeFullName, Is.EqualTo(InnerFullName));
        Assert.That(IsOuterFound, Is.True);
        Assert.That(State.CurrentNamespace, Is.EqualTo(Namespace));
        Assert.That(State.CurrentTypeName, Is.EqualTo(OuterName));
        Assert.That(State.TypeParameterCount, Is.EqualTo(1));
        Assert.That(State.CurrentTypeFullName, Is.EqualTo(OuterFullName));
    }

    [TestCase("Ns.FooBar.Run")]
    [TestCase("Ns.Foo")]
    [TestCase("Ns.Fo.Run")]
    [TestCase("Other.Foo.Run")]
    [TestCase("Run")]
    public void TestTrySetCurrentTypeNotFound(string memberFullName)
    {
        ConversionState State = new(CreateContract());
        SetCurrentType(State, Namespace, FooName, typeParameterCount: 0, FooFullName);
        State.AddDocumentedType(Namespace, GenericName, typeParameterCount: 1, GenericFullName);

        bool IsFound = State.TrySetCurrentType(memberFullName);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(State.CurrentNamespace, Is.EqualTo(Namespace));
        Assert.That(State.CurrentTypeName, Is.EqualTo(FooName));
        Assert.That(State.CurrentTypeFullName, Is.EqualTo(FooFullName));
    }

    [Test]
    public void TestTrySetCurrentTypeKeepsMarker()
    {
        const string Grouping = "<G>$AB12";
        const string Receiver = "s";

        ConversionState State = new(CreateContract());
        State.AddDocumentedType(Namespace, FooName, typeParameterCount: 0, FooFullName);
        State.SetCurrentMarker(Grouping, Receiver);

        bool IsFound = State.TrySetCurrentType($"{FooFullName}.{RunSignature}");

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.True);
        Assert.That(State.CurrentGroupingName, Is.EqualTo(Grouping));
        Assert.That(State.CurrentReceiverName, Is.EqualTo(Receiver));
    }

    [Test]
    public void TestSetMethodDocumented()
    {
        ConversionState State = new(CreateContract());
        SetCurrentType(State, Namespace, FooName, typeParameterCount: 0, FooFullName);

        State.SetMethodDocumented(RunSignature);

        Assert.That(State.UndocumentedMethodTable[Namespace][FooName], Is.EqualTo([new FullMemberName(Namespace, FooName, StopSignature)]));
    }

    [Test]
    public void TestSetMethodDocumentedUnknownMethod()
    {
        ConversionState State = new(CreateContract());
        SetCurrentType(State, Namespace, FooName, typeParameterCount: 0, FooFullName);

        State.SetMethodDocumented("Unknown()");

        Assert.That(State.UndocumentedMethodTable[Namespace][FooName], Has.Count.EqualTo(2));
    }

    [Test]
    public void TestSetMethodDocumentedUnknownNamespace()
    {
        ConversionState State = new(CreateContract());
        SetCurrentType(State, "Unknown", FooName, typeParameterCount: 0, "Unknown.Foo");

        State.SetMethodDocumented(RunSignature);

        Assert.That(State.UndocumentedMethodTable[Namespace][FooName], Has.Count.EqualTo(2));
    }

    [Test]
    public void TestSetMethodDocumentedUnknownType()
    {
        ConversionState State = new(CreateContract());
        SetCurrentType(State, Namespace, "Unknown", typeParameterCount: 0, "Ns.Unknown");

        State.SetMethodDocumented(RunSignature);

        Assert.That(State.UndocumentedMethodTable[Namespace][FooName], Has.Count.EqualTo(2));
    }

    [Test]
    public void TestFindMethodExisting()
    {
        AssemblyContract Contract = CreateContract();
        ConversionState State = new(Contract);

        SetCurrentType(State, Namespace, FooName, typeParameterCount: 0, FooFullName);

        MethodContract Method = State.FindMethod(State.GetCurrentLocation(StopSignature), out NamespaceContract NamespaceContract, out TypeContract TypeContract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(NamespaceContract, Is.SameAs(Contract.Namespaces[0]));
        Assert.That(TypeContract, Is.SameAs(Contract.Namespaces[0].Types[0]));
        Assert.That(Method, Is.SameAs(Contract.Namespaces[0].Types[0].Methods[1]));
    }

    [Test]
    public void TestFindMethodNewMethod()
    {
        const string NewSignature = "New()";

        AssemblyContract Contract = CreateContract();
        ConversionState State = new(Contract);

        SetCurrentType(State, Namespace, FooName, typeParameterCount: 0, FooFullName);

        MethodContract Method = State.FindMethod(State.GetCurrentLocation(NewSignature), out NamespaceContract NamespaceContract, out TypeContract TypeContract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(NamespaceContract, Is.SameAs(Contract.Namespaces[0]));
        Assert.That(TypeContract, Is.SameAs(Contract.Namespaces[0].Types[0]));
        Assert.That(Method, Is.EqualTo(ContractBuilder.Method(NewSignature)));
    }

    [Test]
    public void TestFindMethodNewType()
    {
        const string NewName = "New";
        const string NewFullName = "Ns.New";

        AssemblyContract Contract = CreateContract();
        ConversionState State = new(Contract);

        SetCurrentType(State, Namespace, NewName, typeParameterCount: 0, NewFullName);

        MethodContract Method = State.FindMethod(State.GetCurrentLocation(RunSignature), out NamespaceContract NamespaceContract, out TypeContract TypeContract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(NamespaceContract, Is.SameAs(Contract.Namespaces[0]));
        Assert.That(TypeContract, Is.EqualTo(ContractBuilder.Type(NewFullName)));
        Assert.That(Method, Is.EqualTo(ContractBuilder.Method(RunSignature)));
    }

    [Test]
    public void TestFindMethodNewNamespace()
    {
        const string NewNamespace = "New";
        const string NewFullName = "New.Foo";

        ConversionState State = new(CreateContract());
        SetCurrentType(State, NewNamespace, FooName, typeParameterCount: 0, NewFullName);

        MethodContract Method = State.FindMethod(State.GetCurrentLocation(RunSignature), out NamespaceContract NamespaceContract, out TypeContract TypeContract);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(NamespaceContract, Is.EqualTo(ContractBuilder.Namespace(NewNamespace)));
        Assert.That(TypeContract, Is.EqualTo(ContractBuilder.Type(NewFullName)));
        Assert.That(Method, Is.EqualTo(ContractBuilder.Method(RunSignature)));
    }

    [Test]
    public void TestReplaceOrAddReplacesMethod()
    {
        AssemblyContract Contract = CreateContract();
        ConversionState State = new(Contract);

        SetCurrentType(State, Namespace, FooName, typeParameterCount: 0, FooFullName);
        MethodContract Method = State.FindMethod(State.GetCurrentLocation(RunSignature), out NamespaceContract NamespaceContract, out TypeContract TypeContract);
        MethodContract Updated = Method with { Contract = Method.Contract with { Preconditions = [SampleMembers.NullPrecondition] } };

        State.ReplaceOrAdd(NamespaceContract, TypeContract, Updated);

        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace,
                                                                                       ContractBuilder.Type(FooFullName, Updated, ContractBuilder.Method(StopSignature)),
                                                                                       Contract.Namespaces[0].Types[1]),
                                                             Contract.Namespaces[1]);

        Assert.That(State.Contract.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestReplaceOrAddAddsNamespace()
    {
        const string NewNamespace = "New";
        const string NewFullName = "New.Foo";

        AssemblyContract Contract = CreateContract();
        ConversionState State = new(Contract);

        SetCurrentType(State, NewNamespace, FooName, typeParameterCount: 0, NewFullName);
        MethodContract Method = State.FindMethod(State.GetCurrentLocation(RunSignature), out NamespaceContract NamespaceContract, out TypeContract TypeContract);

        State.ReplaceOrAdd(NamespaceContract, TypeContract, Method);

        NamespaceContract ExpectedNamespace = ContractBuilder.Namespace(NewNamespace, ContractBuilder.Type(NewFullName, ContractBuilder.Method(RunSignature)));

        Assert.That(State.Contract.Namespaces, Is.EqualTo([Contract.Namespaces[0], Contract.Namespaces[1], ExpectedNamespace]));
    }

    [Test]
    public void TestRemoveUndocumentedTypes()
    {
        AssemblyContract Contract = CreateContract();
        ConversionState State = new(Contract);

        SetCurrentType(State, Namespace, FooName, typeParameterCount: 0, FooFullName);

        State.RemoveUndocumentedTypes();

        Assert.That(State.Contract.Namespaces, Is.EqualTo([ContractBuilder.Namespace(Namespace, Contract.Namespaces[0].Types[0])]));
    }

    [Test]
    public void TestRemoveUndocumentedTypesNone()
    {
        AssemblyContract Contract = CreateContract();
        ConversionState State = new(Contract);

        SetCurrentType(State, Namespace, FooName, typeParameterCount: 0, FooFullName);
        SetCurrentType(State, Namespace, GenericName, typeParameterCount: 1, GenericFullName);
        SetCurrentType(State, OtherNamespace, OtherName, typeParameterCount: 0, OtherFullName);

        State.RemoveUndocumentedTypes();

        Assert.That(State.Contract.Namespaces, Is.EqualTo(Contract.Namespaces));
    }

    [Test]
    public void TestRemoveUndocumentedMethods()
    {
        AssemblyContract Contract = CreateContract();
        ConversionState State = new(Contract);

        SetCurrentType(State, Namespace, FooName, typeParameterCount: 0, FooFullName);
        State.SetMethodDocumented(StopSignature);
        SetCurrentType(State, Namespace, GenericName, typeParameterCount: 1, GenericFullName);
        State.SetMethodDocumented(RunSignature);

        State.RemoveUndocumentedMethods();

        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace,
                                                                                       ContractBuilder.Type(FooFullName, ContractBuilder.Method(StopSignature)),
                                                                                       Contract.Namespaces[0].Types[1]),
                                                             ContractBuilder.Namespace(OtherNamespace, ContractBuilder.Type(OtherFullName)));

        Assert.That(State.Contract.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public void TestRemoveUndocumentedMethodsAfterTypes()
    {
        ConversionState State = new(CreateContract());
        SetCurrentType(State, Namespace, FooName, typeParameterCount: 0, FooFullName);
        State.SetMethodDocumented(RunSignature);

        State.RemoveUndocumentedTypes();
        State.RemoveUndocumentedMethods();

        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace, ContractBuilder.Type(FooFullName, ContractBuilder.Method(RunSignature))));

        Assert.That(State.Contract.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    // The member full name only has to begin with the type full name and a dot.
    private static void SetCurrentType(ConversionState state, string namespaceName, string typeName, int typeParameterCount, string typeFullName)
    {
        state.AddDocumentedType(namespaceName, typeName, typeParameterCount, typeFullName);
        _ = state.TrySetCurrentType($"{typeFullName}.{RunSignature}");
    }

    private static AssemblyContract CreateContract()
        => ContractBuilder.Assembly(ContractBuilder.Namespace(Namespace,
                                                              ContractBuilder.Type(FooFullName, ContractBuilder.Method(RunSignature), ContractBuilder.Method(StopSignature)),
                                                              ContractBuilder.Type(GenericFullName, ContractBuilder.Method(RunSignature))),
                                    ContractBuilder.Namespace(OtherNamespace, ContractBuilder.Type(OtherFullName, ContractBuilder.Method(StopSignature))));
}
