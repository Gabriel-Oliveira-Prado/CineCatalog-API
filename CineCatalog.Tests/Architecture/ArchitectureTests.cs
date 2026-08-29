using System.Reflection;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using FluentAssertions;
using Xunit;

namespace CineCatalog.Tests.Architecture;

public sealed class ArchitectureTests
{
    private static readonly Assembly DomainAssembly = typeof(User).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(IAuthService).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(CineCatalogDbContext).Assembly;
    private static readonly Assembly ApiAssembly = typeof(Program).Assembly;

    [Fact]
    public void Domain_ShouldNotReferenceOuterLayers()
    {
        AssertDoesNotReference(
            DomainAssembly,
            ApplicationAssembly,
            InfrastructureAssembly,
            ApiAssembly);
    }

    [Fact]
    public void Domain_ShouldDependOnlyOnDotNetBaseClassLibraries()
    {
        var nonBaseClassLibraryReferences = GetReferences(DomainAssembly)
            .Where(reference => !reference.StartsWith("System.", StringComparison.Ordinal)
                && !reference.Equals("netstandard", StringComparison.Ordinal))
            .ToArray();

        nonBaseClassLibraryReferences.Should().BeEmpty(
            "the domain must remain independent from application and infrastructure frameworks");
    }

    [Fact]
    public void Application_ShouldNotReferenceInfrastructureOrApi()
    {
        AssertDoesNotReference(ApplicationAssembly, InfrastructureAssembly, ApiAssembly);
    }

    [Fact]
    public void Infrastructure_ShouldNotReferenceApi()
    {
        AssertDoesNotReference(InfrastructureAssembly, ApiAssembly);
    }

    private static void AssertDoesNotReference(Assembly source, params Assembly[] forbiddenAssemblies)
    {
        var references = GetReferences(source);
        var forbiddenReferences = forbiddenAssemblies
            .Select(assembly => assembly.GetName().Name!)
            .Where(references.Contains)
            .ToArray();

        forbiddenReferences.Should().BeEmpty(
            $"{source.GetName().Name} must respect the dependency direction of the hexagonal architecture");
    }

    private static HashSet<string> GetReferences(Assembly assembly)
    {
        return assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .ToHashSet(StringComparer.Ordinal);
    }
}
