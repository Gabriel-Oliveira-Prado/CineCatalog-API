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
    public void Entradas_http_nao_devem_ser_tipos_aninhados_em_controladores()
    {
        var nestedContracts = ApiAssembly.GetExportedTypes()
            .Where(type => type.DeclaringType?.Name.EndsWith("Controller", StringComparison.Ordinal) == true)
            .Select(type => type.FullName);

        nestedContracts.Should().BeEmpty("cada contrato HTTP deve ser independente do controlador");
    }

    [Fact]
    public void Controladores_nao_devem_receber_adaptadores_de_infraestrutura()
    {
        var dependencies = ApiAssembly.GetExportedTypes()
            .Where(type => type.Name.EndsWith("Controller", StringComparison.Ordinal))
            .SelectMany(type => type.GetConstructors())
            .SelectMany(ctor => ctor.GetParameters())
            .Where(p => p.ParameterType.Assembly == InfrastructureAssembly)
            .Select(p => $"{p.Member.DeclaringType!.Name}: {p.ParameterType.Name}");

        dependencies.Should().BeEmpty("o HTTP deve depender dos casos de uso e das portas");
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
