# 03 — Data Models & Flat-File I/O

## Domain Models (`Model/DataModel/`)
Both core models implement `INotifyPropertyChanged` and expose wrapper properties (`_state`, `_reason`, `_CallState`) that fire `RaisePropertyChangedEvent()` for live WPF `DataGrid` binding.

### `AccountModel.cs`
| Property | Type | Default | Purpose |
|---|---|---|---|
| `RegistTime` | `int` | `1000` | Registration wait timeout (ms) |
| `RefreshTime` | `int` | `1000` | Configured refresh interval (ms) |
| `UserAgent` | `string` | `null` | SIP `User-Agent` header override |
| `TransportType` | `string` | `null` | `"TCP"` or `"UDP"` |
| `SIPAccount` | `Ozeki.VoIP.SIPAccount` | `new SIPAccount()` | Domain, DisplayName, UserName, RegisterName, RegisterPassword, OutboundProxy |
| `MaskedPassword` | `string` (read-only) | `""` or `"••••••••"` | Computed display mask (`AccountModel.cs:20`) for WPF `DataGridTextColumn` bindings |
| `RegisterRequier` | `bool` | `true` | Maps to `SIPAccount.RegistrationRequired` |
| `state` / `_state` | `int` | `0` | Latest SIP registration status code (`200`, `403`, etc.) |
| `reason` / `_reason` | `string` | `null` | Latest SIP reason phrase |
| `isTaken` | `bool` | `false` | Worker-pool claim marker |

### `NumberModel.cs`
| Property | Type | Default | Purpose |
|---|---|---|---|
| `AccountModel` | `AccountModel` | `new AccountModel()` | Associated SIP account |
| `CallTimer` | `int` | `1000` | Max call/ring duration (ms) |
| `FinishCallTimer` | `int` | `1000` | Post-answer hold before hangup (ms) |
| `PhoneNumber` | `string` | `"Phone Number"` | Destination number to dial |
| `CallID` | `string` | `null` | Ozeki `IPhoneCall.CallID` |
| `CallStates` | `List<int>` | `[]` | Recorded call status code history |
| `CallReasons` | `List<string>` | `[]` | Recorded `CallState` enum names |
| `CallState` / `_CallState` | `int` | `0` | Latest SIP call status code |
| `reason` / `_reason` | `string` | `null` | Latest call reason phrase |
| `isTaken` | `bool` | `false` | Worker-pool claim marker |

### UI Component Models (`Model/ComponentModel/`)
- `MainWindowItemList.cs` — `Content` (`string`) + `Command` (`object`) for top navigation items.
- `RadioBtTranfser.cs` — `Content` (`string`) + `isChecked` (`bool`) for Transfer (`Attend`, `Blind`, `None`) and Repeat (`ForEver`, `ByTimer`) radio groups.

## File Parsing (`AccountTextFile.cs`)
- `AccountTextFile.Handel()` reads the selected text file, splits lines on `\n`, and splits each line on `'|'`.
- **Field mapping discrepancy (important):**
  - `AccountTextFile.Handel()` (`Model/DataHandel/AccountTextFile.cs:31-37`):
    `DomainServerHost | DisplayName | UserName | RegisterName | RegisterPassword | OutboundProxy`
  - `HomeViewModel.cs:84-90`, `TransferCallsViewModel.cs:193-199`, `Export.cs:25` (`FormatAccountLine`), `RegistOneAccount.cs:43`, `CallOneNumber.cs:58`:
    `DomainServerHost | DisplayName | RegisterName | UserName | [REDACTED] | OutboundProxy`
  - When importing files exported by this app back through `AccountTextFile`, `UserName` and `RegisterName` are swapped (and exported password slots contain `[REDACTED]`).
- Any malformed/trailing blank line triggers `MessageBox.Show("Format isnt Correct")` and breaks out of the loop.

## Export Writer (`Model/DataHandel/Export.cs`)
Uses two static lock objects (`OBJ` and `OBJ1`) to serialize concurrent file writes from worker threads, ensures target directories exist via `Directory.CreateDirectory(...)`, and centralizes password redaction through `Export.RedactedSecret = "[REDACTED]"` and `Export.FormatAccountLine(SIPAccount accountModel, bool trimProxy = false)` (`Export.cs:17,22-26`):

| Method | Lock | Output Path Pattern | Record Format |
|---|---|---|---|
| `ExportAccount` | `OBJ` | `./{DictName}/account_{statusCode}.txt` | `Domain\|Display\|RegName\|User\|[REDACTED]\|Proxy` *(no trailing `\n`)* |
| `ExportCall` | `OBJ1` | `./{DictName}/call_{phone}_{statusCode}.txt` | `Domain\|Display\|RegName\|User\|[REDACTED]\|Proxy\|accState\|phone\|code:reason\n` |
| `ExportAttend` | `OBJ` | `./transfer_calls/{from}_{to}_Attend.txt` | `Domain\|Display\|RegName\|User\|[REDACTED]\|Proxy\|from:to:Attend\n` |
| `ExportBlind` | `OBJ` | `./transfer_calls/{from}_{to}_Blind.txt` | `Domain\|Display\|RegName\|User\|[REDACTED]\|Proxy\|from:to:Blind\n` |

Additional direct writes outside `Export.cs` (all routed through `Export.FormatAccountLine(...)` so zero plaintext passwords are written):
- `RegistOneAccount.cs:43-46` → `Directory.CreateDirectory("./Home_Page")` + `./Home_Page/account_{StatusCode}.txt`
- `CallOneNumber.cs:58-60` → `Directory.CreateDirectory("./Home_Page")` + `./Home_Page/call_{PhoneNumber}.txt`
- `Command/Home/ExportBTN.cs:31-32` → `./home_page.txt`
- `RegistManyAccounts.cs:204-208` → `Directory.CreateDirectory("./list_call")` + `./list_call/account_{StatusCode}_refresh.txt`

> **Hardening Notes:** Undisposed `File.CreateText(...)` calls previously inside `ExportAttend`/`ExportBlind` were removed in commit `2e7bad0` (replaced with `Directory.CreateDirectory("./transfer_calls")` + `File.AppendAllText`). All runtime `.txt` credential/export folders (`account.txt`, `user_agent.txt`, `home_page.txt`, `Home_Page/`, `list_call/`, `list_sip/`, `transfer_calls/`, `SIP/`) are ignored by `.gitignore`.

## Environment Variables
None. Zero calls to `Environment.GetEnvironmentVariable`, `ConfigurationManager`, or `AppSettings` exist in the codebase. All runtime configuration lives in `./account.txt`, `./user_agent.txt`, and user-selected `.txt` files.
