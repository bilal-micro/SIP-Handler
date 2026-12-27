using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;

namespace SIPManagementNewMVVM.ViewModel.Pages.Command.userAgents
{
    internal class insertUseragentTextBTN : ICommand
    {
        private readonly userAgentsViewModel _viewModel;

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public insertUseragentTextBTN(userAgentsViewModel viewModel)
        {
            _viewModel = viewModel;
        }

        public bool CanExecute(object parameter)
        {
            return _viewModel != null;
        }

        public void Execute(object parameter)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*"
            };

            if (dialog.ShowDialog() != true)
                return;

            try
            {
                string rawText = File.ReadAllText(dialog.FileName, Encoding.UTF8);
                _viewModel.UserAgentText = rawText;
                _viewModel.LoadUserAgentsFromText(rawText);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to read User-Agent file: {ex.Message}");
            }
        }
    }
}
