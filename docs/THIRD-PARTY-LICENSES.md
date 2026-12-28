# Third-Party Licenses & Asset Audit

Inventory of direct dependencies and bundled assets across `src/` for TokenHUD `v1.3.0`.

## Direct NuGet Dependencies

| Project | Package | Version | License | Notes |
| --- | --- | --- | --- | --- |
| `TokenHud.Core` | `Microsoft.Data.Sqlite.Core` | `10.0.10` | MIT | Managed ADO.NET wrapper for read-only Codex SQLite metadata queries. |
| `TokenHud.Core` | `SQLitePCLRaw.provider.winsqlite3` | `3.0.4` | Apache-2.0 | Uses Windows' built-in `winsqlite3.dll`; avoids shipping a separate SQLite binary. |
| `TokenHud.App` | `CommunityToolkit.WinUI.Notifications` | `7.1.2` | MIT | Native Windows toast notification helper (with tray fallback). |
| `TokenHud.Cli` | _(none)_ | — | — | References `TokenHud.Core` only; zero extra NuGet packages. |
| `TokenHud.SelfTest` | _(none)_ | — | — | Dependency-light test runner referencing `TokenHud.Core`. |

## Runtime

- **.NET 10 Runtime** (self-contained `win-x64` publish in `Build-TokenHudPackage.ps1`): MIT License (Microsoft Corporation).

## Repository Assets

| Asset | Location | Provenance / License |
| --- | --- | --- |
| Application Icon | `src/TokenHud.App/Assets/TokenHUD.ico` | First-party Fluent Studio asset. |
| UI Typography | `Segoe UI Variable Text` / `Segoe UI` | OS-provided system font (not redistributed in the package). |
| Documentation Screenshots | `docs/screenshots/*.png` | First-party synthetic demo captures; not bundled in the app package. |

## Release Checklist Before External Distribution

1. Re-run `dotnet list TokenHud.slnx package --include-transitive` to confirm transitive license compliance.
2. Supply `-CertThumbprint` (or `TOKENHUD_SIGN_CERT`) to `scripts/Build-TokenHudPackage.ps1` to produce a SHA-256 signed `TokenHUD.exe`.
3. Verify the accompanying `TokenHUD-win-x64.zip.sha256` digest matches the published archive.
