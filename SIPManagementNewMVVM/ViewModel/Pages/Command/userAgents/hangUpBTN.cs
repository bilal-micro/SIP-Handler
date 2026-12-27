using System;
using System.Windows.Input;
using SIPManagementNewMVVM.Model.DataModel;

namespace SIPManagementNewMVVM.ViewModel.Pages.Command.userAgents
{
    internal class hangUpBTN : ICommand
    {
        private readonly userAgentsViewModel _viewModel;

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public hangUpBTN(userAgentsViewModel viewModel)
        {
            _viewModel = viewModel;
        }

        public bool CanExecute(object parameter)
        {
            return _viewModel != null;
        }

        public void Execute(object parameter)
        {
            NumberModel target = parameter as NumberModel ?? _viewModel?.SelectedCallModel;
            _viewModel?.HangUpCall(target);
        }
    }
}
