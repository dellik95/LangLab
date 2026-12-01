## Summary
- Resolves #<issue-number>
- Brief description of changes:

## Definition of Done Checklist
- [ ] Branch is based on `develop` and targets `develop` (or `develop` → `main` release PR)
- [ ] Backend `Release` build & all tests pass (including `LangLab.ArchitectureTests`)
- [ ] Any EF Core migrations were generated strictly via `dotnet ef migrations add` (zero manual edits to migrations/snapshots)
- [ ] Frontend production build & unit tests pass
- [ ] `npm run i18n:check` passes (all `uk.json` & `en.json` keys in sync)
- [ ] Accessibility verified (WCAG 2.1 AA, keyboard focus, `aria-live`, `lang` attributes)
- [ ] Security & privacy checked (no secrets, neutral auth responses, RFC 7807 ProblemDetails with `traceId`)
- [ ] OpenAPI contract updated if endpoints changed
