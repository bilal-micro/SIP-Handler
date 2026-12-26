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
  - `HomeViewModel.cs:85-90`, `TransferCallsViewModel.cs:194-199`, `Export.cs:26,39,50,63`, `RegistOneAccount.cs:42`, `CallOneNumber.cs:57`:
    `DomainServerHost | DisplayName | RegisterName | UserName | RegisterPassword | OutboundProxy`
  - When importing files exported by this app back through `AccountTextFile`, `UserName` and `RegisterName` are swapped.
- Any malformed/trailing blank line triggers `MessageBox.Show("Format isnt Correct")` and breaks out of the loop.

## Export Writer (`Model/DataHandel/Export.cs`)
Uses two static lock objects (`OBJ` and `OBJ1`) to serialize concurrent file writes from worker threads:

| Method | Lock | Output Path Pattern | Record Format |
|---|---|---|---|
| `ExportAccount` | `OBJ` | `./{DictName}/account_{statusCode}.txt` | `Domain\|Display\|RegName\|User\|Pass\|Proxy` *(no trailing `\n`)* |
| `ExportCall` | `OBJ1` | `./{DictName}/call_{phone}_{statusCode}.txt` | `Domain\|Display\|RegName\|User\|Pass\|Proxy\|accState\|phone\|code:reason\n` |
| `ExportAttend` | `OBJ` | `./transfer_calls/{from}_{to}_Attend.txt` | `Domain\|Display\|RegName\|User\|Pass\|Proxy\|from:to:Attend\n` |
| `ExportBlind` | `OBJ` | `./transfer_calls/{from}_{to}_Blind.txt` | `Domain\|Display\|RegName\|User\|Pass\|Proxy\|from:to:Blind\n` |

Additional direct writes outside `Export.cs`:
- `RegistOneAccount.cs:44` → `./Home_Page/account_{StatusCode}.txt`
- `CallOneNumber.cs:58` → `./Home_Page/call_{PhoneNumber}.txt`
- `Command/Home/ExportBTN.cs:31` → `./home_page.txt`
- `RegistManyAccounts.cs:207` → `./list_call/account_{StatusCode}_refresh.txt`

> **Caveat:** `ExportAttend` and `ExportBlind` call `File.CreateText(...)` without disposing the returned `StreamWriter` before immediately calling `File.AppendAllText(...)` on the same path, which can throw an `IOException` file-lock error on first creation. All exported records also write `RegisterPassword` in plaintext.

## Environment Variables
None. Zero calls to `Environment.GetEnvironmentVariable`, `ConfigurationManager`, or `AppSettings` exist in the codebase. All runtime configuration lives in `./account.txt`, `./user_agent.txt`, and user-selected `.txt` files.
