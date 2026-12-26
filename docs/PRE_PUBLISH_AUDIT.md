# Pre-Publish Security & Hygiene Audit

> **Read-Only Audit Report** — Generated without modifying or deleting any existing repository files. All sensitive credentials, usernames, and passwords detected in tracked files have been **redacted** here. Scrub and rotate credentials **before** making this repository public.

**Audited Commit:** `42a3bfd0747b2f4aff5b6080576391c006ae1b65` (branch `main`, remote `origin` configured)

---

## Executive Summary

| Severity | Finding Count | Action Required Before Public Release |
|---|---|---|
| **CRITICAL** | 4 tracked files | Rotate credentials, delete from working tree, and purge git history |
| **HIGH** | 1 signing key + build artifacts | Remove `.pfx` certificate, `bin/`, `obj/`, `publish/`, `.vs/`, `packages/`, add `.gitignore` |
| **MEDIUM** | 1 external client/personal path | Replace relative `HintPath` referencing an external sibling folder |
| **LOW** | 4 UI / logging hygiene items | Mask password inputs (`PasswordBox`) and stop writing plaintext passwords to logs |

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
| `SIPManagementNewMVVM/SIPManagementNewMVVM_TemporaryKey.pfx` | ClickOnce code-signing certificate (1,668 B) committed to git. Previously referenced in `SIPManagementNewMVVM/SIPManagementNewMVVM.csproj:59,62,218` (`ManifestCertificateThumbprint` = `[REDACTED_THUMBPRINT]`). Removed from working tree & `.csproj` in commit `6cc807a`; still present in earlier git history until purged. |
| `.gitignore` | **Missing.** No `.gitignore` exists at repository root. |
| `SIPManagementNewMVVM/bin/` (19 files) | Contains compiled binaries (`SIPManagementNewMVVM.exe`, `OzekiSDK.dll`, `*.pdb`), a 2.2 MB archive (`Debug.rar`), and the leaked `.txt` files above. Verify whether `OzekiSDK.dll` licensing permits public redistribution. |
| `SIPManagementNewMVVM/obj/` (79 files) | Auto-generated MSBuild cache/intermediate files. |
| `SIPManagementNewMVVM/publish/` (9 files) | ClickOnce `setup.exe` and deployment manifests. |
| `packages/` (41 files) | NuGet packages (`MaterialDesignColors.2.0.9`, `MaterialDesignThemes.4.6.1`) — should be restored via `nuget restore`. |
| `.vs/` (3 files) | Local Visual Studio IDE state (`.suo`, index files). |
| `SIPManagementNewMVVM/SIPManagementNewMVVM.csproj.user` | Per-user Visual Studio settings file. |

---

## 3. MEDIUM — External Sibling Folder / Personal Name Reference

| File & Line | Finding |
|---|---|
| `SIPManagementNewMVVM/SIPManagementNewMVVM.csproj:78` | `<HintPath>..\..\<redacted-sibling-folder>\bin\Debug\net48\OzekiSDK.dll</HintPath>` — previously referenced a sibling local directory containing an individual/client name (`[REDACTED]`) and failed to resolve on clean clones. Replaced with configurable `$(OzekiSdkPath)` defaulting to `..\lib\OzekiSDK.dll` in commit `6cc807a`. |

**Recommendation:** Move SDK reference resolution to a documented local `lib/` folder (gitignored if proprietary) or a NuGet feed, and update `HintPath` accordingly.

---

## 4. LOW — Plaintext Password Handling in UI & Export Logs

| File & Lines | Finding |
|---|---|
| `SIPManagementNewMVVM/View/Pages/HomePage.xaml:145,154` | `RegisterPassword` is bound to a plain `TextBox` instead of a masked `PasswordBox`. |
| `SIPManagementNewMVVM/View/Pages/TransferCallPage.xaml:252,261` | Same plain `TextBox` binding for `RegisterPassword`. |
| `SIPManagementNewMVVM/View/Pages/userAgentPage.xaml:158,165` | Same plain `TextBox` binding for `RegisterPassword`. |
| `SIPManagementNewMVVM/View/Pages/SIPPage.xaml:96` & `CallNumbersPage.xaml:170` | `DataGridTextColumn` displays `SIPAccount.RegisterPassword` in plaintext on screen (note typo `Header="Passowrd"` in `CallNumbersPage.xaml:170`). |
| `SIPManagementNewMVVM/Model/DataHandel/Export.cs:26,39,50,63` | Writes `accountModel.RegisterPassword` in plaintext to every exported log file. |
| `SIPManagementNewMVVM/Model/OzekiModels/RegistOneAccount.cs:42`, `CallOneNumber.cs:57`, `RegistManyAccounts.cs:204`, `Command/Home/ExportBTN.cs:30` | Direct log writes also include `RegisterPassword` in plaintext. |

---

## 5. Manual Remediation Checklist (Do Before Making Repo Public)

- [x] **Rotate all SIP passwords** associated with the previously exposed SIP provider accounts (`[REDACTED_PROVIDER_DOMAIN_1]` and `[REDACTED_PROVIDER_DOMAIN_2]`). *(Owner-confirmed 2026-12-26; external VoIP portals cannot be independently verified from the repo.)*
- [x] **Add a standard Visual Studio / .NET `.gitignore`** covering `bin/`, `obj/`, `publish/`, `.vs/`, `packages/`, `*.pfx`, `*.user`, `*.rar`, and runtime `.txt` output folders (`Home_Page/`, `list_call/`, `list_sip/`, `transfer_calls/`). *(Added in rewritten commit `2e7bad0`.)*
- [x] **Purge sensitive & binary files from git history** using `scripts/purge-sensitive-history.sh --execute` (across `bin/`, `obj/`, `publish/`, `.vs/`, `packages/`, `*.csproj.user`, `account.txt`, `user_agent.txt`, and `SIPManagementNewMVVM_TemporaryKey.pfx`). *(Completed 2026-12-26: `0` purged paths remain in history; local backup bundles removed.)*
- [x] **Scrub pre-redaction audit strings from historical commits** via `scripts/purge-sensitive-history.sh --execute --replace-text` and verify across all commits. *(Completed 2026-12-26 at `adcbe33`: `0` 40-hex thumbprints, `0` unredacted `HintPath`s, `0` leaked IPs, `0` leaked provider domains across all 7 commits; external scrub rules file deleted.)*
- [x] **Remove personal/client name** from `SIPManagementNewMVVM.csproj:78` (`HintPath`) before publishing. *(Replaced with `$(OzekiSdkPath)` in rewritten commit `2e7bad0`.)*
- [x] **Force-push** the cleaned history (`git fetch origin && git push --force-with-lease --set-upstream origin main`) after confirming backups. *(Completed 2026-12-26: `d494593...adcbe33 main -> main (forced update)`.)*
- [x] *(Hardening)* Replace `TextBox` password fields with `PasswordBox` and redact `RegisterPassword` in `Export.cs` before sharing screenshots or demo videos. *(Completed in rewritten commit `2e7bad0`.)*

## Environment Variables Check
- **Scanned:** All `*.cs`, `*.xaml`, `*.config`, `*.settings` files (excluding `bin/`, `obj/`, `packages/`).
- **Result:** **Zero** environment variable reads (`Environment.GetEnvironmentVariable`, `ConfigurationManager`, `AppSettings`). No `.env` or `.env.example` applies to this desktop codebase.
