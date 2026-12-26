using System.ComponentModel;
using System.Runtime.CompilerServices;
using SIPManagementNewMVVM.Model.DataModel;

namespace SIPManagementNewMVVM.ViewModel.Pages
{
    internal class userAgentsViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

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

        public userAgentsViewModel()
        {
            _numberModel = new NumberModel();
        }

        protected void RaisePropertyChangedEvent([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
