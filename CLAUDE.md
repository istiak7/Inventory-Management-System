# Inventory Management System - Architecture Guide
## Important Notes
- I am not good at English, so your response should be simple and clear and human readable and explainable.
## Stack
- .NET 10 Minimal API
- EF Core + PostgreSQL (Npgsql)
- MediatR (CQRS pattern)
- FluentValidation + ValidationBehavior pipeline
- JWT Authentication

## Project Structure

```
Features/
  <FeatureName>/
    Command/
      <ActionName>/
        <Action>Command.cs          # IRequest<Result>
        <Action>CommandHandler.cs   # IRequestHandler
        <Action>Validator.cs        # AbstractValidator
        <Action>Endpoint.cs         # IEndpoint (Minimal API)
    Query/
      <ActionName>/
        <Action>Query.cs            # IRequest<Result>
        <Action>QueryHandler.cs     # IRequestHandler
        <Action>Response.cs         # DTO (sealed record)
        <Action>Endpoint.cs         # IEndpoint (Minimal API)

Entities/
  BaseEntity.cs                     # Id, CreatedAt, UpdatedAt, IsActive
  <EntityName>.cs

Database/
  AppDbContext.cs
  Configurations/<Entity>Configuration.cs

Shared/
  IEndpoint.cs                      # Minimal API endpoint contract
  Result.cs                         # Unified response wrapper
  ValidationBehaivor.cs             # MediatR pipeline behavior
  JwtSettings.cs
  Repository/
    IBaseRepository.cs
    BaseRepository.cs
  Extensions/
    DependencyExtensions/           # Service registration extensions
    PaginationExtensions/
      EFCorePaginationExtensions.cs # .ToPagedResultAsync(pageNumber, pageSize)
      PageResult.cs                 # PagedResult<T> with metadata
      DapperPaginationExtension.cs

Middleware/
  ExceptionHandlingMiddleware.cs
```

## Conventions
- use kebab-case for endpoint URLs
### Result Wrapper
All handlers return `Result` from `Inventory_Management_System.Shared`:
```csharp
return new Result { IsSuccess = true, StatusCode = 200, Status = "Success", Message = "...", Data = ... };
```

### Endpoint Registration
Endpoints are auto-discovered via reflection in `Program.cs`. Any class implementing `IEndpoint` is picked up automatically — no manual registration needed.

### Pagination (EF Core)
- Use pagination extension methods for queries:
```csharp
    Default: `pageNumber = 1`, `pageSize = 10`.
```

### Response DTOs
Use `sealed record` for query responses.

### Commands vs Queries
- Commands (write): use `IBaseRepository<T>` injected via constructor
- Queries (read/paginated): inject `AppDbContext` directly for `IQueryable` access

### Endpoint Tags
Group related endpoints with `.WithTags("FeatureName")` for Swagger grouping.

### Use Result Pattern
Use the `Result` pattern for consistent error handling across all API endpoints.

### Complexity 
- Always keep the code simple and avoid unnecessary complexity also human readable.but optimized for performance and maintainability.

<!-- code-review-graph MCP tools -->
## MCP Tools: code-review-graph

**IMPORTANT: This project has a knowledge graph. ALWAYS use the
code-review-graph MCP tools BEFORE using Grep/Glob/Read to explore
the codebase.** The graph is faster, cheaper (fewer tokens), and gives
you structural context (callers, dependents, test coverage) that file
scanning cannot.

### When to use graph tools FIRST

- **Exploring code**: `semantic_search_nodes` or `query_graph` instead of Grep
- **Understanding impact**: `get_impact_radius` instead of manually tracing imports
- **Code review**: `detect_changes` + `get_review_context` instead of reading entire files
- **Finding relationships**: `query_graph` with callers_of/callees_of/imports_of/tests_for
- **Architecture questions**: `get_architecture_overview` + `list_communities`

Fall back to Grep/Glob/Read **only** when the graph doesn't cover what you need.

### Key Tools

| Tool | Use when |
|------|----------|
| `detect_changes` | Reviewing code changes — gives risk-scored analysis |
| `get_review_context` | Need source snippets for review — token-efficient |
| `get_impact_radius` | Understanding blast radius of a change |
| `get_affected_flows` | Finding which execution paths are impacted |
| `query_graph` | Tracing callers, callees, imports, tests, dependencies |
| `semantic_search_nodes` | Finding functions/classes by name or keyword |
| `get_architecture_overview` | Understanding high-level codebase structure |
| `refactor_tool` | Planning renames, finding dead code |

### Workflow

1. The graph auto-updates on file changes (via hooks).
2. Use `detect_changes` for code review.
3. Use `get_affected_flows` to understand impact.
4. Use `query_graph` pattern="tests_for" to check coverage.
