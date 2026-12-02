using System.Reflection;
using LangLab.Ai.Domain;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.Content.Domain;
using LangLab.Identity.Domain;
using NetArchTest.Rules;
using Xunit;

namespace LangLab.ArchitectureTests;

public sealed class ModularMonolithArchitectureTests
{
    private static class LayerNamespaces
    {
        public const string BuildingBlocksApplication = "LangLab.BuildingBlocks.Application";
        public const string BuildingBlocksInfrastructure = "LangLab.BuildingBlocks.Infrastructure";
        public const string IdentityDomain = "LangLab.Identity.Domain";
        public const string IdentityApplication = "LangLab.Identity.Application";
        public const string IdentityInfrastructure = "LangLab.Identity.Infrastructure";
        public const string ContentDomain = "LangLab.Content.Domain";
        public const string ContentApplication = "LangLab.Content.Application";
        public const string ContentInfrastructure = "LangLab.Content.Infrastructure";
        public const string AiDomain = "LangLab.Ai.Domain";
        public const string AiApplication = "LangLab.Ai.Application";
        public const string AiInfrastructure = "LangLab.Ai.Infrastructure";
        public const string Api = "LangLab.Api";
        public const string EntityFrameworkCore = "Microsoft.EntityFrameworkCore";
        public const string AspNetCore = "Microsoft.AspNetCore";
        public const string Hangfire = "Hangfire";
    }

    private static readonly Assembly[] DomainAssemblies =
    [
        typeof(Entity<>).Assembly,
        IdentityDomainAssembly.Reference,
        ContentDomainAssembly.Reference,
        AiDomainAssembly.Reference
    ];

    [Fact]
    public void DomainLayer_ShouldNotDependOn_ApplicationInfrastructureApiOrFrameworks()
    {
        foreach (var assembly in DomainAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(
                    LayerNamespaces.BuildingBlocksApplication,
                    LayerNamespaces.BuildingBlocksInfrastructure,
                    LayerNamespaces.IdentityApplication,
                    LayerNamespaces.IdentityInfrastructure,
                    LayerNamespaces.ContentApplication,
                    LayerNamespaces.ContentInfrastructure,
                    LayerNamespaces.AiApplication,
                    LayerNamespaces.AiInfrastructure,
                    LayerNamespaces.Api,
                    LayerNamespaces.EntityFrameworkCore,
                    LayerNamespaces.AspNetCore,
                    LayerNamespaces.Hangfire)
                .GetResult();

            Assert.True(
                result.IsSuccessful,
                $"Domain assembly {assembly.GetName().Name} violated dependency rules: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void ApplicationLayer_ShouldNotDependOn_InfrastructureOrApi()
    {
        Assembly[] applicationAssemblies =
        [
            typeof(LangLab.Identity.Application.DependencyInjection).Assembly,
            typeof(LangLab.Content.Application.DependencyInjection).Assembly,
            typeof(LangLab.Ai.Application.DependencyInjection).Assembly
        ];

        foreach (var assembly in applicationAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(
                    LayerNamespaces.BuildingBlocksInfrastructure,
                    LayerNamespaces.IdentityInfrastructure,
                    LayerNamespaces.ContentInfrastructure,
                    LayerNamespaces.AiInfrastructure,
                    LayerNamespaces.Api,
                    LayerNamespaces.EntityFrameworkCore)
                .GetResult();

            Assert.True(
                result.IsSuccessful,
                $"Application assembly {assembly.GetName().Name} violated dependency rules: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void AiModule_ShouldNotDependOn_IdentityOrContentInternalLayers()
    {
        Assembly[] aiAssemblies =
        [
            AiDomainAssembly.Reference,
            typeof(LangLab.Ai.Application.DependencyInjection).Assembly,
            typeof(LangLab.Ai.Infrastructure.DependencyInjection).Assembly
        ];

        foreach (var assembly in aiAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(
                    LayerNamespaces.IdentityDomain,
                    LayerNamespaces.IdentityApplication,
                    LayerNamespaces.IdentityInfrastructure,
                    LayerNamespaces.ContentDomain,
                    LayerNamespaces.ContentApplication,
                    LayerNamespaces.ContentInfrastructure)
                .GetResult();

            Assert.True(
                result.IsSuccessful,
                $"AI assembly {assembly.GetName().Name} referenced Identity/Content internals: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void IdentityModule_ShouldNotDependOn_ContentInternalLayers()
    {
        Assembly[] identityAssemblies =
        [
            IdentityDomainAssembly.Reference,
            typeof(LangLab.Identity.Application.DependencyInjection).Assembly,
            typeof(LangLab.Identity.Infrastructure.DependencyInjection).Assembly
        ];

        foreach (var assembly in identityAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(
                    LayerNamespaces.ContentDomain,
                    LayerNamespaces.ContentApplication,
                    LayerNamespaces.ContentInfrastructure)
                .GetResult();

            Assert.True(
                result.IsSuccessful,
                $"Identity assembly {assembly.GetName().Name} referenced Content internals: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void ContentModule_ShouldNotDependOn_IdentityInternalLayers()
    {
        Assembly[] contentAssemblies =
        [
            ContentDomainAssembly.Reference,
            typeof(LangLab.Content.Application.DependencyInjection).Assembly,
            typeof(LangLab.Content.Infrastructure.DependencyInjection).Assembly
        ];

        foreach (var assembly in contentAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(
                    LayerNamespaces.IdentityDomain,
                    LayerNamespaces.IdentityApplication,
                    LayerNamespaces.IdentityInfrastructure)
                .GetResult();

            Assert.True(
                result.IsSuccessful,
                $"Content assembly {assembly.GetName().Name} referenced Identity internals: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void ArchitectureRule_DetectsViolatingDomainReferenceToInfrastructure()
    {
        var result = Types.InAssembly(typeof(ModularMonolithArchitectureTests).Assembly)
            .That()
            .HaveName(nameof(FakeDomainTypeReferencingInfrastructure))
            .ShouldNot()
            .HaveDependencyOn(LayerNamespaces.BuildingBlocksInfrastructure)
            .GetResult();

        Assert.False(result.IsSuccessful);
        Assert.Contains(
            result.FailingTypeNames ?? [],
            name => name.Contains(nameof(FakeDomainTypeReferencingInfrastructure), StringComparison.Ordinal));
    }

    private sealed class FakeDomainTypeReferencingInfrastructure
    {
        public LangLab.BuildingBlocks.Infrastructure.Runtime.SystemClock? Violation { get; set; }
    }
}
