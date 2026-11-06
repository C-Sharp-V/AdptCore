namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CSharpV.Models;
using NUnit.Framework;
using static CSharpV.Adpt.Core.Test.DocumentationBuilder;
using static CSharpV.Adpt.Core.Test.SampleProperties;

[TestFixture]
internal sealed class PropertyMergeTests
{
    [Test]
    public async Task TestManualConditionsKept()
    {
        Precondition Manual = ContractBuilder.ManualPrecondition("value < 100", nameof(ArgumentOutOfRangeException), "Hand made.");
        Precondition Old = ContractBuilder.DeclaredPrecondition("value > 0", nameof(ArgumentOutOfRangeException), "Old.");
        PropertyContract Existing = ContractBuilder.Property(CountSignature, getterContract: null, ContractBuilder.Contract(Manual, Old));
        AssemblyContract Expected = FooContract(ContractBuilder.Property(CountSignature, getterContract: null, ContractBuilder.Contract(Manual, ValuePrecondition)));

        AssemblyContract Output = await ConvertAsync(FooContract(Existing), PropertyMember(CountFullName, OnAccessor(Set, ValuePreconditionTag))).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestExistingAccessorContractNotRemoved()
    {
        PropertyContract Existing = ContractBuilder.Property(CountSignature, getterContract: null, ValueContract);
        AssemblyContract Expected = FooContract(ContractBuilder.Property(CountSignature, ResultContract, MemberContract.Empty));

        AssemblyContract Output = await ConvertAsync(FooContract(Existing), PropertyMember(CountFullName, OnAccessor(Get, ResultPostconditionTag))).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestNoThrowClearedPerAccessor()
    {
        PropertyContract Existing = ContractBuilder.Property(CountSignature, NoThrowContract, NoThrowContract);
        AssemblyContract Expected = FooContract(ContractBuilder.Property(CountSignature, MemberContract.Empty, NoThrowContract));

        AssemblyContract Output = await ConvertAsync(FooContract(Existing), PropertyMember(CountFullName, OnAccessor(Get, ExceptionTag(InvalidOperationCref, "Unknown.")))).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [TestCase(Get, "getter")]
    [TestCase(Set, "setter")]
    public async Task TestNoThrowWithExistingExceptions(string accessor, string accessorName)
    {
        MemberContract Throwing = MemberContract.Empty with { Exceptions = [new FullTypeName("System.IO", "IOException")] };
        PropertyContract Existing = ContractBuilder.Property(CountSignature, Throwing, Throwing);

        IReadOnlyList<string> ErrorList = await ConvertWithErrorsAsync(FooContract(Existing), PropertyMember(CountFullName, OnAccessor(accessor, NoThrowTag))).ConfigureAwait(false);

        Assert.That(ErrorList, Is.EqualTo([$"<nothrow> element in '{CountFullName}' contradicts the exceptions of its {accessorName} contract."]));
    }

    [Test]
    public async Task TestInheritedPropertyBecomesExplicit()
    {
        PropertyContract Existing = new(CountSignature, FullMemberName.Empty, MemberContract.Empty, MemberContract.Empty);
        AssemblyContract Expected = FooContract(ContractBuilder.Property(CountSignature, MemberContract.Empty, ValueContract));

        AssemblyContract Output = await ConvertAsync(FooContract(Existing), PropertyMember(CountFullName, OnAccessor(Set, ValuePreconditionTag))).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }

    [Test]
    public async Task TestPropertyAddedToTypeWithMethods()
    {
        AssemblyContract Existing = SampleMembers.FooContract(SampleMembers.BarContract);
        PropertyContract Count = ContractBuilder.Property(CountSignature, getterContract: null, ValueContract);
        AssemblyContract Expected = ContractBuilder.Assembly(ContractBuilder.Namespace(SampleMembers.Namespace,
                                                                                       new TypeContract(SampleMembers.TypeFullName, [], [SampleMembers.BarContract], [Count])));

        AssemblyContract Output = await ConvertAsync(Existing, SampleMembers.BarMethod, PropertyMember(CountFullName, OnAccessor(Set, ValuePreconditionTag))).ConfigureAwait(false);

        Assert.That(Output.Namespaces, Is.EqualTo(Expected.Namespaces));
    }
}
