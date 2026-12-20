using System.Reflection;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace LangLab.ArchitectureTests;

public sealed partial class ModularMonolithArchitectureTests
{
    private const string Shared = "BuildingBlocks";

    [Fact]
    public void Compiled_and_declared_dependencies_respect_each_layer_including_shared_code()
    {
        var modules = FindModulesDirectory();
        var shared = Path.Combine(Path.GetDirectoryName(modules)!, Shared);
        foreach (var path in new[] { modules, shared }.SelectMany(root =>
                     Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (name.EndsWith(".Tests", StringComparison.Ordinal)) continue;
            var project = XDocument.Load(path);
            var declared = project.Descendants("ProjectReference")
                .Select(x => ((string)x.Attribute("Include")!).Replace('\\', Path.DirectorySeparatorChar))
                .Select(p => Path.GetFileNameWithoutExtension(p)!);
            var compiled = Assembly.Load(name).GetReferencedAssemblies()
                .Select(x => x.Name!).Where(x => x.StartsWith("LangLab.", StringComparison.Ordinal));
            foreach (var target in declared.Union(compiled))
                Assert.True(AllowedReference(name, target), $"{name} -> {target}");

            if (name.EndsWith(".Infrastructure", StringComparison.Ordinal)) continue;
            string[] adapters = ["Microsoft.EntityFrameworkCore", "StackExchange.Redis", "Microsoft.Data.SqlClient",
                "Azure.", "Google.", "Microsoft.AspNetCore", "Microsoft.Extensions.Caching", "MailKit", "Hangfire"];
            foreach (var package in project.Descendants("PackageReference").Select(x => (string)x.Attribute("Include")!))
                Assert.DoesNotContain(adapters, prefix => package.StartsWith(prefix, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Endpoints_consume_typed_settings_instead_of_reading_configuration()
    {
        var endpoints = Path.Combine(Path.GetDirectoryName(FindModulesDirectory())!, "LangLab.Api", "Endpoints");
        foreach (var path in Directory.EnumerateFiles(endpoints, "*.cs", SearchOption.AllDirectories))
        {
            var source = File.ReadAllText(path);
            Assert.DoesNotContain("IConfiguration", source);
            Assert.DoesNotContain("Environment.GetEnvironmentVariable", source);
        }
    }

    [Fact]
    public void Application_handlers_do_not_inject_other_concrete_handlers()
    {
        var handlers = ApplicationAssemblies.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsClass && !type.IsAbstract && type.Name.EndsWith("Handler", StringComparison.Ordinal))
            .ToHashSet();
        foreach (var handler in handlers)
        foreach (var parameter in handler.GetConstructors().SelectMany(ctor => ctor.GetParameters()))
            Assert.False(handlers.Contains(parameter.ParameterType), $"{handler.FullName} -> {parameter.ParameterType.FullName}");
    }

    [Fact]
    public void Command_line_tools_compose_modules_through_their_infrastructure_projects()
    {
        var tools = Path.Combine(Path.GetDirectoryName(FindModulesDirectory())!, "tools");
        foreach (var path in Directory.EnumerateFiles(tools, "*.csproj", SearchOption.AllDirectories))
        {
            var project = Path.GetFileNameWithoutExtension(path);
            foreach (var reference in XDocument.Load(path).Descendants("ProjectReference"))
            {
                var target = Path.GetFileNameWithoutExtension(((string)reference.Attribute("Include")!).Replace('\\', '/'));
                Assert.EndsWith(".Infrastructure", target);
                if (project == "LangLab.ContentImporter")
                    Assert.True(target is "LangLab.Content.Infrastructure" or "LangLab.BuildingBlocks.Infrastructure", target);
            }
        }
    }

    private static bool AllowedReference(string name, string target)
    {
        var source = name.Split('.');
        var parts = target.Split('.');
        if (source.Length != 3 || parts.Length != 3 || parts[0] != "LangLab") return false;
        var (owner, layer) = (source[1], source[2]);
        var (dependency, destination) = (parts[1], parts[2]);
        if (owner == Shared && dependency != Shared) return false;
        if (dependency == Shared || dependency == owner)
            return layer switch
            {
                "Domain" or "Contracts" => dependency == Shared && destination == "Domain",
                "Application" => destination is "Domain" or "Contracts" || dependency == Shared && destination == "Application",
                "Infrastructure" => destination is "Domain" or "Contracts" or "Application" ||
                    dependency == Shared && destination == "Infrastructure",
                _ => false
            };

        if (destination != "Contracts" || layer is not ("Application" or "Infrastructure")) return false;
        return (owner, dependency) switch
        {
            ("Ai", "Content" or "Identity" or "Billing") => true,
            ("Content", "Ai" or "Identity") => true,
            ("Billing", "Identity") => true,
            ("Identity", "Content" or "Billing") => true,
            _ => false
        };
    }

    [Theory]
    [InlineData("LangLab.Content.Application", "LangLab.Content.Infrastructure")]
    [InlineData("LangLab.Billing.Domain", "LangLab.Identity.Contracts")]
    [InlineData("LangLab.BuildingBlocks.Infrastructure", "LangLab.Ai.Contracts")]
    [InlineData("LangLab.Content.Infrastructure", "LangLab.Billing.Contracts")]
    [InlineData("LangLab.Ai.Infrastructure", "LangLab.Content.Domain")]
    public void New_internal_or_unapproved_dependencies_are_rejected(string source, string target) =>
        Assert.False(AllowedReference(source, target));

    [Fact]
    public void Module_sql_literals_stay_within_their_schema()
    {
        var root = FindModulesDirectory();
        foreach (var file in EnumerateModuleSourceFiles(root))
        {
            var owner = Path.GetRelativePath(root, file).Split(Path.DirectorySeparatorChar)[0].ToLowerInvariant();
            Assert.Contains(owner, SchemaOwnership.Modules);
            var syntax = CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot();
            foreach (var node in syntax.DescendantNodes())
            {
                var value = node switch
                {
                    LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) => literal.Token.ValueText,
                    InterpolatedStringExpressionSyntax interpolation => interpolation.ToString(),
                    _ => null
                };
                if (value is not null && value.Contains('.')) SchemaOwnership.CheckSql(value, owner, file);
            }
        }
    }

    [Fact]
    public void Cross_schema_sql_renames_and_embedded_foreign_keys_are_detected()
    {
        var table = new CreateTableOperation { Schema = "content", Name = "Example" };
        table.ForeignKeys.Add(new AddForeignKeyOperation { Schema = "content", PrincipalSchema = "billing" });
        Assert.Contains("billing", SchemaOwnership.ReferencedSchemas(table));
        Assert.Contains("identity", SchemaOwnership.ReferencedSchemas(new RenameTableOperation
            { Schema = "content", NewSchema = "identity" }));
        Assert.Equal(["billing", "ai", "identity"], SchemaOwnership.ForeignSchemas(
            """UPDATE [Billing].[Plans] SET A = 1 FROM ai.Jobs JOIN "identity"."Users" u ON 1=1""", "content"));
        Assert.Empty(SchemaOwnership.ForeignSchemas("SELECT * FROM [content].[Lessons]", "content"));
    }
}
