# Pre-Publish Security & Hygiene Audit

> **Status: Remediated (Historical Audit + Verified Fixes)** — Originally generated as a read-only audit before history rewriting and hardening. All sensitive credentials, domains, IPs, and certificate thumbprints remain **redacted**. Remediation completed across commits `2e7bad0`–`26663e3` (branch `main`, `8` commits total).

**Original Audited Commit:** `42a3bfd` (pre-rewrite) · **Current Verified HEAD:** `26663e3cd2252e7555343ce705026333d3d9b890` (`origin/main`, clean)

---

## Executive Summary

| Severity | Finding Count | Action Required / Status |
|---|---|---|
| **CRITICAL** | 4 tracked files | **Resolved:** Rotated (owner-confirmed), removed, and purged from git history |
| **HIGH** | 1 signing key + build artifacts | **Resolved:** `.pfx`, `bin/`, `obj/`, `publish/`, `.vs/`, `packages/` purged; `.gitignore` added (`2e7bad0`) |
| **MEDIUM** | 1 external client/personal path | **Resolved:** Replaced with `$(OzekiSdkPath)` defaulting to `..\lib\OzekiSDK.dll` (`2e7bad0`) |
| **LOW** | 4 UI / logging hygiene items | **Resolved:** `PasswordBoxAssistant`, `MaskedPassword`, and `Export.FormatAccountLine` (`2e7bad0`) |

---

## 1. CRITICAL — Tracked Live SIP Credentials & Server Endpoints

Compiled debug output directories contain real pipe-delimited SIP account credentials (`domain|display|registerName|userName|password|outboundProxy`) committed directly to git:

| File Path | Lines / Size | Domains / Proxies Detected (Credentials Redacted) |
|---|---|---|
| `SIPManagementNewMVVM/bin/Debug/account.txt` | 9 lines (796 B) | `[REDACTED_PROVIDER_DOMAIN_1]` / proxy `[REDACTED_PROXY_IP]:5060` (multiple extensions + plaintext passwords) |
| `SIPManagementNewMVVM/bin/Debug/Home_Page/account_0.txt` | 2 lines (160 B) | `[REDACTED_PROVIDER_DOMAIN_2]:5060` / proxy `[REDACTED_PROVIDER_DOMAIN_2]` (plaintext credentials) |
| `SIPManagementNewMVVM/bin/Debug/list_call/account_0.txt` | 78 lines (5,753 B) | `[REDACTED_PROVIDER_DOMAIN_1]` / proxy `[REDACTED_PROXY_IP]:5060` (repeated account export records + plaintext passwords) |
| `SIPManagementNewMVVM/bin/Debug/list_sip/account_0.txt` | 16 lines (737 B) | `[REDACTED_PROVIDER_DOMAIN_1]` / proxy `[REDACTED_PROXY_IP]:5060` (plaintext passwords) |

> **Why deleting in a new commit is NOT enough:** These files exist in the existing git history (`9c68291` → `42a3bfd`). After rotating the affected SIP passwords, rewrite history using `git filter-repo` or BFG Repo-Cleaner before publishing.

---

## 2. HIGH — Signing Key, Missing `.gitignore`, and Tracked Build Artifacts

| File / Directory | Details |
|---|---|
| `SIPManagementNewMVVM/SIPManagementNewMVVM_TemporaryKey.pfx` | ClickOnce code-signing certificate (1,668 B) committed in original history. Previously referenced in `SIPManagementNewMVVM.csproj` (`ManifestCertificateThumbprint` = `[REDACTED_THUMBPRINT]`). Removed (`GenerateManifests=false`, `SignManifests=false`) in `2e7bad0` and purged from history. |
| `.gitignore` | **Resolved in `2e7bad0`.** Standard Visual Studio / .NET `.gitignore` added at repo root (covers build output, `.vs/`, `packages/`, `*.pfx`, `lib/*.dll`, and runtime `.txt` logs). |
| `SIPManagementNewMVVM/bin/` (19 files) | Formerly tracked compiled binaries, `Debug.rar`, and leaked `.txt` files. **Purged from history;** local licensed `OzekiSDK.dll` moved to gitignored `lib/OzekiSDK.dll`. |
| `SIPManagementNewMVVM/obj/` (79 files) | Auto-generated MSBuild cache/intermediate files. |
| `SIPManagementNewMVVM/publish/` (9 files) | ClickOnce `setup.exe` and deployment manifests. |
| `packages/` (41 files) | NuGet packages (`MaterialDesignColors.2.0.9`, `MaterialDesignThemes.4.6.1`) — should be restored via `nuget restore`. |
| `.vs/` (3 files) | Local Visual Studio IDE state (`.suo`, index files). |
| `SIPManagementNewMVVM/SIPManagementNewMVVM.csproj.user` | Per-user Visual Studio settings file. |

---

## 3. MEDIUM — External Sibling Folder / Personal Name Reference

| File & Line | Finding |
|---|---|
| `SIPManagementNewMVVM/SIPManagementNewMVVM.csproj:36,73` | Previously `<HintPath>..\..\<redacted-sibling-folder>\bin\Debug\net48\OzekiSDK.dll</HintPath>` (contained an individual/client name `[REDACTED]`). Replaced with configurable `$(OzekiSdkPath)` defaulting to `..\lib\OzekiSDK.dll` in commit `2e7bad0`. |

**Status:** **Resolved.** Local `lib/` directory is gitignored (`lib/*.dll`, keeping `lib/README.md`) with MSBuild override support (`/p:OzekiSdkPath=...`).

---

## 4. LOW — Plaintext Password Handling in UI & Export Logs (Resolved in `2e7bad0`)

| File & Lines | Original Finding & Resolution |
|---|---|
| `SIPManagementNewMVVM/View/Pages/HomePage.xaml:155-156` | Replaced plain `TextBox` with `MaterialDesignPasswordBox` + `PasswordBoxAssistant` (`BindPassword`/`BoundPassword`). |
| `SIPManagementNewMVVM/View/Pages/TransferCallPage.xaml:262-263` | Replaced plain `TextBox` with `MaterialDesignPasswordBox` + `PasswordBoxAssistant`. |
| `SIPManagementNewMVVM/View/Pages/userAgentPage.xaml:9,167-168` | Replaced plain `TextBox` with `MaterialDesignPasswordBox` + `PasswordBoxAssistant`; `DataContext` wired in `1e4b38f`. |
| `SIPManagementNewMVVM/View/Pages/SIPPage.xaml:96` & `CallNumbersPage.xaml:170` | Bound `DataGridTextColumn` to read-only `AccountModel.MaskedPassword` (`••••••••`) and fixed `Header="Passowrd"` → `Header="Password"`. |
| `SIPManagementNewMVVM/Model/DataHandel/Export.cs:17,22-69` | Added `RedactedSecret = "[REDACTED]"` and `FormatAccountLine(...)`; added `Directory.CreateDirectory(...)`; removed undisposed `File.CreateText` handles. |
| `RegistOneAccount.cs:43,45`, `CallOneNumber.cs:58-59`, `RegistManyAccounts.cs:204,207`, `Command/Home/ExportBTN.cs:31` | Routed all direct log writes through `Export.FormatAccountLine(...)` (plus `Directory.CreateDirectory` on the 3 Ozeki classes). |

---

## 5. Manual Remediation Checklist (Do Before Making Repo Public)

- [x] **Rotate all SIP passwords** associated with the previously exposed SIP provider accounts (`[REDACTED_PROVIDER_DOMAIN_1]` and `[REDACTED_PROVIDER_DOMAIN_2]`). *(Owner-confirmed 2026-12-26; external VoIP portals cannot be independently verified from the repo.)*
- [x] **Add a standard Visual Studio / .NET `.gitignore`** covering `bin/`, `obj/`, `publish/`, `.vs/`, `packages/`, `*.pfx`, `*.user`, `*.rar`, and runtime `.txt` output folders (`Home_Page/`, `list_call/`, `list_sip/`, `transfer_calls/`). *(Added in rewritten commit `2e7bad0`.)*
- [x] **Purge sensitive & binary files from git history** using `scripts/purge-sensitive-history.sh --execute` (across `bin/`, `obj/`, `publish/`, `.vs/`, `packages/`, `*.csproj.user`, `account.txt`, `user_agent.txt`, and `SIPManagementNewMVVM_TemporaryKey.pfx`). *(Completed 2026-12-26: `0` purged paths remain in history; local backup bundles removed.)*
- [x] **Scrub pre-redaction audit strings from historical commits** via `scripts/purge-sensitive-history.sh --execute --replace-text` and verify across all commits. *(Completed 2026-12-26 at `adcbe33` / verified through `26663e3`: `0` 40-hex thumbprints, `0` unredacted `HintPath`s, `0` leaked IPs, `0` leaked provider domains across all history; external scrub rules file deleted.)*
- [x] **Remove personal/client name** from `SIPManagementNewMVVM.csproj:78` (`HintPath`) before publishing. *(Replaced with `$(OzekiSdkPath)` in rewritten commit `2e7bad0`.)*
- [x] **Force-push** the cleaned history (`git fetch origin && git push --force-with-lease --set-upstream origin main`) after confirming backups. *(Completed 2026-12-26: `d494593...adcbe33 main -> main (forced update)`.)*
- [x] *(Hardening)* Replace `TextBox` password fields with `PasswordBox` and redact `RegisterPassword` in `Export.cs` before sharing screenshots or demo videos. *(Completed in rewritten commit `2e7bad0`.)*

## Environment Variables Check
- **Scanned:** All `*.cs`, `*.xaml`, `*.config`, `*.settings` files (excluding `bin/`, `obj/`, `packages/`).
- **Result:** **Zero** environment variable reads (`Environment.GetEnvironmentVariable`, `ConfigurationManager`, `AppSettings`). No `.env` or `.env.example` applies to this desktop codebase.
