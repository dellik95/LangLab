using System.Reflection;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using LangLab.Ai.Domain;
using LangLab.Billing.Domain.Entities;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.Community.Domain;
using LangLab.Content.Domain;
using LangLab.Identity.Domain;
using LangLab.Knowledge.Domain;
using LangLab.Notifications.Domain;
using LangLab.Placement.Domain;
using LangLab.Speech.Domain;
using LangLab.Translation.Domain;
using NetArchTest.Rules;
using Xunit;

namespace LangLab.ArchitectureTests;

public sealed partial class ModularMonolithArchitectureTests
{
    private static class LayerNamespaces
    {
        public const string BuildingBlocksApplication = "LangLab.BuildingBlocks.Application";
        public const string BuildingBlocksInfrastructure = "LangLab.BuildingBlocks.Infrastructure";
        public const string IdentityDomain = "LangLab.Identity.Domain";
        public const string IdentityApplication = "LangLab.Identity.Application";
        public const string IdentityInfrastructure = "LangLab.Identity.Infrastructure";
        public const string NotificationsDomain = "LangLab.Notifications.Domain";
        public const string NotificationsApplication = "LangLab.Notifications.Application";
        public const string NotificationsInfrastructure = "LangLab.Notifications.Infrastructure";
        public const string ContentDomain = "LangLab.Content.Domain";
        public const string ContentApplication = "LangLab.Content.Application";
        public const string ContentInfrastructure = "LangLab.Content.Infrastructure";
        public const string PlacementDomain = "LangLab.Placement.Domain";
        public const string PlacementApplication = "LangLab.Placement.Application";
        public const string PlacementInfrastructure = "LangLab.Placement.Infrastructure";
        public const string SpeechDomain = "LangLab.Speech.Domain";
        public const string SpeechApplication = "LangLab.Speech.Application";
        public const string SpeechInfrastructure = "LangLab.Speech.Infrastructure";
        public const string CommunityDomain = "LangLab.Community.Domain";
        public const string CommunityApplication = "LangLab.Community.Application";
        public const string CommunityInfrastructure = "LangLab.Community.Infrastructure";
        public const string AiDomain = "LangLab.Ai.Domain";
        public const string AiApplication = "LangLab.Ai.Application";
        public const string AiInfrastructure = "LangLab.Ai.Infrastructure";
        public const string KnowledgeDomain = "LangLab.Knowledge.Domain";
        public const string KnowledgeApplication = "LangLab.Knowledge.Application";
        public const string KnowledgeInfrastructure = "LangLab.Knowledge.Infrastructure";
        public const string TranslationDomain = "LangLab.Translation.Domain";
        public const string TranslationApplication = "LangLab.Translation.Application";
        public const string TranslationInfrastructure = "LangLab.Translation.Infrastructure";
        public const string BillingDomain = "LangLab.Billing.Domain";
        public const string BillingApplication = "LangLab.Billing.Application";
        public const string BillingInfrastructure = "LangLab.Billing.Infrastructure";
        public const string Api = "LangLab.Api";
        public const string EntityFrameworkCore = "Microsoft.EntityFrameworkCore";
        public const string AspNetCore = "Microsoft.AspNetCore";
        public const string Hangfire = "Hangfire";

        public static readonly string[] AllModuleInfrastructure =
        [
            IdentityInfrastructure,
            NotificationsInfrastructure,
            ContentInfrastructure,
            PlacementInfrastructure,
            SpeechInfrastructure,
            CommunityInfrastructure,
            AiInfrastructure,
            KnowledgeInfrastructure,
            TranslationInfrastructure,
            BillingInfrastructure
        ];

        public static readonly string[] AllModuleInternals =
        [
            IdentityDomain, IdentityApplication, IdentityInfrastructure,
            NotificationsDomain, NotificationsApplication, NotificationsInfrastructure,
            ContentDomain, ContentApplication, ContentInfrastructure,
            PlacementDomain, PlacementApplication, PlacementInfrastructure,
            SpeechDomain, SpeechApplication, SpeechInfrastructure,
            CommunityDomain, CommunityApplication, CommunityInfrastructure,
            AiDomain, AiApplication, AiInfrastructure,
            KnowledgeDomain, KnowledgeApplication, KnowledgeInfrastructure,
            TranslationDomain, TranslationApplication, TranslationInfrastructure,
            BillingDomain, BillingApplication, BillingInfrastructure
        ];
    }

    private static readonly Assembly[] DomainAssemblies =
    [
        typeof(Entity<>).Assembly,
        IdentityDomainAssembly.Reference,
        NotificationsDomainAssembly.Reference,
        ContentDomainAssembly.Reference,
        PlacementDomainAssembly.Reference,
        SpeechDomainAssembly.Reference,
        CommunityDomainAssembly.Reference,
        AiDomainAssembly.Reference,
        KnowledgeDomainAssembly.Reference,
        TranslationDomainAssembly.Reference,
        typeof(BillingPlan).Assembly
    ];

    private static readonly Assembly[] ApplicationAssemblies =
    [
        typeof(LangLab.Identity.Application.DependencyInjection).Assembly,
        typeof(LangLab.Notifications.Application.DependencyInjection).Assembly,
        typeof(LangLab.Content.Application.DependencyInjection).Assembly,
        typeof(LangLab.Placement.Application.DependencyInjection).Assembly,
        typeof(LangLab.Speech.Application.DependencyInjection).Assembly,
        typeof(LangLab.Community.Application.DependencyInjection).Assembly,
        typeof(LangLab.Ai.Application.DependencyInjection).Assembly,
        typeof(LangLab.Knowledge.Application.DependencyInjection).Assembly,
        typeof(LangLab.Translation.Application.DependencyInjection).Assembly,
        typeof(LangLab.Billing.Application.DependencyInjection).Assembly
    ];

    private static readonly Dictionary<string, Assembly[]> ModuleAssemblies = new(StringComparer.Ordinal)
    {
        ["Identity"] = [IdentityDomainAssembly.Reference, typeof(LangLab.Identity.Application.DependencyInjection).Assembly, typeof(LangLab.Identity.Infrastructure.DependencyInjection).Assembly],
        ["Notifications"] = [NotificationsDomainAssembly.Reference, typeof(LangLab.Notifications.Application.DependencyInjection).Assembly, typeof(LangLab.Notifications.Infrastructure.DependencyInjection).Assembly],
        ["Content"] = [ContentDomainAssembly.Reference, typeof(LangLab.Content.Application.DependencyInjection).Assembly, typeof(LangLab.Content.Infrastructure.DependencyInjection).Assembly],
        ["Placement"] = [PlacementDomainAssembly.Reference, typeof(LangLab.Placement.Application.DependencyInjection).Assembly, typeof(LangLab.Placement.Infrastructure.DependencyInjection).Assembly],
        ["Speech"] = [SpeechDomainAssembly.Reference, typeof(LangLab.Speech.Application.DependencyInjection).Assembly, typeof(LangLab.Speech.Infrastructure.DependencyInjection).Assembly],
        ["Community"] = [CommunityDomainAssembly.Reference, typeof(LangLab.Community.Application.DependencyInjection).Assembly, typeof(LangLab.Community.Infrastructure.DependencyInjection).Assembly],
        ["Ai"] = [AiDomainAssembly.Reference, typeof(LangLab.Ai.Application.DependencyInjection).Assembly, typeof(LangLab.Ai.Infrastructure.DependencyInjection).Assembly],
        ["Knowledge"] = [KnowledgeDomainAssembly.Reference, typeof(LangLab.Knowledge.Application.DependencyInjection).Assembly, typeof(LangLab.Knowledge.Infrastructure.DependencyInjection).Assembly],
        ["Translation"] = [TranslationDomainAssembly.Reference, typeof(LangLab.Translation.Application.DependencyInjection).Assembly, typeof(LangLab.Translation.Infrastructure.DependencyInjection).Assembly],
        ["Billing"] = [typeof(BillingPlan).Assembly, typeof(LangLab.Billing.Application.DependencyInjection).Assembly, typeof(LangLab.Billing.Infrastructure.DependencyInjection).Assembly]
    };

    [Fact]
    public void ApplicationHandlers_ExposeOneUseCase()
    {
        var handlers = ApplicationAssemblies.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsClass && !type.IsAbstract && type.Name.EndsWith("Handler", StringComparison.Ordinal));
        foreach (var handler in handlers)
        {
            var operations = handler.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(method => !method.IsSpecialName);
            var operation = Assert.Single(operations);
            Assert.True(operation.Name == "HandleAsync", $"{handler.FullName}.{operation.Name} must be named HandleAsync.");
            Assert.True(typeof(Task).IsAssignableFrom(operation.ReturnType), $"{handler.FullName}.HandleAsync must return a Task.");
        }
    }

    [Theory]
    [InlineData("Ai")]
    [InlineData("Billing")]
    [InlineData("Community")]
    [InlineData("Content")]
    [InlineData("Identity")]
    [InlineData("Knowledge")]
    [InlineData("Notifications")]
    [InlineData("Placement")]
    [InlineData("Speech")]
    [InlineData("Translation")]
    public void InnerLayers_OnlyReferenceTheirAllowedLayers(string module)
    {
        foreach (var layer in new[] { "Domain", "Contracts", "Application" })
        {
            var name = $"LangLab.{module}.{layer}";
            var references = Assembly.Load(name).GetReferencedAssemblies().Select(a => a.Name!);
            foreach (var reference in references)
            {
                if (reference.StartsWith("LangLab.", StringComparison.Ordinal))
                {
                    var allowed = reference == "LangLab.BuildingBlocks.Domain" ||
                        (layer == "Application" && (reference is "LangLab.BuildingBlocks.Application" or "LangLab.BuildingBlocks.Presentation" ||
                            reference == $"LangLab.{module}.Domain" || reference.EndsWith(".Contracts", StringComparison.Ordinal)));
                    Assert.True(allowed, $"{name} depends on {reference}");
                }

                string[] adapters = layer == "Application"
                    ? ["Azure.", "Google.", "Microsoft.EntityFrameworkCore", "Microsoft.Extensions.Caching", "Hangfire", "MailKit", "Microsoft.Data.SqlClient"]
                    : ["Azure.", "Google.", "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore",
                        "Microsoft.Extensions.Caching", "Hangfire", "MailKit", "Microsoft.Data.SqlClient"];
                Assert.DoesNotContain(adapters, prefix => reference.StartsWith(prefix, StringComparison.Ordinal));
            }
        }
    }

    [Fact]
    public void ModuleProjects_ReferenceOtherModulesOnlyThroughTheirContracts()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "src", "backend", "Modules")))
            root = root.Parent;
        Assert.NotNull(root);
        var modules = Path.Combine(root.FullName, "src", "backend", "Modules");
        foreach (var module in Directory.GetDirectories(modules))
        {
            foreach (var project in Directory.GetFiles(module, "*.csproj", SearchOption.AllDirectories))
            {
                if (project.EndsWith(".Tests.csproj", StringComparison.Ordinal))
                    continue;

                var references = System.Xml.Linq.XDocument.Load(project).Descendants("ProjectReference");
                foreach (var reference in references)
                {
                    var include = ((string)reference.Attribute("Include")!).Replace('\\', Path.DirectorySeparatorChar);
                    var target = Path.GetFullPath(include, Path.GetDirectoryName(project)!);
                    var relative = Path.GetRelativePath(modules, target).Split(Path.DirectorySeparatorChar);
                    if (relative[0] == ".." || relative[0] == Path.GetFileName(module))
                        continue;

                    Assert.Equal($"LangLab.{relative[0]}.Contracts.csproj", Path.GetFileName(target));
                }
            }
        }
    }

    [Fact]
    public void ApplicationHandlers_BelongToAFeatureNamespace()
    {
        foreach (var assembly in ApplicationAssemblies)
        {
            var expectedPrefix = $"{assembly.GetName().Name}.Features.";
            var misplaced = assembly.GetTypes().Where(type => type.IsClass &&
                !type.IsAbstract &&
                type.Name.EndsWith("Handler", StringComparison.Ordinal) &&
                (type.Namespace is null || !type.Namespace.StartsWith(expectedPrefix, StringComparison.Ordinal)));
            Assert.Empty(misplaced);
        }
    }

    [Fact]
    public void ModuleEndpoints_LiveInApplicationFeaturesAndNeverTouchInfrastructure()
    {
        string[] forbidden = [LayerNamespaces.EntityFrameworkCore, .. LayerNamespaces.AllModuleInfrastructure];
        foreach (var assembly in ApplicationAssemblies)
        {
            var expectedPrefix = $"{assembly.GetName().Name}.Features.";
            var endpoints = assembly.GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IEndpoint).IsAssignableFrom(t))
                .ToList();
            Assert.NotEmpty(endpoints);

            foreach (var endpoint in endpoints)
            {
                Assert.True(
                    endpoint.Namespace is not null && endpoint.Namespace.StartsWith(expectedPrefix, StringComparison.Ordinal),
                    $"Endpoint {endpoint.FullName} must reside under {expectedPrefix}*");
            }

            var depResult = Types.InAssembly(assembly)
                .That().ImplementInterface(typeof(IEndpoint))
                .ShouldNot().HaveDependencyOnAny(forbidden)
                .GetResult();
            Assert.True(depResult.IsSuccessful, string.Join(", ", depResult.FailingTypeNames ?? []));
        }
    }

    [Fact]
    public void Host_OnlyComposesModulesAndUsesContracts()
    {
        var result = Types.InAssembly(typeof(Program).Assembly)
            .That()
            .DoNotHaveName("Program")
            .And()
            .DoNotHaveName("ApiPipeline")
            .ShouldNot()
            .HaveDependencyOnAny(LayerNamespaces.AllModuleInternals)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"Host (LangLab.Api) must only compose modules in Program/ApiPipeline and use *.Contracts elsewhere. Violations: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void HttpEndpoints_ShouldNotDependOnInfrastructure()
    {
        string[] forbidden = [LayerNamespaces.EntityFrameworkCore, .. LayerNamespaces.AllModuleInfrastructure];
        var result = Types.InAssembly(typeof(Program).Assembly)
            .That().ResideInNamespaceStartingWith("LangLab.Api.Endpoints")
            .ShouldNot().HaveDependencyOnAny(forbidden)
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void DomainLayer_ShouldNotDependOn_ApplicationInfrastructureApiOrFrameworks()
    {
        string[] forbidden =
        [
            LayerNamespaces.BuildingBlocksApplication,
            LayerNamespaces.BuildingBlocksInfrastructure,
            .. LayerNamespaces.AllModuleInternals.Where(ns => !ns.EndsWith(".Domain", StringComparison.Ordinal)),
            LayerNamespaces.Api,
            LayerNamespaces.EntityFrameworkCore,
            LayerNamespaces.AspNetCore,
            LayerNamespaces.Hangfire
        ];

        foreach (var assembly in DomainAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(forbidden)
                .GetResult();

            Assert.True(
                result.IsSuccessful,
                $"Domain assembly {assembly.GetName().Name} violated dependency rules: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void ApplicationLayer_ShouldNotDependOn_InfrastructureOrApi()
    {
        string[] forbidden =
        [
            LayerNamespaces.BuildingBlocksInfrastructure,
            .. LayerNamespaces.AllModuleInfrastructure,
            LayerNamespaces.Api,
            LayerNamespaces.EntityFrameworkCore
        ];

        foreach (var assembly in ApplicationAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(forbidden)
                .GetResult();

            Assert.True(
                result.IsSuccessful,
                $"Application assembly {assembly.GetName().Name} violated dependency rules: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Theory]
    [InlineData("Identity")]
    [InlineData("Notifications")]
    [InlineData("Content")]
    [InlineData("Placement")]
    [InlineData("Speech")]
    [InlineData("Community")]
    [InlineData("Ai")]
    [InlineData("Knowledge")]
    [InlineData("Translation")]
    [InlineData("Billing")]
    public void Module_ShouldNotDependOn_OtherModuleInternalLayers(string module)
    {
        var ownPrefix = $"LangLab.{module}.";
        var forbidden = LayerNamespaces.AllModuleInternals
            .Where(ns => !ns.StartsWith(ownPrefix, StringComparison.Ordinal))
            .ToArray();

        AssertNoDependencies(ModuleAssemblies[module], module, forbidden);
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

    [Fact]
    public void DomainEntityFiles_ShouldContainOneTopLevelTypePerFile()
    {
        var modulesRoot = FindModulesDirectory();
        var violations = new List<string>();

        foreach (var file in EnumerateModuleSourceFiles(modulesRoot))
        {
            var dirName = Path.GetFileName(Path.GetDirectoryName(file)!);
            if (!string.Equals(dirName, "Entities", StringComparison.Ordinal))
            {
                continue;
            }

            var types = ExtractTopLevelTypes(File.ReadAllText(file));
            if (types.Count > 1)
            {
                violations.Add($"{Path.GetRelativePath(modulesRoot, file)} -> [{string.Join(", ", types)}]");
            }
        }

        Assert.True(violations.Count == 0, $"Multi-entity domain files detected:{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
    }

    [Fact]
    public void RepositoryInterfaces_ShouldResideInDedicatedFiles()
    {
        var modulesRoot = FindModulesDirectory();
        var violations = new List<string>();

        foreach (var file in EnumerateModuleSourceFiles(modulesRoot))
        {
            var types = ExtractTopLevelTypes(File.ReadAllText(file));
            if (types.Count <= 1)
            {
                continue;
            }

            if (types.Any(t => t.Kind == SyntaxKind.InterfaceDeclaration && t.Name.StartsWith("I", StringComparison.Ordinal) && t.Name.EndsWith("Repository", StringComparison.Ordinal)))
            {
                violations.Add($"{Path.GetRelativePath(modulesRoot, file)} -> [{string.Join(", ", types.Select(t => t.Name))}]");
            }
        }

        Assert.True(violations.Count == 0, $"Repository interfaces must live in dedicated files:{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
    }

    [Fact]
    public void HandlersServicesRepositoriesAndGateways_ShouldNotShareFileWithOtherTypes()
    {
        var modulesRoot = FindModulesDirectory();
        string[] dedicatedSuffixes = ["Handler", "Service", "Gateway", "BackgroundService"];
        var violations = new List<string>();

        foreach (var file in EnumerateModuleSourceFiles(modulesRoot))
        {
            var types = ExtractTopLevelTypes(File.ReadAllText(file));
            if (types.Count <= 1)
            {
                continue;
            }

            var hasDedicatedClass = types.Any(t =>
                t.Kind == SyntaxKind.ClassDeclaration &&
                (dedicatedSuffixes.Any(s => t.Name.EndsWith(s, StringComparison.Ordinal)) ||
                 t.Name.EndsWith("Repository", StringComparison.Ordinal)));

            if (hasDedicatedClass)
            {
                violations.Add($"{Path.GetRelativePath(modulesRoot, file)} -> [{string.Join(", ", types.Select(t => t.Name))}]");
            }
        }

        Assert.True(violations.Count == 0, $"Overloaded files mixing handlers/services/repositories/gateways with other types:{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
    }

    [Fact]
    public void InfrastructureTypes_ShouldNotUsePersistenceTechnologyPrefixes()
    {
        var modulesRoot = FindModulesDirectory();
        var violations = new List<string>();

        foreach (var file in EnumerateModuleSourceFiles(modulesRoot))
        {
            foreach (var (kind, name) in ExtractTopLevelTypes(File.ReadAllText(file)))
            {
                if (kind == SyntaxKind.ClassDeclaration &&
                    name.Length > 2 &&
                    name.StartsWith("Ef", StringComparison.Ordinal) &&
                    char.IsUpper(name[2]))
                {
                    violations.Add($"{Path.GetRelativePath(modulesRoot, file)} -> {name}");
                }
            }
        }

        Assert.True(violations.Count == 0,
            $"Infrastructure classes must not prefix persistence technology ('Ef*'):{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
    }

    private static string FindModulesDirectory()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "src", "backend", "Modules")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        return Path.Combine(root!.FullName, "src", "backend", "Modules");
    }

    private static IEnumerable<string> EnumerateModuleSourceFiles(string modulesRoot)
    {
        foreach (var file in Directory.EnumerateFiles(modulesRoot, "*.cs", SearchOption.AllDirectories))
        {
            var normalized = file.Replace('\\', '/');
            if (normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase) ||
                normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase) ||
                normalized.Contains("/Migrations/", StringComparison.OrdinalIgnoreCase) ||
                normalized.Contains(".Tests/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            yield return file;
        }
    }

    [Fact]
    public void TopLevelTypeRule_IgnoresNestedTypesAndRawStringsButDetectsNamespaceMembers()
    {
        const string source = """"
            namespace Example
            {
                public class Outer
                {
                    public sealed class Nested {}
                    public const string Sample = """
                    }
                    public class NotAType {}
                    """;
                }
                /* public class Comment {} */
                namespace Child
                {
                    internal partial interface IExampleRepository {}
                    file readonly record struct Identifier(int Value);
                }
            }
            """";

        Assert.Equal(
            [
                (SyntaxKind.ClassDeclaration, "Outer"),
                (SyntaxKind.InterfaceDeclaration, "IExampleRepository"),
                (SyntaxKind.RecordStructDeclaration, "Identifier")
            ],
            ExtractTopLevelTypes(source));
    }

    private static List<(SyntaxKind Kind, string Name)> ExtractTopLevelTypes(string source)
    {
        var root = CSharpSyntaxTree.ParseText(source).GetCompilationUnitRoot();
        return root.DescendantNodes(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
            .OfType<BaseTypeDeclarationSyntax>()
            .Select(type => (type.Kind(), type.Identifier.ValueText))
            .ToList();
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
