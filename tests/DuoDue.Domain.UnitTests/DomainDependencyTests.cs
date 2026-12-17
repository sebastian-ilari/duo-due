using System.Reflection;

namespace DuoDue.Domain.UnitTests;

[TestFixture]
public sealed class DomainDependencyTests
{
    [Test]
    public void DomainAssembly_WhenLoaded_DoesNotReferenceOuterLayers()
    {
        var dependencies = Assembly.Load("DuoDue.Domain").GetReferencedAssemblies();

        Assert.That(dependencies.Any(dependency => dependency.Name is
            "DuoDue.Application" or
            "DuoDue.Infrastructure" or
            "DuoDue.Api" or
            "DuoDue.Client"), Is.False);
    }
}
