using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using RedisManager.ViewModels;
using RedisManager.Models;
using RedisManager.Services;

namespace RedisManager
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private MainViewModel ViewModel => (MainViewModel)DataContext;

        public MainWindow()
        {
            InitializeComponent();
            var viewModel = new MainViewModel();
            DataContext = viewModel;
            
            // Initialize notification service after InitializeComponent
            var notificationPanel = this.FindName("NotificationPanel") as Panel;
            if (notificationPanel != null)
            {
                NotificationService.Instance.Initialize(notificationPanel);
                viewModel.SetNotificationService(NotificationService.Instance);
            }
        }

        private void ConnectionListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            // Check if a connection is selected
            if (ViewModel.SelectedConnection == null)
                return;

            // Toggle connection state
            if (ViewModel.SelectedConnection.IsConnected)
            {
                // Disconnect
                if (ViewModel.DisconnectCommand.CanExecute(null))
                {
                    ViewModel.DisconnectCommand.Execute(null);
                }
            }
            else
            {
                // Connect
                if (ViewModel.ConnectCommand.CanExecute(null))
                {
                    ViewModel.ConnectCommand.Execute(null);
                }
            }
        }

        private void SearchTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (ViewModel.SearchKeysCommand.CanExecute(null))
                {
                    ViewModel.SearchKeysCommand.Execute(null);
                }
                e.Handled = true;
            }
        }
    }
}