# Recorded Assumptions

1. **SDK & Target Framework:** The host environment has .NET 9 SDK (`9.0.308`) and .NET 8 runtimes (`8.0.22`). All backend projects target `net8.0` (LTS) and use EF Core `8.0.11`.
2. **Benin 2026 Source Data:** `d:\Hammer Group\demo_budget\src\data\beninData.ts` and `d:\Hammer Group\2026 Budget-BENIN.xlsx` are present in the parent directory and will be used in Milestone 4 to seed Benin 2026 into SQL Server and build golden-test fixtures.
3. **Database (No Docker):** Microsoft SQL Server 2019 is already installed and provided by the client. The application connects via connection string and creates/updates the schema exclusively via EF Core migrations. Integration tests run against a dedicated `_Test` database on the SQL Server 2019 instance.
4. **IIS Hosting (No Docker):** Production and staging run on Windows Server + IIS (API hosted in-process via ASP.NET Core Module V2; SPA served as static files with URL Rewrite and hardened `web.config` headers).
5. **No Hard-Coded Secrets:** All passwords and cryptographic keys use environment variables / Windows DPAPI / Azure Key Vault in production, with non-secret placeholder examples in `.env.example`.
6. **Styling & Grid:** Tailwind CSS v3.4 (PostCSS) with Vite is used for stable compatibility with React 19, AG-Grid Community, and ESLint 9 flat config.
7. **Fiscal Years:** The reference data seeder populates Tax/FX rates for `2026` and `2027` across all 11 countries per `SYSTEM_SPECIFICATION.md` §2.1.
8. **Mail Catcher:** Local development uses `smtp4dev` as the local SMTP catcher for user invite and password reset emails.
9. **Audit Trail Immutability:** Enforced via a dedicated append-only service + SHA-256 hash chain (`PrevHash`/`Hash`) + a documented SQL Server least-privilege script granting the application DB user `INSERT, SELECT` only on `AuditEvents` (no `UPDATE` or `DELETE`).
