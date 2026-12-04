using System.Reflection;

namespace DuoDue.Domain.UnitTests;

[TestClass]
public sealed class DomainDependencyTests
{
    [TestMethod]
    public void DomainAssemblyDoesNotReferenceOuterLayers()
    {
        var dependencies = Assembly.Load("DuoDue.Domain").GetReferencedAssemblies();

        Assert.IsFalse(dependencies.Any(dependency => dependency.Name is
            "DuoDue.Application" or
            "DuoDue.Infrastructure" or
            "DuoDue.Api" or
            "DuoDue.Client"));
    }
}
