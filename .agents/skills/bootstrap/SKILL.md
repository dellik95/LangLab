---
name: bootstrap
description: "Initializes a fresh copy of Milan Jovanović’s Clean Architecture .NET template when explicitly requested. Ініціалізація нової копії шаблону."
---

# Bootstrap a fresh Clean Architecture template

Use this workflow only for an explicitly requested new project based on a separately supplied template. Establish the new project name, destination, namespace preference and whether the Todos sample should be removed. Work within the designated fresh copy. Keep the existing LangLab application outside the rename and cleanup scope.

1. Check for the template’s `CleanArchitecture.slnx`, `src/Web.Api` and sample Todos files. If using the supplied ZIP, extract into the requested new directory. Check for existing work before overwriting any destination.
2. Rename the solution. If a namespace prefix is requested, update project paths, references, namespaces, imports, assembly names, internals visibility and test references consistently. Recheck configuration identifiers, database names, JWT issuer and audience, Compose service references and documentation.
3. If sample removal was requested, remove only the sample’s endpoints, use cases, model, persistence configuration and tests in that copy. Check context interfaces, test fixtures and references to TodoItems. Preserve independent identity and infrastructure features. Use migration history appropriate to the target database.
4. Build and test the new solution and check for dangling sample names or references after each stage. Report the resulting location and any unverified dependencies.
