using System.Windows;
using System.Windows.Controls;

namespace RedisManager.Views
{
    public partial class ConnectionDialog : Window
    {
        public string ConnectionName { get; set; } = string.Empty;
        public string ConnectionString { get; set; } = "localhost:6379";
        public string Password { get; private set; } = string.Empty;
        public bool IsEditMode { get; set; }

        public ConnectionDialog()
        {
            InitializeComponent();
            DataContext = this;
        }

        public ConnectionDialog(string name, string connectionString) : this()
        {
            ConnectionName = name;
            ConnectionString = connectionString;
            IsEditMode = true;
            Title = "Edit Redis Connection";
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(ConnectionName) || string.IsNullOrWhiteSpace(ConnectionString))
            {
                MessageBox.Show("Please fill in all required fields", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Get password from PasswordBox
            var passwordBox = this.FindName("PasswordBox") as PasswordBox;
            if (passwordBox != null)
            {
                Password = passwordBox.Password;
            }

            // Append password to connection string if provided
            if (!string.IsNullOrWhiteSpace(Password))
            {
                if (ConnectionString.Contains(",password=") || ConnectionString.Contains("password="))
                {
                    // Password already in connection string, user should edit it there
                    MessageBox.Show("Connection string already contains a password. Please remove the password field or the password parameter from the connection string.", 
                        "Validation Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                ConnectionString = $"{ConnectionString},password={Password}";
            }

            DialogResult = true;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
