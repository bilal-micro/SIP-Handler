# Project Context Pack — SIP-Handler

> Verified against branch `main` at commit `42a3bfd0747b2f4aff5b6080576391c006ae1b65`. Zero production code modified.

## 1. Executive Overview
**SIP-Handler** (solution/assembly `SIPManagementNewMVVM`) is a Windows desktop VoIP automation and SIP testing application built with **C#**, **WPF**, **MVVM**, **MaterialDesignInXAML**, and the **Ozeki VoIP SIP SDK**. It enables telecom engineers and QA operators to:
- Register and test a single SIP account, place a 1-to-1 call, attach local speaker audio, and export call-state logs (**Home**).
- Batch-register and immediately validate/unregister large lists of SIP accounts across multiple worker threads (**SIP**).
- Run concurrent account-to-number outbound call campaigns with configurable ring timers, transport (`TCP`/`UDP`), error codes, and repeat modes (**Call Numbers**).
- Automate **Attended** and **Blind** call transfers on answered calls with per-code stop conditions (**Transfer Calls**).

## 2. Tech Stack & Runtime Topology
| Layer | Technology / Package | Source |
|---|---|---|
| Runtime | `.NET Framework v4.8` (`WinExe`) | `SIPManagementNewMVVM/SIPManagementNewMVVM.csproj`, `App.config` |
| UI Framework | WPF (XAML Pages inside `MainWindow` `Frame`) | `View/Windows/MainWindow.xaml`, `View/Pages/*.xaml` |
| UI Theme | `MaterialDesignThemes` `4.6.1`, `MaterialDesignColors` `2.0.9` (Dark, Blue/LightBlue) | `packages.config`, `App.xaml` |
| VoIP & Media Engine | `OzekiSDK.dll` (`Ozeki.VoIP`, `Ozeki.Media`, `Ozeki.Network`) | `SIPManagementNewMVVM.csproj` (external `HintPath`) |
| Architecture Pattern | MVVM with `INotifyPropertyChanged` + custom `ICommand` classes | `ViewModel/`, `Model/` |
| Persistence / Config | Flat pipe-delimited (`\|`) `.txt` files on local disk (no DB, no `.env`) | `Model/DataHandel/`, `HomeViewModel.cs`, `TransferCallsViewModel.cs` |

## 3. Repository & Module Map
- **Entry & Shell**: `App.xaml` / `App.xaml.cs` → `View/Windows/MainWindow.xaml` → `ViewModel/Windows/mainWindowViewModel.cs` + `NavigationBTNS.cs`.
- **Pages & ViewModels**:
  - `HomePage.xaml` ↔ `HomeViewModel.cs` (`CallOneNumber`, `RegistOneAccount`)
  - `SIPPage.xaml` ↔ `SIPViewModel.cs` (`RegistManyAccounts`, `Operation = false`)
  - `CallNumbersPage.xaml` ↔ `CallNumbersViewModel.cs` (`CallManyNumbers`, `Operation = true`, `isTransfer = false`)
  - `TransferCallPage.xaml` ↔ `TransferCallsViewModel.cs` (`TransferCalls` → `CallManyNumbers`, `isTransfer = true`)
  - `userAgentPage.xaml` ↔ `userAgentsViewModel.cs` (empty stub; nav item commented out in `mainWindowViewModel.cs`)
- **VoIP Engine (`Model/OzekiModels/`)**:
  - Interfaces: `REGISTER.cs`, `CALLS.cs` (defined but not formally implemented by concrete classes)
  - Single-line: `RegistOneAccount.cs`, `CallOneNumber.cs`
  - Multi-threaded: `RegistManyAccounts.cs`, `CallManyNumbers.cs`, `TransferCalls.cs`
- **Data Models & I/O**:
  - Entities: `Model/DataModel/AccountModel.cs`, `Model/DataModel/NumberModel.cs`
  - UI Helpers: `Model/ComponentModel/MainWindowItemList.cs`, `Model/ComponentModel/RadioBtTranfser.cs`
  - File Handlers: `Model/DataHandel/AccountTextFile.cs`, `Model/DataHandel/Export.cs`

## 4. Core Execution Flows (Verified Call Chains)
1. **App Startup & Navigation:** `App.OnStartup` → instantiates `MainWindow` & `mainWindowViewModel` → `setContext(mainWindow)` → `NavigationBTNS.Execute(pageName)` → `MainWindow.Frame.NavigationService.Navigate(...)`.
2. **Single-Account Call (Home):** `RegistBTN.Execute` → `CallOneNumber.SIPModel.Regist()` → `SoftPhone.RegisterPhoneLine(PhoneLine)` → `./Home_Page/account_{status}.txt`. Then `CallBTN.Execute` → `CallOneNumber.Call(ref numberModels)` → `PhoneCall.Start()` → `./Home_Page/call_{phone}.txt`; `SpeakerBTN.Execute` → `OpenSpeaker()`.
3. **Bulk SIP Check (SIP):** `insertTextBTN.Execute` → `AccountTextFile.Handel()` → `startRegistBTN.Execute` → `RegistManyAccounts.Regist()` (`Operation = false`) → `Task.Run` pool → `Export.ExportAccount(..., "list_sip", code)` → `UnRegistOne()` on `200 OK` or timer expiry.
4. **Bulk Outbound Dialing (Call Numbers):** `startBTN.Execute` / `startFromZeroBTN.Execute` → `CallManyNumbers.RegistManyAccounts.Regist()` (`Operation = true`, `isTransfer = false`) → `registEvent` (`200 OK`) → `CallManyNumbers.RegistrationAccount` → `CallManyNumbers.Call` → `Export.ExportCall(..., "list_call", ...)`.
5. **Automated Call Transfer (Transfer Calls):** `startBTN.Execute` → `TransferCalls.CallManyNumbers.RegistManyAccounts.Regist()` (`isTransfer = true`, `ThreadNumber = 1`) → `registEvent` → `CallManyNumbers.Call` → `CallState.InCall` → `callStartEvent` → `TransferCalls.CallAccepted` → `AttendTransfer()` / `BlindTransfer()` → `Export.ExportAttend` / `Export.ExportBlind`.

## 5. Deep-Dive Module Index
- [`01_architecture_and_mvvm.md`](context/01_architecture_and_mvvm.md) — Shell startup, static ViewModel resources, pages, and full `ICommand` matrix.
- [`02_sip_and_call_engine.md`](context/02_sip_and_call_engine.md) — Ozeki SDK wrappers, event-chaining contracts, concurrency behavior, error recovery, and verified implementation caveats.
- [`03_data_models_and_io.md`](context/03_data_models_and_io.md) — `AccountModel` / `NumberModel` schemas, pipe-delimited parsing rules, output directory layout, and `Export` locking.
- [`flows/README.md`](flows/README.md) — 4 Excalidraw v2 architecture & lifecycle flow diagrams.
- [`PRE_PUBLISH_AUDIT.md`](PRE_PUBLISH_AUDIT.md) — Read-only security & hygiene audit (tracked credentials, `.pfx` key, external `HintPath`, git history).

## 6. Configuration, Build & Safe Extension Points
- **Environment variables:** None. All config is read from `./account.txt` and `./user_agent.txt` relative to working directory.
- **Automated tests:** None present in the solution.
- **Safe extension points (future work):** Implementing `REGISTER`/`CALLS` interfaces consistently, replacing flat-file credentials with encrypted storage, unifying `AccountTextFile` field order, and migrating `Task.Run` shared lists to `ConcurrentBag`/`ConcurrentQueue`.
