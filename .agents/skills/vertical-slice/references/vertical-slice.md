# A vertical slice in a single ASP.NET Core project

Adapted from [dotnet-agent-kit](https://github.com/codewithmukesh/dotnet-agent-kit/blob/8a45240877e59bba6420a6d03992f5893d52ccfd/skills/architecture-advisor/references/vertical-slice.md). These examples illustrate one implementation. Treat the conventions, packages, and trade-offs as choices to evaluate for each use case.

## Patterns

### Project layout

```
src/
  MyApp.Api/
    Features/
      Products/
        CreateProduct/
          CreateProductEndpoint.cs
          CreateProductHandler.cs
          CreateProductRequest.cs
          CreateProductRequestValidator.cs
        GetProduct/
          GetProductEndpoint.cs
          GetProductHandler.cs
        Common/
          ProductResponse.cs      # shared by several product features
    Infrastructure/
      IEndpoint.cs  IHandler.cs  EndpointExtensions.cs  RequestValidation.cs  Problems.cs
    Persistence/
      AppDbContext.cs
      Configurations/ProductConfiguration.cs
    Program.cs
tests/
  MyApp.Api.Tests/Features/Products/CreateProductTests.cs
```

### The building blocks

`IEndpoint`, `IHandler`, the validation filter and `Problems` are the same types as in [building-blocks](https://github.com/codewithmukesh/dotnet-agent-kit/blob/8a45240877e59bba6420a6d03992f5893d52ccfd/skills/modular-slices/references/building-blocks.md). Only the discovery entry points differ, because there are no modules:

```csharp
public static class EndpointExtensions
{
    /// <summary>Registers every IHandler and validator in the assembly.</summary>
    public static IServiceCollection AddFeatures(this IServiceCollection services)
    {
        var assembly = typeof(Program).Assembly;
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        foreach (var handler in assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IHandler).IsAssignableFrom(t)))
            services.AddScoped(handler);
        return services;
    }

    /// <summary>Maps every IEndpoint in the assembly under one group with request validation.</summary>
    public static IEndpointRouteBuilder MapEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api")
            .AddEndpointFilterFactory(RequestValidation.Create)
            .ProducesValidationProblem();

        foreach (var type in typeof(Program).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IEndpoint).IsAssignableFrom(t))
                     .OrderBy(t => t.FullName, StringComparer.Ordinal))
            ((IEndpoint)Activator.CreateInstance(type)!).Map(api);

        return app;
    }
}

// Program.cs
builder.Services.AddFeatures();
// ...
app.MapEndpoints();
```

### A slice

```csharp
// Features/Products/CreateProduct/CreateProductRequest.cs
public sealed record CreateProductRequest(string Name, decimal Price);

// Features/Products/CreateProduct/CreateProductRequestValidator.cs
internal sealed class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(200);
        RuleFor(r => r.Price).GreaterThan(0);
    }
}

// Features/Products/CreateProduct/CreateProductEndpoint.cs
internal sealed class CreateProductEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/products", HandleAsync)
            .RequireAuthorization("products.manage")
            .WithTags("Products")
            .WithName("CreateProduct")
            .WithSummary("Adds a product");

    private static Task<Results<Created<ProductResponse>, ProblemHttpResult>> HandleAsync(
        CreateProductRequest request, CreateProductHandler handler, CancellationToken ct) =>
        handler.HandleAsync(request, ct);
}

// Features/Products/CreateProduct/CreateProductHandler.cs
internal sealed class CreateProductHandler(AppDbContext db, TimeProvider clock) : IHandler
{
    public async Task<Results<Created<ProductResponse>, ProblemHttpResult>> HandleAsync(
        CreateProductRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (await db.Products.AnyAsync(p => p.Name == name, ct))
            return Problems.Conflict("products.name-taken", $"A product named '{name}' already exists.");

        var product = Product.Create(name, request.Price, clock.GetUtcNow());
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/products/{product.Id}", ProductResponse.From(product));
    }
}
```

The endpoint is a thin adapter: route, authorization, OpenAPI text and a call. The handler holds the logic and states the HTTP outcome in its return type. Error codes use the same `<area>.<reason>` shape as modules, so a later move to modules keeps the client contract.

### A read slice

```csharp
internal sealed class GetProductHandler(AppDbContext db) : IHandler
{
    public async Task<Results<Ok<ProductResponse>, ProblemHttpResult>> HandleAsync(Guid id, CancellationToken ct)
    {
        var product = await db.Products.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ProductResponse(p.Id, p.Name, p.Price))
            .FirstOrDefaultAsync(ct);

        return product is null ? Problems.NotFound() : TypedResults.Ok(product);
    }
}
```

### Alternative: the Mediator library

Teams that want pipeline behaviors (logging, transactions around every command) can use the source-generated Mediator library (`Mediator.Abstractions` + `Mediator.SourceGenerator`, MIT). Keep the TypedResults union as the response type so OpenAPI still sees the outcomes:

```csharp
using Mediator;

public sealed record CreateProductCommand(string Name, decimal Price)
    : IRequest<Results<Created<ProductResponse>, ProblemHttpResult>>;

internal sealed class CreateProductCommandHandler(AppDbContext db, TimeProvider clock)
    : IRequestHandler<CreateProductCommand, Results<Created<ProductResponse>, ProblemHttpResult>>
{
    public async ValueTask<Results<Created<ProductResponse>, ProblemHttpResult>> Handle(
        CreateProductCommand command, CancellationToken ct)
    {
        var product = Product.Create(command.Name, command.Price, clock.GetUtcNow());
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created($"/api/products/{product.Id}", ProductResponse.From(product));
    }
}

// Endpoint
private static async Task<Results<Created<ProductResponse>, ProblemHttpResult>> HandleAsync(
    CreateProductCommand command, ISender sender, CancellationToken ct) =>
    await sender.Send(command, ct);
```

The cost is an extra indirection (go-to-definition lands on `ISender`, not the handler) and a package. Choose it only when you will actually use pipeline behaviors.

### When the app outgrows one project

Signs: two areas that should not read each other's tables, a second team, or features that keep reaching into another area's entities. Move each area to a module as described in [modular slices](https://github.com/codewithmukesh/dotnet-agent-kit/blob/8a45240877e59bba6420a6d03992f5893d52ccfd/skills/modular-slices/SKILL.md): the feature folders move unchanged, `IEndpoint` routes become relative to the module group, and cross-area calls become contract interfaces or integration events.

## Trade-offs in this example

### Layers inside a slice

```
// Potential issue: a feature folder with its own service layer and repository
Features/Products/CreateProduct/
  IProductService.cs  ProductService.cs  IProductRepository.cs  ProductRepository.cs

// Alternative: the handler uses AppDbContext directly
Features/Products/CreateProduct/
  CreateProductEndpoint.cs  CreateProductHandler.cs  CreateProductRequest.cs  CreateProductRequestValidator.cs
```

### Features calling each other

```csharp
// Potential issue: one feature's handler injected into another
internal sealed class CreateOrderHandler(GetProductHandler getProduct) : IHandler { }

// Alternative: query the data directly, or share an internal helper in Features/Common/
var product = await db.Products.FindAsync([request.ProductId], ct);
```

### One endpoint class per resource

```csharp
// Potential issue: every product change edits this file
public sealed class ProductEndpoints : IEndpointGroup { /* MapPost, MapGet, MapPut, MapDelete */ }

// Alternative: one IEndpoint per feature folder
internal sealed class CreateProductEndpoint : IEndpoint { /* one MapPost */ }
```

### Untyped or mapped results

```csharp
// Potential issue: status codes invisible to the compiler and to OpenAPI
private static async Task<IResult> HandleAsync(...) =>
    (await handler.ExecuteAsync(cmd, ct)).ToHttpResult();

// Alternative
private static Task<Results<Created<ProductResponse>, ProblemHttpResult>> HandleAsync(...) =>
    handler.HandleAsync(request, ct);
```

### Endpoints in Program.cs

```csharp
// Before
app.MapPost("/api/products", async (CreateProductRequest r, AppDbContext db) => { /* logic */ });

// Alternative: Program.cs only calls app.MapEndpoints()
app.MapEndpoints();
```
