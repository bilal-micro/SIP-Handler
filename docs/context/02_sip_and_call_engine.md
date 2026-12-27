# 02 — SIP & Call Orchestration Engine (`Model/OzekiModels/`)

## Interfaces vs. Concrete Classes
- `REGISTER.cs` declares `ISoftPhone SoftPhone`, `IPhoneLine PhoneLine`, `int Regist()`, `bool UnRegist()`.
- `CALLS.cs` declares `IPhoneCall PhoneCall`, `NumberModel Call()`, `void OpenSpeaker()`, `void HangUP()`.
- Neither interface is formally implemented (`: REGISTER` / `: CALLS`) by the concrete classes below; they serve as conceptual contracts from an earlier refactor.

## Single-Account / Single-Call Path (`Home`)
### `RegistOneAccount.cs`
- Constructor creates `SoftPhoneFactory.CreateSoftPhone(20000, 205000, AccountModel.UserAgent)` and a `Stopwatch`.
- `Regist()` maps `TransportType` (`"TCP"` / `"UDP"`), calls `SoftPhone.CreatePhoneLine(configuration)`, attaches `RegistrationStateChanged` to update `AccountModel._state`, ensure `./Home_Page` exists (`Directory.CreateDirectory` at line 45), and append a redacted pipe-delimited record via `Export.FormatAccountLine(accountModel)` (line 43) to `./Home_Page/account_{e.StatusCode}.txt`, sets `AccountModel._state = 200` if `RegistrationRequired`, calls `SoftPhone.RegisterPhoneLine(PhoneLine)`, and optionally busy-waits `AccountModel.RegistTime` ms.
- `UnRegist()` calls `SoftPhone.UnregisterPhoneLine(PhoneLine)`. Errors surface via `MessageBox.Show`.

### `CallOneNumber.cs`
- Composes `RegistOneAccount`, `Speaker.GetDefaultDevice()`, `PhoneCallAudioReceiver`, and `MediaConnector`.
- `Call(ref List<NumberModel> numberModels)` runs on `Task.Factory.StartNew`, creates `PhoneCall`, records `Data.CallID`, hooks `CallStateChanged` to ensure `./Home_Page` exists and log via `Export.FormatAccountLine(accountModel)` (lines 58–59) to `./Home_Page/call_{PhoneNumber}.txt`, appends states/reasons, busy-waits `Data.FinishCallTimer` when `200 / InCall`, and calls `HangUp()`. Outer timer busy-waits `Data.CallTimer` before hanging up. On exception, calls `SIPModel.Regist()` to refresh registration.
- `OpenSpeaker()` connects `mediaReceiver` → `speaker`, attaches to `PhoneCall`, and starts audio playback.

## Event-Chained Multi-Threaded Pipeline
```text
RegistManyAccounts.registEvent  ──(200 OK, Operation=true)──►  CallManyNumbers.RegistrationAccount()
CallManyNumbers.callStartEvent  ──(200 OK, InCall, Operation=true)──►  TransferCalls.CallAccepted()
```

### `RegistManyAccounts.cs`
- Spawns `ThreadNumber` background `Task.Run` loops (staggered by `100ms` between launches and `500ms` between iterations).
- Claims accounts using `AccountModels[counter].isTaken`, creates a fresh `ISoftPhone` per account (`SoftPhoneFactory.CreateSoftPhone(5000, 10000, userAgent)`), configures `TCP`/`UDP`, and registers the line.
- `RegistrationStateChanged` updates `_state`/`_reason`, logs via `Export.ExportAccount`:
  - `Operation == false` → `"list_sip"`; if `200 OK`, calls `UnRegistOne(PhoneLine, SoftPhone)`.
  - `Operation == true`, `isTransfer == false` → `"list_call"`.
  - `Operation == true`, `isTransfer == true` → `"transfer_calls"`.
  - If `StatusCode == Int32.Parse(errorCode)` and `Operation && errorHandler == "Stop Without Accounts Errors"` → sets `StartStopState = false` and alerts via `MessageBox.Show`.
  - If `StatusCode == 200 && Operation` → invokes `registEvent(new Tuple<IPhoneLine, ISoftPhone>(PhoneLine, SoftPhone), e)`.
- `UnRegistOne` unregisters, closes `softPhone`, and removes both from the lists. `UnRegistAll` iterates and unregisters all `PhoneLines`. `RefreshAccount` re-registers a dropped line, ensures `./list_call` exists, and logs via `Export.FormatAccountLine(accountModel)` (lines 204–207) to `./list_call/account_{e.StatusCode}_refresh.txt`.

### `CallManyNumbers.cs`
- Constructor instantiates `RegistManyAccounts(userAgent)` and subscribes `registEvent += RegistrationAccount`.
- `Call(IPhoneLine, ISoftPhone)` copies `Numbers` locally per account (so each account can dial the full list independently), spawns `ThreadNumber` `Task.Run` workers (staggered by `50ms`), claims numbers via `isTaken`, creates `IPhoneCall`, and logs state transitions via `Export.ExportCall` (`"transfer_calls"` if `Operation == true`, else `"list_call"`).
- Stop-code rules (when `Operation == true`):
  - `StatusCode == codeStop1` → hangs up the active call and increments `counter`.
  - `StatusCode == codeStopAll` → marks every `NumberModel.isTaken = true` to halt remaining calls.
- On `200 / CallState.InCall`:
  - `Operation == false` (`None`): waits `FinishCallTimer`, hangs up.
  - `Operation == true` (`Attend`/`Blind`): invokes `CallStartEvent(call, e)`.
- Repeat modes: `"ByTimer"` (decrements `TimeRepaet`) and `"ForEver"` reset `isTaken = false`.
- Recovery: `catch` displays the error and calls `RegistManyAccounts.RefreshAccount(phoneLine, accountModel)`.

### `TransferCalls.cs`
- Composes `CallManyNumbers(userAgent)` and subscribes `callStartEvent += CallAccepted`.
- `CallAccepted` appends the answered `ICall` to `AcceptedCall` and dispatches on `Mode`:
  - `"Attend"`: when `AcceptedCall.Count >= 2`, calls `AcceptedCall[0].AttendedTransfer(AcceptedCall[1])`, logs via `Export.ExportAttend`, and removes both entries.
  - `"Blind"`: when `AcceptedCall.Count >= 1`, calls `AcceptedCall[0].BlindTransfer(CallManyNumbers.Numbers[0].PhoneNumber)`, logs via `Export.ExportBlind`, and removes index `0`.
- Also provides `HangUp(callID)` and `OpenSpeaker(callID)`.

## Verified Implementation Caveats (Read-Only Observations)
Documented for accuracy—**not modified** under the zero-code-modification rule:
1. **`RegistOneAccount.cs:22`**: `CreateSoftPhone(20000, 205000, ...)` passes a max port (`205000`) above the valid UDP port ceiling (`65535`).
2. **`RegistManyAccounts.cs:70`**: Loop condition `counter < AccountModels.Count - 1` skips the last account in the list.
3. **`RegistManyAccounts.cs:100-101, 80-84`**: `PhoneLines`, `SoftPhones`, and `isTaken` are accessed across concurrent `Task.Run` workers without locks.
4. **`RegistManyAccounts.cs:209` vs `CallManyNumbers.cs:185`**: `RefreshAccount` invokes `RegistrationEvent(phoneLine, e)` with a raw `IPhoneLine`, whereas `RegistrationAccount` casts `sender` to `Tuple<IPhoneLine, ISoftPhone>`.
5. **`TransferCalls.cs:45-46`**: `AcceptedCall.RemoveAt(0); AcceptedCall.RemoveAt(1);` shifts indices after the first removal (likely intended to be `RemoveAt(0)` twice). `speaker`, `connector`, and `mediaReceiver` fields are also never initialized in the constructor.
6. **`CallNumbers/startBTN.cs` & `startFromZeroBTN.cs`**: `CallManyNumbers.Operation` defaults to `false` and is never set to `true` by those commands; `RegistManyAccounts.Operation` is set to `true`.
7. **Busy-wait timers**: `RegistOneAccount`, `RegistManyAccounts`, `CallOneNumber`, and `CallManyNumbers` use tight `while (stopwatch.ElapsedMilliseconds <= ...)` loops rather than `await Task.Delay(...)`.
