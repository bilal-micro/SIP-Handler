using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ozeki.VoIP;
using SIPManagementNewMVVM.Model.DataHandel;
using SIPManagementNewMVVM.Model.DataModel;

namespace SIPManagementNewMVVM.Model.OzekiModels
{
    internal class UserAgentTester
    {
        private const string LogDirectory = "./user_agent_tests";
        private static readonly object LogLock = new object();

        private readonly object _stateLock = new object();
        private readonly ConcurrentDictionary<string, IPhoneCall> _activeCalls = new ConcurrentDictionary<string, IPhoneCall>();
        private readonly List<Tuple<ISoftPhone, IPhoneLine>> _activeLines = new List<Tuple<ISoftPhone, IPhoneLine>>();

        private CancellationTokenSource _cts;
        private int _isRunning;

        public int ThreadNumber { get; set; } = 2;
        public int RegistTimer { get; set; } = 1000;
        public int RingCallTimer { get; set; } = 1000;
        public string NumberToCall { get; set; } = string.Empty;
        public string TransportType { get; set; } = "TCP";
        public bool RegisterRequire { get; set; } = true;
        public string ErrorHandler { get; set; } = "Continue";

        public bool IsRunning => Volatile.Read(ref _isRunning) == 1;

        public bool Start(
            IList<AccountModel> targets,
            ObservableCollection<NumberModel> callResults,
            bool resetTaken,
            Action<Action> dispatchToUi,
            Action onCompleted)
        {
            if (targets == null || targets.Count == 0)
                return false;

            if (Interlocked.CompareExchange(ref _isRunning, 1, 0) != 0)
                return false;

            Action<Action> dispatch = dispatchToUi ?? (action => action());
            var queue = new ConcurrentQueue<AccountModel>();

            foreach (AccountModel item in targets)
            {
                if (item == null)
                    continue;
                if (resetTaken)
                {
                    item.isTaken = false;
                    item._state = 0;
                    item._reason = string.Empty;
                }
                if (!item.isTaken)
                {
                    item.RegisterRequier = RegisterRequire;
                    queue.Enqueue(item);
                }
            }

            if (queue.IsEmpty)
            {
                Interlocked.Exchange(ref _isRunning, 0);
                onCompleted?.Invoke();
                return false;
            }

            if (resetTaken && callResults != null)
                dispatch(() => callResults.Clear());

            var cts = new CancellationTokenSource();
            lock (_stateLock)
            {
                _cts = cts;
                _activeLines.Clear();
            }

            int workerCount = Math.Max(1, ThreadNumber);
            var workers = new List<Task>(workerCount);
            for (int i = 0; i < workerCount; i++)
            {
                workers.Add(Task.Run(() => RunWorker(queue, callResults, dispatch, cts)));
            }

            Task.WhenAll(workers).ContinueWith(_ =>
            {
                CleanupActiveResources();
                lock (_stateLock)
                {
                    if (ReferenceEquals(_cts, cts))
                        _cts = null;
                }
                cts.Dispose();
                Interlocked.Exchange(ref _isRunning, 0);
                onCompleted?.Invoke();
            });

            return true;
        }

        public void Stop()
        {
            CancellationTokenSource cts;
            lock (_stateLock)
            {
                cts = _cts;
            }

            try
            {
                cts?.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }

            CleanupActiveResources();
        }

        public bool HangUp(string callId)
        {
            if (string.IsNullOrWhiteSpace(callId))
                return false;

            if (!_activeCalls.TryRemove(callId, out IPhoneCall call))
                return false;

            try
            {
                call.HangUp();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void RunWorker(
            ConcurrentQueue<AccountModel> queue,
            ObservableCollection<NumberModel> callResults,
            Action<Action> dispatch,
            CancellationTokenSource cts)
        {
            CancellationToken token = cts.Token;
            while (!token.IsCancellationRequested && queue.TryDequeue(out AccountModel target))
            {
                target.isTaken = true;
                TestSingleUserAgent(target, callResults, dispatch, cts);
                WaitInterruptible(150, token);
            }
        }

        private void TestSingleUserAgent(
            AccountModel target,
            ObservableCollection<NumberModel> callResults,
            Action<Action> dispatch,
            CancellationTokenSource cts)
        {
            CancellationToken token = cts.Token;
            ISoftPhone softPhone = null;
            IPhoneLine phoneLine = null;
            Tuple<ISoftPhone, IPhoneLine> trackedLine = null;
            bool shouldStop = false;

            try
            {
                SIPAccount clonedSip = CloneSipAccount(target.SIPAccount, RegisterRequire);
                softPhone = SoftPhoneFactory.CreateSoftPhone(5000, 10000, target.UserAgent ?? string.Empty);

                var configuration = new PhoneLineConfiguration(clonedSip);
                configuration.TransportType = string.Equals(TransportType, "UDP", StringComparison.OrdinalIgnoreCase)
                    ? Ozeki.Network.TransportType.Udp
                    : Ozeki.Network.TransportType.Tcp;

                phoneLine = softPhone.CreatePhoneLine(configuration);
                trackedLine = Tuple.Create(softPhone, phoneLine);
                lock (_stateLock)
                {
                    _activeLines.Add(trackedLine);
                }

                int registeredFlag = 0;
                phoneLine.RegistrationStateChanged += (sender, e) =>
                {
                    target._state = e.StatusCode;
                    target._reason = e.ReasonPhrase;
                    AppendLog(target, clonedSip, "REG", e.StatusCode, e.ReasonPhrase);

                    if (e.StatusCode == 200)
                        Volatile.Write(ref registeredFlag, 1);
                    else if (ShouldStopOnStatus(e.StatusCode))
                    {
                        shouldStop = true;
                        SafeCancel(cts);
                        Volatile.Write(ref registeredFlag, 1);
                    }
                };

                softPhone.RegisterPhoneLine(phoneLine);
                int regTimeout = Math.Max(0, RegistTimer);
                if (regTimeout > 0)
                {
                    WaitForRegistration(phoneLine, () => Volatile.Read(ref registeredFlag) == 1, regTimeout, token);
                }

                string dialNumber = NumberToCall?.Trim();
                if (!token.IsCancellationRequested && !shouldStop && !string.IsNullOrEmpty(dialNumber) &&
                    (!RegisterRequire || phoneLine.RegistrationInfo.IsRegistered))
                {
                    PlaceTestCall(softPhone, phoneLine, target, clonedSip, dialNumber, callResults, dispatch, cts);
                }
            }
            catch (Exception ex)
            {
                target._reason = ex.Message;
                if (string.Equals(ErrorHandler, "Stop", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ErrorHandler, "Stop Without Accounts Errors", StringComparison.OrdinalIgnoreCase))
                {
                    SafeCancel(cts);
                }
            }
            finally
            {
                if (trackedLine != null)
                {
                    lock (_stateLock)
                    {
                        _activeLines.Remove(trackedLine);
                    }
                }
                CloseLineSafely(softPhone, phoneLine);
            }
        }

        private void PlaceTestCall(
            ISoftPhone softPhone,
            IPhoneLine phoneLine,
            AccountModel target,
            SIPAccount clonedSip,
            string dialNumber,
            ObservableCollection<NumberModel> callResults,
            Action<Action> dispatch,
            CancellationTokenSource cts)
        {
            var callItem = new NumberModel(target, Math.Max(0, RingCallTimer), 0, dialNumber);
            IPhoneCall call = softPhone.CreateCallObject(phoneLine, dialNumber);
            callItem.CallID = call.CallID;
            _activeCalls[call.CallID] = call;

            if (callResults != null)
                dispatch(() => callResults.Add(callItem));

            call.CallStateChanged += (sender, e) =>
            {
                callItem._CallState = e.StatusCode;
                callItem._reason = e.Reason;
                callItem.CallStates.Add(e.StatusCode);
                callItem.CallReasons.Add(e.State.ToString());
                AppendLog(target, clonedSip, $"CALL:{dialNumber}", e.StatusCode, e.Reason);

                if (ShouldStopOnStatus(e.StatusCode))
                    SafeCancel(cts);
            };

            try
            {
                call.Start();
                WaitInterruptible(Math.Max(0, RingCallTimer), cts.Token);
            }
            finally
            {
                _activeCalls.TryRemove(call.CallID, out _);
                try { call.HangUp(); } catch { }
            }
        }

        private bool ShouldStopOnStatus(int statusCode)
        {
            if (statusCode < 400)
                return false;

            if (string.Equals(ErrorHandler, "Stop", StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.Equals(ErrorHandler, "Stop Without Accounts Errors", StringComparison.OrdinalIgnoreCase))
                return statusCode != 401 && statusCode != 403 && statusCode != 404 && statusCode != 407;

            return false;
        }

        private void CleanupActiveResources()
        {
            foreach (string key in _activeCalls.Keys.ToList())
            {
                if (_activeCalls.TryRemove(key, out IPhoneCall call))
                {
                    try { call.HangUp(); } catch { }
                }
            }

            List<Tuple<ISoftPhone, IPhoneLine>> snapshot;
            lock (_stateLock)
            {
                snapshot = _activeLines.ToList();
                _activeLines.Clear();
            }

            foreach (Tuple<ISoftPhone, IPhoneLine> entry in snapshot)
            {
                CloseLineSafely(entry.Item1, entry.Item2);
            }
        }

        private static SIPAccount CloneSipAccount(SIPAccount source, bool registerRequired)
        {
            return new SIPAccount
            {
                RegistrationRequired = registerRequired,
                DisplayName = source?.DisplayName ?? string.Empty,
                UserName = source?.UserName ?? string.Empty,
                RegisterName = source?.RegisterName ?? string.Empty,
                RegisterPassword = source?.RegisterPassword ?? string.Empty,
                DomainServerHost = source?.DomainServerHost ?? string.Empty,
                OutboundProxy = source?.OutboundProxy ?? string.Empty
            };
        }

        private static void WaitForRegistration(
            IPhoneLine phoneLine,
            Func<bool> isRegisteredSignal,
            int timeoutMs,
            CancellationToken token)
        {
            var stopwatch = Stopwatch.StartNew();
            while (stopwatch.ElapsedMilliseconds < timeoutMs && !token.IsCancellationRequested)
            {
                if (isRegisteredSignal() || phoneLine.RegistrationInfo.IsRegistered)
                    break;
                token.WaitHandle.WaitOne(50);
            }
        }

        private static void WaitInterruptible(int delayMs, CancellationToken token)
        {
            if (delayMs <= 0 || token.IsCancellationRequested)
                return;
            token.WaitHandle.WaitOne(delayMs);
        }

        private static void CloseLineSafely(ISoftPhone softPhone, IPhoneLine phoneLine)
        {
            try
            {
                if (softPhone != null && phoneLine != null)
                    softPhone.UnregisterPhoneLine(phoneLine);
            }
            catch { }

            try
            {
                softPhone?.Close();
            }
            catch { }
        }

        private static void SafeCancel(CancellationTokenSource cts)
        {
            try
            {
                cts?.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private static void AppendLog(AccountModel account, SIPAccount sip, string stage, int statusCode, string reason)
        {
            lock (LogLock)
            {
                Directory.CreateDirectory(LogDirectory);
                string line = $"{Export.FormatAccountLine(sip)}|{account.UserAgent}|{stage}|{statusCode}|{reason}\n";
                File.AppendAllText(Path.Combine(LogDirectory, $"ua_test_{statusCode}.txt"), line);
            }
        }
    }
}
