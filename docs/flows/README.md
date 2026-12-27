# Excalidraw v2 Architecture & Flow Diagrams

All diagrams in this directory strictly conform to the **Excalidraw v2 JSON schema** and are grounded 100% in verified source files from `SIPManagementNewMVVM`.

## How to Open
- **Browser:** Visit [excalidraw.com](https://excalidraw.com) → Menu → **Open** → select any `.excalidraw` file below.
- **VS Code:** Install the **Excalidraw** extension (`pomdtr.excalidraw-editor`) and click any `.excalidraw` file directly inside the workspace.

## Diagram Index

| File | Purpose | Key Source Files / Symbols |
|---|---|---|
| [`01_system_architecture.excalidraw`](01_system_architecture.excalidraw) | High-level layered WPF MVVM + Ozeki SDK + Flat-File topology (4 active tabs; `userAgentPage` wired but disabled in nav) | `MainWindow.xaml`, `mainWindowViewModel.cs`, `HomeViewModel.cs`, `SIPViewModel.cs`, `CallNumbersViewModel.cs`, `TransferCallsViewModel.cs`, `RegistManyAccounts.cs`, `CallManyNumbers.cs`, `TransferCalls.cs`, `Export.cs` |
| [`02_bulk_sip_registration_flow.excalidraw`](02_bulk_sip_registration_flow.excalidraw) | Multi-threaded bulk SIP account check, export, and `registEvent` dispatch | `SIPPage.xaml`, `AccountTextFile.cs::Handel`, `RegistManyAccounts.cs::Regist`, `UnRegistOne`, `Export.cs::ExportAccount` |
| [`03_call_and_transfer_lifecycle.excalidraw`](03_call_and_transfer_lifecycle.excalidraw) | Event-chained dialing, stop codes, `Attend`/`Blind` transfer, and recovery | `CallManyNumbers.cs::Call`, `RegistrationAccount`, `TransferCalls.cs::CallAccepted`, `AttendTransfer`, `BlindTransfer`, `RegistManyAccounts.cs::RefreshAccount`, `Export.cs::ExportCall` |
| [`04_data_import_export_flow.excalidraw`](04_data_import_export_flow.excalidraw) | Input file parsing, `INotifyPropertyChanged` models, masked password UI, and redacted lock-guarded logs | `AccountTextFile.cs`, `AccountModel.cs::MaskedPassword`, `NumberModel.cs`, `PasswordBoxAssistant.cs`, `Export.cs::FormatAccountLine`, `RegistOneAccount.cs`, `CallOneNumber.cs`, `ExportBTN.cs` |

## Color Legend
- **Blue (`#d0ebff` / `#1971c2`)** — WPF UI / Views & File-Picker Triggers
- **Green (`#d3f9d8` / `#2f9e44`)** — ViewModels & `ICommand` Handlers
- **Purple (`#e5dbff` / `#6741d9`)** — Ozeki VoIP Core Services & Data Models
- **Orange (`#ffe8cc` / `#e8590c`)** — Flat-File Inputs, `Export.cs`, and Log Folders
- **Gray (`#f1f3f5` / `#495057`)** — External SIP Server / Ozeki SDK / Worker Control
- **Pink Diamond (`#ffdeeb` / `#c2255c`)** — Branching Decisions & Error Recovery
