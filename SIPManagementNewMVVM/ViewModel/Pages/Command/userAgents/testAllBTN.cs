using System;
using System.Windows.Input;

namespace SIPManagementNewMVVM.ViewModel.Pages.Command.userAgents
{
    internal class testAllBTN : ICommand
    {
        private readonly userAgentsViewModel _viewModel;

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public testAllBTN(userAgentsViewModel viewModel)
        {
            _viewModel = viewModel;
        }

        public bool CanExecute(object parameter)
        {
            return _viewModel != null && !_viewModel.IsRunning;
        }

        public void Execute(object parameter)
        {
            _viewModel?.StartTest(resetTaken: true);
        }
    }
}
