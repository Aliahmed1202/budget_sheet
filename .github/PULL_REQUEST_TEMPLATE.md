## Summary
-

## Security & Quality Checklist
- [ ] No hard-coded secrets, credentials, or tokens
- [ ] All inputs validated server-side with FluentValidation
- [ ] RBAC and country-scope authorization enforced and negative-tested
- [ ] Unit/integration tests added and passing
- [ ] `dotnet build --configuration Release` (0 warnings) & `npm run lint` / `typecheck` / `test` / `build` passing
