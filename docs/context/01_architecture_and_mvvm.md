# 01 — Architecture & MVVM Layer

## Application Entry & Window Shell
- **`App.xaml`** merges four MaterialDesign resource dictionaries (`MaterialDesignTheme.Dark.xaml`, `MaterialDesignTheme.Defaults.xaml`, `MaterialDesignColor.Blue.xaml`, `MaterialDesignColor.LightBlue.xaml`), defines shared control styles (`ButtonTabls`, `EnterDataTextBox`, `TextBlockStyle`), and instantiates six application-scoped ViewModel singletons via `StaticResource`:
  - `mainWindow` (`mainWindowViewModel`)
  - `homePage` (`HomeViewModel`)
  - `callNumbersPage` (`CallNumbersViewModel`)
  - `SIPPage` (`SIPViewModel`)
  - `TransferCallsPage` (`TransferCallsViewModel`)
  - `userAgentPage` (`userAgentsViewModel`)
- **`App.xaml.cs` (`App.OnStartup`)** creates `MainWindow` and a fresh `mainWindowViewModel`, binds `mainWindow.DataContext`, invokes `mainWindowViewModel.setContext(mainWindow)`, and calls `mainWindow.Show()`. (Note: a commented-out UAC self-elevation block remains in `OnStartup`.)
- **`View/Windows/MainWindow.xaml`** renders an `850x600` shell with a top horizontal `ItemsControl` navigation bar bound to `_MainWindowItemList` and a lower `Frame` (`NavigationUIVisibility="Hidden"`).

## Navigation Flow (`NavigationBTNS.cs`)
`mainWindowViewModel` populates four active menu items (`User-Agent` is commented out at line 42 of `mainWindowViewModel.cs`):
1. `"Home"` → `new HomePage()`
2. `"SIP"` → `new SIPPage()`
3. `"Call Numbers"` → `new CallNumbersPage()`
4. `"Transfer Calls"` → `new TransferCallPage()`
*(Case `"User-Agent"` remains wired in `NavigationBTNS.Execute` to `new userAgentPage()`, though hidden from the menu.)*

Because each page XAML typically binds to its `App.xaml` `StaticResource` ViewModel, navigating between tabs preserves ViewModel state across page recreations.

## Page-to-Command Matrix
| Workspace | ViewModel | Commands (`ViewModel/Pages/Command/<Page>/`) | Backing Engine |
|---|---|---|---|
| **Home** | `HomeViewModel` | `RegistBTN`, `UNRegistBTN`, `CallBTN`, `HangUpBTN`, `SpeakerBTN`, `ExportBTN` | `CallOneNumber` (wraps `RegistOneAccount`) |
| **SIP** | `SIPViewModel` | `insertTextBTN`, `startRegistBTN`, `pauseRegistBTN`, `StartFromZeroBTN`, `unRegistAllBTN`*, `UnRegistOneBTN`* | `RegistManyAccounts` (`Operation = false`) |
| **Call Numbers** | `CallNumbersViewModel` | `insertAccountTextBTN`, `insertNumberTextBTN`, `startBTN`, `pauseBTN`, `startFromZeroBTN` | `CallManyNumbers` (`Operation = true`, `isTransfer = false`) |
| **Transfer Calls** | `TransferCallsViewModel` | `insertNumberTextBTN`, `startBTN`, `stopBTN`, `hangUpBTN`, `openSP`, `unRegistBTN` (body commented out) | `TransferCalls` (`isTransfer = true`, `Mode`: `Attend`/`Blind`/`None`) |
| **User-Agent** | `userAgentsViewModel` (`INotifyPropertyChanged`, `NumberModel`) | Command stubs compiled in `.csproj` (`insertUseragentTextBTN`, `resumeBTN`, `stopBTN`, `testAllBTN`) | `DataContext="{StaticResource userAgentPage}"` wired at `userAgentPage.xaml:9`; disabled in `mainWindowViewModel.cs:42` until commands are implemented |

*\*`UnRegistAllBTN` and `UnRegistOneBTN` properties exist on `SIPViewModel`, though the constructor only instantiates `StartRegistBTN`, `PauseRegistBTN`, `StartFromZeroBTN`, and `InsertTextBTN`.*

## Masked Password Binding (`View/Helpers/PasswordBoxAssistant.cs`)
WPF's `PasswordBox.Password` is not a dependency property, so `PasswordBoxAssistant` bridges it safely into MVVM:
- Exposes attached properties `BindPassword` (`bool`), `BoundPassword` (`string`, `BindsTwoWayByDefault` with `UpdateSourceTrigger.PropertyChanged`), and private re-entrancy guard `UpdatingPassword` (`bool`).
- Attaches/detaches `Loaded`, `Unloaded`, and `PasswordChanged` handlers cleanly and normalizes `null` values to `string.Empty`.
- Registered in `SIPManagementNewMVVM.csproj:142` and used with `Style="{StaticResource MaterialDesignPasswordBox}"` on:
  - `HomePage.xaml:155-156` (`_NunberModel.AccountModel.SIPAccount.RegisterPassword`)
  - `TransferCallPage.xaml:262-263` (`_AccountModel.SIPAccount.RegisterPassword`)
  - `userAgentPage.xaml:167-168` (`NumberModel.AccountModel.SIPAccount.RegisterPassword`)
- Read-only `DataGridTextColumn` password columns bind to `{Binding MaskedPassword}` (`AccountModel.cs:20`) in `SIPPage.xaml:96` and `CallNumbersPage.xaml:170` (typo `Header="Passowrd"` fixed to `Header="Password"`).

## Startup File Initialization
- `HomeViewModel` and `TransferCallsViewModel` both ensure `./user_agent.txt` and `./account.txt` exist on construction, read `UserAgent`, and split `./account.txt` by `'|'` into `SIPAccount` fields (`[0]` DomainServerHost, `[1]` DisplayName, `[2]` RegisterName, `[3]` UserName, `[4]` RegisterPassword, `[5]` OutboundProxy).
- `HomeViewModel` also ensures `./Home_Page` exists; `SIPViewModel` ensures `./SIP` exists (though `Export` writes bulk SIP logs to `./list_sip`).
- `CallNumbersViewModel` and `SIPViewModel` ensure `./user_agent.txt` exists and load `_userAgent` / `_UserAgent`.
