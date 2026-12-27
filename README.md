# SIP-Handler

**Multi-threaded Windows desktop VoIP automation workbench for bulk SIP account verification, concurrent outbound dialing, and automated call transfers.**

![C#](https://img.shields.io/badge/C%23-.NET%20Framework%204.8-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/UI-WPF%20%2F%20MVVM-0078D4?style=flat-square&logo=windows&logoColor=white)
![Ozeki](https://img.shields.io/badge/VoIP-Ozeki%20SIP%20SDK-0EA5E9?style=flat-square)
![MaterialDesign](https://img.shields.io/badge/Theme-MaterialDesignInXAML%204.6.1-2563EB?style=flat-square)
![Platform](https://img.shields.io/badge/Platform-Windows-334155?style=flat-square&logo=windows&logoColor=white)

> **Security & Repository Hygiene:** Sensitive build artifacts, ClickOnce signing keys, and historical credential files have been purged from git history, runtime logs redact passwords as `[REDACTED]`, and WPF password fields use masked `PasswordBox` / `MaskedPassword` bindings. See [`docs/PRE_PUBLISH_AUDIT.md`](docs/PRE_PUBLISH_AUDIT.md) for the full audit and remediation record.

---

## The Problem & Architectural Approach

Testing and validating large batches of SIP trunks, outbound routes, and transfer behaviors manually in softphones is slow, error-prone, and does not expose concurrent behavior (such as how providers react to simultaneous registrations, specific SIP error codes, or Attended/Blind transfer handoffs).

**SIP-Handler** (`SIPManagementNewMVVM`) solves this as a standalone Windows desktop control plane built around three pragmatic architectural decisions:

1. **Pure MVVM + `ICommand` Separation:** All four operational views (`Home`, `SIP`, `Call Numbers`, `Transfer Calls`) bind to dedicated ViewModels backed by granular `ICommand` classes, keeping XAML markup decoupled from VoIP orchestration.
2. **Event-Chained VoIP Pipeline:** Instead of tightly polling SIP sockets inside UI code-behind, the orchestration layer composes three focused Ozeki SDK wrappers connected via .NET events: `RegistManyAccounts.registEvent` → `CallManyNumbers.callStartEvent` → `TransferCalls.CallAccepted`.
3. **Zero-Infrastructure Flat-File I/O:** Batch account lists and phone numbers are ingested from plain pipe-delimited (`|`) text files, and every SIP registration/call state code is persisted immediately into categorized log folders via lock-guarded `StreamWriter` calls (`Export.cs`)—requiring no external database server to run on a Windows operator workstation.

*Trade-off:* Favoring a lightweight local-file desktop architecture eliminates deployment overhead and database setup, though it requires careful thread-synchronization and credential hygiene on the host machine (documented in [`docs/context/02_sip_and_call_engine.md`](docs/context/02_sip_and_call_engine.md) and [`docs/PRE_PUBLISH_AUDIT.md`](docs/PRE_PUBLISH_AUDIT.md)).

---

## System Architecture

```mermaid
flowchart LR
    subgraph Input["Local File Inputs"]
        ACC["account.txt / File Picker\n(pipe-delimited SIP accounts)"]
        UA["user_agent.txt\n(custom SIP User-Agent)"]
        NUM["Number List\n(newline-delimited targets)"]
    end

    subgraph UI["WPF Presentation Layer (MaterialDesign Dark)"]
        MW["MainWindow\n(Frame Navigation)"]
        HP["HomePage"]
        SP["SIPPage"]
        CP["CallNumbersPage"]
        TP["TransferCallPage"]
    end

    subgraph VM["ViewModels & ICommand Layer"]
        MWVM["mainWindowViewModel\n+ NavigationBTNS"]
        HVM["HomeViewModel\n(6 Commands)"]
        SVM["SIPViewModel\n(6 Commands)"]
        CVM["CallNumbersViewModel\n(5 Commands)"]
        TVM["TransferCallsViewModel\n(6 Commands)"]
    end

    subgraph Engine["Ozeki VoIP Orchestration (Model/OzekiModels)"]
        RO["RegistOneAccount"]
        CO["CallOneNumber\n(+ Speaker / MediaConnector)"]
        RM["RegistManyAccounts\n(Task.Run Worker Pool)"]
        CM["CallManyNumbers\n(Repeat & Stop-Code Logic)"]
        TC["TransferCalls\n(Attend / Blind / None)"]
    end

    subgraph External["External & Persistence"]
        SIP["SIP Server / Outbound Proxy\n(UDP / TCP via OzekiSDK.dll)"]
        EXP["Export.cs\n(lock-guarded StreamWriter)"]
        LOGS["./Home_Page/  ./list_sip/\n./list_call/  ./transfer_calls/"]
    end

    ACC & UA --> HVM & SVM & CVM & TVM
    NUM --> CVM & TVM
    MW --> MWVM
    MWVM --> HP & SP & CP & TP
    HP --> HVM --> CO --> RO
    SP --> SVM --> RM
    CP --> CVM --> CM --> RM
    TP --> TVM --> TC --> CM
    RO & RM & CO & CM & TC <--> SIP
    RO & CO --> LOGS
    RM & CM & TC --> EXP --> LOGS
```

---

## Core Workflow Sequence (Bulk Dial & Call Transfer)

```mermaid
sequenceDiagram
    autonumber
    actor Operator
    participant VM as TransferCallsViewModel / CallNumbersViewModel
    participant Reg as RegistManyAccounts
    participant SIP as SIP Server (UDP/TCP)
    participant Call as CallManyNumbers
    participant Xfer as TransferCalls
    participant Exp as Export (Locked Logs)

    Operator->>VM: Load accounts & target numbers, click Start
    VM->>Reg: Regist() [Task.Run pool, ThreadNumber]
    Reg->>SIP: CreateSoftPhone() + RegisterPhoneLine(TCP/UDP)

    alt SIP 200 OK (Registration Succeeded)
        SIP-->>Reg: RegistrationStateChanged (StatusCode = 200)
        Reg->>Exp: ExportAccount("list_call" | "transfer_calls", 200)
        Reg->>Call: Invoke registEvent(Tuple<IPhoneLine, ISoftPhone>)
        Call->>SIP: CreateCallObject() + call.Start()

        alt CallState.InCall (200 OK)
            SIP-->>Call: CallStateChanged (200, InCall)
            Call->>Exp: ExportCall(statusCode, reason)
            alt Transfer Mode = Attend / Blind
                Call->>Xfer: Invoke callStartEvent(ICall)
                Xfer->>SIP: AttendedTransfer() / BlindTransfer()
                Xfer->>Exp: ExportAttend() / ExportBlind()
            else Mode = None (Call Numbers)
                Call->>Call: Wait FinishCallTimer -> HangUp()
            end
        else Stop-Code Triggered (codeStop1 / codeStopAll)
            SIP-->>Call: CallStateChanged (matching stop code)
            Call->>Exp: ExportCall(stopCode, reason)
            Call->>SIP: HangUp() single call or mark all isTaken = true
        else Call Exception
            Call->>Reg: RefreshAccount(phoneLine, accountModel)
            Reg->>SIP: Re-register & log *_refresh.txt
        end
    else Error Code Matches errorCode ("Stop Without Accounts Errors")
        SIP-->>Reg: RegistrationStateChanged (StatusCode == errorCode)
        Reg->>Exp: ExportAccount(..., errorCode)
        Reg->>Reg: Set StartStopState = false & alert operator
    end
```

---

## Engineering Highlights

- **Event-Chained VoIP Orchestration (`RegistManyAccounts` → `CallManyNumbers` → `TransferCalls`):** Composes registration, dialing, and transfer modules cleanly via custom C# delegates/events (`registEvent`, `callStartEvent`), enabling both standalone bulk SIP checking (`Operation = false`) and chained dial/transfer runs (`Operation = true`) from the same registration engine.
- **Multi-Threaded Worker Pool with Cooperative Cancellation:** `RegistManyAccounts.Regist()` and `CallManyNumbers.Call()` fan out work across configurable `Task.Run` pools controlled by `ThreadNumber`, shared `StartStopState` pause/stop flags, and `isTaken` work-claim markers—plus staggered startup delays (`100ms`/`50ms`) to distribute initial line acquisition.
- **Configurable SIP Response Handling & Repeat Policies:** Supports runtime stop rules by SIP status code (`errorCode` with `"Stop Without Accounts Errors"` during registration; `codeStop1` to abort a single call and `codeStopAll` to halt the remaining queue during transfer runs) alongside `ByTimer` and `ForEver` repetition modes.
- **Thread-Safe Categorized Status Persistence (`Export.cs`):** Uses dedicated lock monitors (`OBJ` and `OBJ1`) around `StreamWriter` calls to partition registration, call, attended-transfer, and blind-transfer records by HTTP/SIP status code into `./list_sip/`, `./list_call/`, and `./transfer_calls/`.
- **Live Reactive Desktop UI (`INotifyPropertyChanged`):** `AccountModel` and `NumberModel` propagate live SIP status codes (`_state`, `_CallState`) and reason phrases (`_reason`) directly to MaterialDesign dark-mode `DataGrid` views via two-way WPF bindings, while `CallOneNumber` provides direct speaker audio monitoring via `MediaConnector` and `PhoneCallAudioReceiver`.
- **Credential Redaction & Masked Password UI:** `Export.FormatAccountLine()` centralizes pipe-delimited serialization with `Export.RedactedSecret` (`"[REDACTED]"`) across both `Export.cs` and direct Ozeki/command log writes, ensuring zero plaintext SIP passwords hit disk. In WPF, `PasswordBoxAssistant` enables two-way MVVM binding on `MaterialDesignPasswordBox` controls while `AccountModel.MaskedPassword` masks read-only `DataGrid` password columns.

---

## Annotated Directory Structure

```text
SIP-Handler/
├── .gitignore                            # Excludes bin/, obj/, publish/, packages/, *.pfx, lib/*.dll & runtime logs
├── SIPManagementNewMVVM.sln              # Visual Studio solution targeting .NET Framework 4.8
├── lib/
│   └── README.md                         # Setup guide for local gitignored OzekiSDK.dll
├── scripts/
│   └── purge-sensitive-history.sh        # Dry-run-by-default git filter-repo history purge helper
├── SIPManagementNewMVVM/
│   ├── App.xaml / App.xaml.cs            # MaterialDesign Dark theme & 6 static ViewModel resources
│   ├── App.config                        # .NET Framework v4.8 runtime configuration
│   ├── packages.config                   # NuGet deps (MaterialDesignColors 2.0.9, Themes 4.6.1)
│   ├── View/
│   │   ├── Helpers/PasswordBoxAssistant.cs # Two-way attached-property binding helper for PasswordBox
│   │   ├── Windows/MainWindow.xaml       # Top navigation bar + Frame host window
│   │   └── Pages/                        # HomePage, SIPPage, CallNumbersPage, TransferCallPage, userAgentPage
│   ├── ViewModel/
│   │   ├── Windows/                      # mainWindowViewModel & NavigationBTNS command
│   │   └── Pages/
│   │       ├── HomeViewModel.cs          # Single-account registration, call, speaker & export state
│   │       ├── SIPViewModel.cs           # Bulk SIP registration settings & account collection
│   │       ├── CallNumbersViewModel.cs   # Bulk dialing settings, error codes & target numbers
│   │       ├── TransferCallsViewModel.cs # Transfer mode (Attend/Blind/None) & repeat controls
│   │       ├── userAgentsViewModel.cs    # INotifyPropertyChanged + NumberModel wired (tab disabled pending commands)
│   │       └── Command/                  # Granular ICommand classes grouped by page
│   └── Model/
│       ├── ComponentModel/               # MainWindowItemList, RadioBtTranfser UI helper models
│       ├── DataModel/                    # AccountModel (+ MaskedPassword), NumberModel (INotifyPropertyChanged)
│       ├── DataHandel/                   # AccountTextFile parser & thread-locked redacted Export writer
│       └── OzekiModels/                  # REGISTER/CALLS interfaces + Ozeki SDK wrappers
├── docs/
│   ├── PROJECT_CONTEXT.md                # Master architectural & module context index
│   ├── context/                          # Deep dives (MVVM, SIP/Call engine, Data & I/O)
│   ├── flows/                            # 4 editable Excalidraw v2 (.excalidraw) architecture diagrams
│   └── PRE_PUBLISH_AUDIT.md              # Security audit & completed git hygiene remediation record
└── showcase/
    ├── demo.html                         # Standalone dark-mode interactive flow simulator
    ├── FlowSimulator.tsx                 # React + TypeScript + Tailwind portfolio simulator
    └── portfolio-meta.json               # GitHub & belal-hassan.com case-study metadata
```

---

## Quick Start

> This is a **Windows WPF (.NET Framework 4.8)** desktop application. It does **not** use environment variables (`.env`); all runtime inputs are loaded from local text files next to the executable.

### Prerequisites
- **Windows 10/11** with **Visual Studio 2022** (or Build Tools) and **.NET Framework 4.8 Developer Pack**
- **Ozeki VoIP SIP SDK (`OzekiSDK.dll`)** — place your licensed copy at `lib/OzekiSDK.dll` (gitignored; see [`lib/README.md`](lib/README.md)), or override `$(OzekiSdkPath)` at build time via `/p:OzekiSdkPath="C:\path\to\OzekiSDK.dll"`.

### Runtime Input Files (next to `SIPManagementNewMVVM.exe`)
1. **`user_agent.txt`** — optional single-line custom SIP User-Agent string.
2. **`account.txt`** — pipe-delimited single/startup SIP account record:
   ```text
   DomainServerHost|DisplayName|RegisterName|UserName|RegisterPassword|OutboundProxy
   ```
   *(Example placeholder: `sip.example.com|Test Line|1001|1001|CHANGE_ME|203.0.113.10:5060`)*
3. **Bulk Account & Number Files** — selected at runtime via the **Insert** buttons on the `SIP`, `Call Numbers`, and `Transfer Calls` pages.
   > **Parser Note:** `AccountTextFile.Handel()` maps field index `2` → `UserName` and index `3` → `RegisterName` (reversed relative to `HomeViewModel` / `TransferCallsViewModel`). See [`docs/context/03_data_models_and_io.md`](docs/context/03_data_models_and_io.md).

### Build & Run (Windows Developer PowerShell)
```powershell
nuget restore SIPManagementNewMVVM.sln
msbuild SIPManagementNewMVVM.sln /p:Configuration=Release /p:Platform="Any CPU"
.\SIPManagementNewMVVM\bin\Release\SIPManagementNewMVVM.exe
```

---

## Demo Showcase

Live zero-download architecture simulation (renders directly on GitHub—no download or JavaScript required):

![SIP-Handler Live Architecture Flow Simulator](showcase/architecture-flow.svg)

Want interactive scenario buttons, Play/Pause, Reset, and a scrollable event log?

- **Interactive Browser Demo:** Open [`showcase/demo.html`](showcase/demo.html) in any browser (zero dependencies, 3 interactive scenarios).
- **Portfolio React Component:** Embed [`showcase/FlowSimulator.tsx`](showcase/FlowSimulator.tsx) inside a React + TypeScript + Tailwind site (`belal-hassan.com`).
- **Editable Architecture Diagrams:** Browse the 4 Excalidraw v2 diagrams in [`docs/flows/`](docs/flows/README.md).

---

## Documentation Index

| Resource | Description |
|---|---|
| [`docs/PROJECT_CONTEXT.md`](docs/PROJECT_CONTEXT.md) | Executive context pack & verified module map |
| [`docs/context/01_architecture_and_mvvm.md`](docs/context/01_architecture_and_mvvm.md) | WPF shell, static ViewModels & command bindings |
| [`docs/context/02_sip_and_call_engine.md`](docs/context/02_sip_and_call_engine.md) | Ozeki VoIP wrappers, threading, recovery & known quirks |
| [`docs/context/03_data_models_and_io.md`](docs/context/03_data_models_and_io.md) | Data models, pipe-delimited parsing & locked log export |
| [`docs/flows/README.md`](docs/flows/README.md) | Excalidraw v2 architecture & lifecycle flow suite |
| [`docs/PRE_PUBLISH_AUDIT.md`](docs/PRE_PUBLISH_AUDIT.md) | Security audit & completed git hygiene remediation record |
