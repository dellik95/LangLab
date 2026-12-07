using System.Reflection;
using LangLab.Ai.Domain;
using LangLab.Billing.Domain.Entities;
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
        public const string BillingDomain = "LangLab.Billing.Domain";
        public const string BillingApplication = "LangLab.Billing.Application";
        public const string BillingInfrastructure = "LangLab.Billing.Infrastructure";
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
        AiDomainAssembly.Reference,
        typeof(BillingPlan).Assembly
    ];

    private static readonly Assembly[] ApplicationAssemblies =
    [
        typeof(LangLab.Identity.Application.DependencyInjection).Assembly,
        typeof(LangLab.Content.Application.DependencyInjection).Assembly,
        typeof(LangLab.Ai.Application.DependencyInjection).Assembly,
        typeof(LangLab.Billing.Application.DependencyInjection).Assembly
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
                    LayerNamespaces.BillingApplication,
                    LayerNamespaces.BillingInfrastructure,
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
        foreach (var assembly in ApplicationAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(
                    LayerNamespaces.BuildingBlocksInfrastructure,
                    LayerNamespaces.IdentityInfrastructure,
                    LayerNamespaces.ContentInfrastructure,
                    LayerNamespaces.AiInfrastructure,
                    LayerNamespaces.BillingInfrastructure,
                    LayerNamespaces.Api,
                    LayerNamespaces.EntityFrameworkCore)
                .GetResult();

            Assert.True(
                result.IsSuccessful,
                $"Application assembly {assembly.GetName().Name} violated dependency rules: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void AiModule_ShouldNotDependOn_OtherModuleInternalLayers()
    {
        Assembly[] aiAssemblies =
        [
            AiDomainAssembly.Reference,
            typeof(LangLab.Ai.Application.DependencyInjection).Assembly,
            typeof(LangLab.Ai.Infrastructure.DependencyInjection).Assembly
        ];

        AssertNoDependencies(
            aiAssemblies,
            "AI",
            LayerNamespaces.IdentityDomain,
            LayerNamespaces.IdentityApplication,
            LayerNamespaces.IdentityInfrastructure,
            LayerNamespaces.ContentDomain,
            LayerNamespaces.ContentApplication,
            LayerNamespaces.ContentInfrastructure,
            LayerNamespaces.BillingDomain,
            LayerNamespaces.BillingApplication,
            LayerNamespaces.BillingInfrastructure);
    }

    [Fact]
    public void IdentityModule_ShouldNotDependOn_OtherModuleInternalLayers()
    {
        Assembly[] identityAssemblies =
        [
            IdentityDomainAssembly.Reference,
            typeof(LangLab.Identity.Application.DependencyInjection).Assembly,
            typeof(LangLab.Identity.Infrastructure.DependencyInjection).Assembly
        ];

        AssertNoDependencies(
            identityAssemblies,
            "Identity",
            LayerNamespaces.ContentDomain,
            LayerNamespaces.ContentApplication,
            LayerNamespaces.ContentInfrastructure,
            LayerNamespaces.AiDomain,
            LayerNamespaces.AiApplication,
            LayerNamespaces.AiInfrastructure,
            LayerNamespaces.BillingDomain,
            LayerNamespaces.BillingApplication,
            LayerNamespaces.BillingInfrastructure);
    }

    [Fact]
    public void ContentModule_ShouldNotDependOn_OtherModuleInternalLayers()
    {
        Assembly[] contentAssemblies =
        [
            ContentDomainAssembly.Reference,
            typeof(LangLab.Content.Application.DependencyInjection).Assembly,
            typeof(LangLab.Content.Infrastructure.DependencyInjection).Assembly
        ];

        AssertNoDependencies(
            contentAssemblies,
            "Content",
            LayerNamespaces.IdentityDomain,
            LayerNamespaces.IdentityApplication,
            LayerNamespaces.IdentityInfrastructure,
            LayerNamespaces.AiDomain,
            LayerNamespaces.AiApplication,
            LayerNamespaces.AiInfrastructure,
            LayerNamespaces.BillingDomain,
            LayerNamespaces.BillingApplication,
            LayerNamespaces.BillingInfrastructure);
    }

    [Fact]
    public void BillingModule_ShouldNotDependOn_OtherModuleInternalLayers()
    {
        Assembly[] billingAssemblies =
        [
            typeof(BillingPlan).Assembly,
            typeof(LangLab.Billing.Application.DependencyInjection).Assembly,
            typeof(LangLab.Billing.Infrastructure.DependencyInjection).Assembly
        ];

        AssertNoDependencies(
            billingAssemblies,
            "Billing",
            LayerNamespaces.IdentityDomain,
            LayerNamespaces.IdentityApplication,
            LayerNamespaces.IdentityInfrastructure,
            LayerNamespaces.ContentDomain,
            LayerNamespaces.ContentApplication,
            LayerNamespaces.ContentInfrastructure,
            LayerNamespaces.AiDomain,
            LayerNamespaces.AiApplication,
            LayerNamespaces.AiInfrastructure);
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

    private static void AssertNoDependencies(
        Assembly[] moduleAssemblies,
        string moduleName,
        params string[] forbiddenNamespaces)
    {
        foreach (var assembly in moduleAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(forbiddenNamespaces)
                .GetResult();

            Assert.True(
                result.IsSuccessful,
                $"{moduleName} assembly {assembly.GetName().Name} referenced forbidden module internals: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    private sealed class FakeDomainTypeReferencingInfrastructure
    {
        public LangLab.BuildingBlocks.Infrastructure.Runtime.SystemClock? Violation { get; set; }
    }
}
