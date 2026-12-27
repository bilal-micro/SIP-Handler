using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Ozeki.VoIP;
using SIPManagementNewMVVM.Model.DataModel;
using SIPManagementNewMVVM.Model.OzekiModels;
using SIPManagementNewMVVM.ViewModel.Pages.Command.userAgents;

namespace SIPManagementNewMVVM.ViewModel.Pages
{
    internal class userAgentsViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private readonly UserAgentTester _tester = new UserAgentTester();

        private NumberModel _numberModel;
        public NumberModel NumberModel
        {
            get { return _numberModel; }
            set
            {
                if (value == null || ReferenceEquals(_numberModel, value))
                    return;
                _numberModel = value;
                RaisePropertyChangedEvent();
            }
        }

        private string _userAgentText = string.Empty;
        public string UserAgentText
        {
            get { return _userAgentText; }
            set
            {
                if (value == null || _userAgentText == value)
                    return;
                _userAgentText = value;
                RaisePropertyChangedEvent();
            }
        }

        private int _threadNumber = 2;
        public int ThreadNumber
        {
            get { return _threadNumber; }
            set
            {
                if (_threadNumber == value)
                    return;
                _threadNumber = value;
                RaisePropertyChangedEvent();
            }
        }

        private int _registTimer = 1000;
        public int RegistTimer
        {
            get { return _registTimer; }
            set
            {
                if (_registTimer == value)
                    return;
                _registTimer = value;
                RaisePropertyChangedEvent();
            }
        }

        private string _numberToCall = string.Empty;
        public string NumberToCall
        {
            get { return _numberToCall; }
            set
            {
                if (value == null || _numberToCall == value)
                    return;
                _numberToCall = value;
                RaisePropertyChangedEvent();
            }
        }

        private int _ringCall = 1000;
        public int RingCall
        {
            get { return _ringCall; }
            set
            {
                if (_ringCall == value)
                    return;
                _ringCall = value;
                RaisePropertyChangedEvent();
            }
        }

        private string _transportType = "TCP";
        public string TransportType
        {
            get { return _transportType; }
            set
            {
                if (string.IsNullOrWhiteSpace(value) || _transportType == value)
                    return;
                _transportType = value;
                RaisePropertyChangedEvent();
            }
        }

        private bool _registerRequire = true;
        public bool RegisterRequire
        {
            get { return _registerRequire; }
            set
            {
                if (_registerRequire == value)
                    return;
                _registerRequire = value;
                RaisePropertyChangedEvent();
            }
        }

        private string _errorHandler = "Continue";
        public string ErrorHandler
        {
            get { return _errorHandler; }
            set
            {
                if (string.IsNullOrWhiteSpace(value) || _errorHandler == value)
                    return;
                _errorHandler = value;
                RaisePropertyChangedEvent();
            }
        }

        private ObservableCollection<AccountModel> _userAgentResults = new ObservableCollection<AccountModel>();
        public ObservableCollection<AccountModel> UserAgentResults
        {
            get { return _userAgentResults; }
            set
            {
                if (value == null || ReferenceEquals(_userAgentResults, value))
                    return;
                _userAgentResults = value;
                RaisePropertyChangedEvent();
            }
        }

        private ObservableCollection<NumberModel> _callResults = new ObservableCollection<NumberModel>();
        public ObservableCollection<NumberModel> CallResults
        {
            get { return _callResults; }
            set
            {
                if (value == null || ReferenceEquals(_callResults, value))
                    return;
                _callResults = value;
                RaisePropertyChangedEvent();
            }
        }

        private NumberModel _selectedCallModel;
        public NumberModel SelectedCallModel
        {
            get { return _selectedCallModel; }
            set
            {
                if (ReferenceEquals(_selectedCallModel, value))
                    return;
                _selectedCallModel = value;
                RaisePropertyChangedEvent();
            }
        }

        private bool _isRunning;
        public bool IsRunning
        {
            get { return _isRunning; }
            private set
            {
                if (_isRunning == value)
                    return;
                _isRunning = value;
                RaisePropertyChangedEvent();
                RunOnUi(CommandManager.InvalidateRequerySuggested);
            }
        }

        public insertUseragentTextBTN InsertUseragentTextBTN { get; }
        public testAllBTN TestAllBTN { get; }
        public resumeBTN ResumeBTN { get; }
        public stopBTN StopBTN { get; }
        public hangUpBTN HangUpBTN { get; }

        public userAgentsViewModel()
        {
            _numberModel = new NumberModel();
            LoadDefaultAccountIfPresent();

            InsertUseragentTextBTN = new insertUseragentTextBTN(this);
            TestAllBTN = new testAllBTN(this);
            ResumeBTN = new resumeBTN(this);
            StopBTN = new stopBTN(this);
            HangUpBTN = new hangUpBTN(this);
        }

        public void LoadUserAgentsFromText(string rawText)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var parsed = new List<AccountModel>();
            SIPAccount template = _numberModel.AccountModel.SIPAccount;

            if (!string.IsNullOrWhiteSpace(rawText))
            {
                string[] lines = rawText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string rawLine in lines)
                {
                    string agent = rawLine.Trim();
                    if (agent.Length == 0 || !seen.Add(agent))
                        continue;

                    parsed.Add(new AccountModel
                    {
                        UserAgent = agent,
                        RegisterRequier = RegisterRequire,
                        TransportType = TransportType,
                        SIPAccount = CopySipAccount(template)
                    });
                }
            }

            RunOnUi(() =>
            {
                UserAgentResults.Clear();
                foreach (AccountModel item in parsed)
                {
                    UserAgentResults.Add(item);
                }
            });
        }

        public void StartTest(bool resetTaken)
        {
            if (IsRunning)
                return;

            SIPAccount sip = _numberModel.AccountModel.SIPAccount;
            if (string.IsNullOrWhiteSpace(sip.DomainServerHost))
            {
                MessageBox.Show("Enter SIP Domain before starting the test.");
                return;
            }

            if (resetTaken || UserAgentResults.Count == 0)
            {
                LoadUserAgentsFromText(UserAgentText);
            }

            if (UserAgentResults.Count == 0)
            {
                MessageBox.Show("Insert or enter at least one User-Agent string first.");
                return;
            }

            SyncTemplateToTargets(sip);

            _tester.ThreadNumber = Math.Max(1, ThreadNumber);
            _tester.RegistTimer = Math.Max(0, RegistTimer);
            _tester.RingCallTimer = Math.Max(0, RingCall);
            _tester.NumberToCall = NumberToCall ?? string.Empty;
            _tester.TransportType = TransportType;
            _tester.RegisterRequire = RegisterRequire;
            _tester.ErrorHandler = ErrorHandler;

            IsRunning = true;
            bool started = _tester.Start(
                UserAgentResults.ToList(),
                CallResults,
                resetTaken,
                RunOnUi,
                () => RunOnUi(() => IsRunning = false));

            if (!started)
                IsRunning = false;
        }

        public void StopTest()
        {
            _tester.Stop();
            IsRunning = false;
        }

        public void HangUpCall(NumberModel target)
        {
            if (target == null)
                return;

            if (_tester.HangUp(target.CallID))
                target._reason = "HangUp requested";
        }

        private void SyncTemplateToTargets(SIPAccount template)
        {
            foreach (AccountModel item in UserAgentResults)
            {
                item.SIPAccount = CopySipAccount(template);
                item.RegisterRequier = RegisterRequire;
                item.TransportType = TransportType;
            }
        }

        private void LoadDefaultAccountIfPresent()
        {
            try
            {
                if (!File.Exists("./account.txt"))
                    return;

                string[] parts = File.ReadAllText("./account.txt").Split('|');
                if (parts.Length < 6)
                    return;

                SIPAccount sip = _numberModel.AccountModel.SIPAccount;
                sip.DomainServerHost = parts[0].Trim();
                sip.DisplayName = parts[1].Trim();
                sip.RegisterName = parts[2].Trim();
                sip.UserName = parts[3].Trim();
                sip.RegisterPassword = parts[4];
                sip.OutboundProxy = parts[5].Trim();
            }
            catch
            {
            }
        }

        private static SIPAccount CopySipAccount(SIPAccount source)
        {
            return new SIPAccount
            {
                DisplayName = source?.DisplayName ?? string.Empty,
                UserName = source?.UserName ?? string.Empty,
                RegisterName = source?.RegisterName ?? string.Empty,
                RegisterPassword = source?.RegisterPassword ?? string.Empty,
                DomainServerHost = source?.DomainServerHost ?? string.Empty,
                OutboundProxy = source?.OutboundProxy ?? string.Empty
            };
        }

        private static void RunOnUi(Action action)
        {
            if (action == null)
                return;

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
                action();
            else
                dispatcher.Invoke(action);
        }

        protected void RaisePropertyChangedEvent([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
