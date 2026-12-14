using System.Reflection;
using System.Text.RegularExpressions;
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
    [InlineData("Content")]
    [InlineData("Identity")]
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
                        (layer == "Application" && (reference == "LangLab.BuildingBlocks.Application" ||
                            reference == $"LangLab.{module}.Domain" || reference.EndsWith(".Contracts", StringComparison.Ordinal)));
                    Assert.True(allowed, $"{name} depends on {reference}");
                }

                string[] adapters = ["Azure.", "Google.", "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore",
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
            var misplaced = assembly.GetTypes().Where(type => type.IsClass &&
                type.Name.EndsWith("Handler", StringComparison.Ordinal) &&
                type.Namespace == assembly.GetName().Name);
            Assert.Empty(misplaced);
        }
    }

    [Fact]
    public void HttpEndpoints_ShouldNotDependOnInfrastructure()
    {
        var result = Types.InAssembly(typeof(Program).Assembly)
            .That().ResideInNamespaceStartingWith("LangLab.Api.Endpoints")
            .ShouldNot().HaveDependencyOnAny("Microsoft.EntityFrameworkCore",
                LayerNamespaces.IdentityInfrastructure, LayerNamespaces.ContentInfrastructure,
                LayerNamespaces.AiInfrastructure, LayerNamespaces.BillingInfrastructure)
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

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

            if (types.Any(t => t.Kind == "interface" && t.Name.StartsWith("I", StringComparison.Ordinal) && t.Name.EndsWith("Repository", StringComparison.Ordinal)))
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
                t.Kind == "class" &&
                (dedicatedSuffixes.Any(s => t.Name.EndsWith(s, StringComparison.Ordinal)) ||
                 t.Name.EndsWith("Repository", StringComparison.Ordinal)));

            if (hasDedicatedClass)
            {
                violations.Add($"{Path.GetRelativePath(modulesRoot, file)} -> [{string.Join(", ", types.Select(t => t.Name))}]");
            }
        }

        Assert.True(violations.Count == 0, $"Overloaded files mixing handlers/services/repositories/gateways with other types:{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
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

    private static List<(string Kind, string Name)> ExtractTopLevelTypes(string source)
    {
        var result = new List<(string Kind, string Name)>();
        var depth = 0;
        var inBlockComment = false;
        var declRegex = new Regex(
            @"^(?:public|internal|private|protected)?\s*(?:(?:sealed|static|abstract|partial|readonly|ref)\s+)*(class|record|interface|enum|struct)\s+([A-Za-z_][A-Za-z0-9_]*)",
            RegexOptions.Compiled);

        foreach (var rawLine in source.Split('\n'))
        {
            var trimmed = rawLine.Trim();
            if (depth == 0 && !inBlockComment)
            {
                var match = declRegex.Match(trimmed);
                if (match.Success)
                {
                    result.Add((match.Groups[1].Value, match.Groups[2].Value));
                }
            }

            var inString = false;
            var inChar = false;
            for (var i = 0; i < rawLine.Length; i++)
            {
                var ch = rawLine[i];
                var next = i + 1 < rawLine.Length ? rawLine[i + 1] : '\0';

                if (inBlockComment)
                {
                    if (ch == '*' && next == '/') { inBlockComment = false; i++; }
                    continue;
                }
                if (!inString && !inChar && ch == '/' && next == '/') break;
                if (!inString && !inChar && ch == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (!inChar && ch == '"' && (i == 0 || rawLine[i - 1] != '\\')) { inString = !inString; continue; }
                if (!inString && ch == '\'' && (i == 0 || rawLine[i - 1] != '\\')) { inChar = !inChar; continue; }
                if (inString || inChar) continue;

                if (ch == '{') depth++;
                else if (ch == '}') depth--;
            }
        }

        return result;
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
