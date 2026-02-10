using RedisManager.Commands;
using RedisManager.Models;
using RedisManager.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace RedisManager.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private readonly Dictionary<string, RedisService> _redisServices = new();
        private readonly Dictionary<string, List<string>> _allKeyNames = new();
        private readonly ConnectionStorageService _storageService = new();
        private NotificationService? _notificationService;
        private RedisConnection? _selectedConnection;
        private RedisKeyItem? _selectedKey;
        private string _searchPattern = string.Empty;
        private string _keyValue = string.Empty;
        private string _keyType = string.Empty;
        private bool _isLoading;
        private bool _hasMoreKeys;
        private int _currentKeyCount;
        private int _totalKeyCount;
        private bool _isJsonFormatted = false;
        private bool _isLoadingKeys;
        private int _currentPage;
        private List<string> _currentFilteredNames = new();
        private CancellationTokenSource? _scanCts;
        private const int PageSize = 100;

        public ObservableCollection<RedisConnection> Connections { get; } = new();
        public ObservableCollection<RedisKeyItem> Keys { get; } = new();

        public RedisConnection? SelectedConnection
        {
            get => _selectedConnection;
            set
            {
                _selectedConnection = value;
                OnPropertyChanged();
                RestoreOrClearKeys();
            }
        }

        public RedisKeyItem? SelectedKey
        {
            get => _selectedKey;
            set
            {
                _selectedKey = value;
                OnPropertyChanged();
                _isJsonFormatted = false;
                _ = LoadKeyValueAsync();
            }
        }

        public string SearchPattern
        {
            get => _searchPattern;
            set
            {
                _searchPattern = value;
                OnPropertyChanged();
            }
        }

        public string KeyValue
        {
            get => _keyValue;
            set
            {
                _keyValue = value;
                OnPropertyChanged();
            }
        }

        public string KeyType
        {
            get => _keyType;
            set
            {
                _keyType = value;
                OnPropertyChanged();
            }
        }

        public bool IsLoading
        {
            get => _isLoading;
            set
            {
                _isLoading = value;
                OnPropertyChanged();
            }
        }

        public bool HasMoreKeys
        {
            get => _hasMoreKeys;
            set
            {
                _hasMoreKeys = value;
                OnPropertyChanged();
            }
        }

        public int CurrentKeyCount
        {
            get => _currentKeyCount;
            set
            {
                _currentKeyCount = value;
                OnPropertyChanged();
            }
        }

        public int TotalKeyCount
        {
            get => _totalKeyCount;
            set
            {
                _totalKeyCount = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// True while background SCAN is still streaming key names.
        /// </summary>
        public bool IsLoadingKeys
        {
            get => _isLoadingKeys;
            set
            {
                _isLoadingKeys = value;
                OnPropertyChanged();
            }
        }

        public bool IsJsonFormatted
        {
            get => _isJsonFormatted;
            set
            {
                _isJsonFormatted = value;
                OnPropertyChanged();
            }
        }

        public ICommand AddConnectionCommand { get; }
        public ICommand EditConnectionCommand { get; }
        public ICommand DeleteConnectionCommand { get; }
        public ICommand ConnectCommand { get; }
        public ICommand DisconnectCommand { get; }
        public ICommand RefreshKeysCommand { get; }
        public ICommand LoadMoreKeysCommand { get; }
        public ICommand DeleteKeyCommand { get; }
        public ICommand SaveKeyCommand { get; }
        public ICommand SearchKeysCommand { get; }
        public ICommand CopyKeyCommand { get; }
        public ICommand CopyValueCommand { get; }
        public ICommand FormatJsonCommand { get; }

        public MainViewModel()
        {
            AddConnectionCommand = new RelayCommand(_ => AddConnection());
            EditConnectionCommand = new RelayCommand(_ => EditConnection(), _ => SelectedConnection != null && !SelectedConnection.IsConnected);
            DeleteConnectionCommand = new RelayCommand(async _ => await DeleteConnectionAsync(), _ => SelectedConnection != null && !SelectedConnection.IsConnected);
            ConnectCommand = new RelayCommand(async _ => await ConnectAsync(), _ => SelectedConnection != null && !SelectedConnection.IsConnected);
            DisconnectCommand = new RelayCommand(async _ => await DisconnectAsync(), _ => SelectedConnection?.IsConnected ?? false);
            RefreshKeysCommand = new RelayCommand(async _ => await RefreshKeysAsync(), _ => SelectedConnection?.IsConnected ?? false);
            LoadMoreKeysCommand = new RelayCommand(async _ => await LoadMoreAsync(), _ => HasMoreKeys && !IsLoading);
            DeleteKeyCommand = new RelayCommand(async _ => await DeleteKeyAsync(), _ => SelectedKey != null);
            SaveKeyCommand = new RelayCommand(async _ => await SaveKeyAsync(), _ => SelectedKey != null);
            SearchKeysCommand = new RelayCommand(async _ => await SearchAndDisplayAsync(), _ => SelectedConnection?.IsConnected ?? false);
            CopyKeyCommand = new RelayCommand(_ => CopyKey(), _ => SelectedKey != null);
            CopyValueCommand = new RelayCommand(_ => CopyValue(), _ => SelectedKey != null && !string.IsNullOrEmpty(KeyValue));
            FormatJsonCommand = new RelayCommand(_ => FormatJson(), _ => !string.IsNullOrEmpty(KeyValue));

            // Load saved connections
            _ = LoadSavedConnectionsAsync();
        }

        private async Task LoadSavedConnectionsAsync()
        {
            IsLoading = true;
            try
            {
                var savedConnections = await _storageService.LoadConnectionsAsync();
                foreach (var connection in savedConnections)
                {
                    Connections.Add(connection);
                }
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task SaveConnectionsAsync()
        {
            await _storageService.SaveConnectionsAsync(Connections);
        }

        private void AddConnection()
        {
            var dialog = new Views.ConnectionDialog();
            if (dialog.ShowDialog() == true)
            {
                var connection = new RedisConnection
                {
                    Name = dialog.ConnectionName,
                    ConnectionString = dialog.ConnectionString
                };
                Connections.Add(connection);
                _ = SaveConnectionsAsync();
            }
        }

        private void EditConnection()
        {
            if (SelectedConnection == null)
                return;

            var dialog = new Views.ConnectionDialog(SelectedConnection.Name, SelectedConnection.ConnectionString);
            if (dialog.ShowDialog() == true)
            {
                SelectedConnection.Name = dialog.ConnectionName;
                SelectedConnection.ConnectionString = dialog.ConnectionString;
                _ = SaveConnectionsAsync();
            }
        }

        private async Task DeleteConnectionAsync()
        {
            if (SelectedConnection == null)
                return;

            var result = MessageBox.Show(
                $"Are you sure you want to delete connection '{SelectedConnection.Name}'?",
                "Confirm Delete",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                Connections.Remove(SelectedConnection);
                await SaveConnectionsAsync();
            }
        }

        private async Task ConnectAsync()
        {
            if (SelectedConnection == null)
                return;

            IsLoading = true;
            try
            {
                var service = new RedisService();
                var connected = await service.ConnectAsync(SelectedConnection.ConnectionString);

                if (connected)
                {
                    _redisServices[SelectedConnection.Name] = service;
                    SelectedConnection.IsConnected = true;

                    // Start streaming key names in background
                    await StartKeyLoadAsync(SelectedConnection.Name, service);

                    _notificationService?.ShowSuccess($"Connected to {SelectedConnection.Name}");
                }
                else
                {
                    MessageBox.Show($"Failed to connect to {SelectedConnection.Name}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            finally
            {
                IsLoading = false;
            }
        }

        /// <summary>
        /// Streams key names from Redis in batches. Shows the first page immediately,
        /// then continues loading the rest in the background. The user can browse
        /// and search while keys are still being loaded.
        /// </summary>
        private async Task StartKeyLoadAsync(string connectionName, RedisService service)
        {
            // Cancel any existing scan
            _scanCts?.Cancel();
            _scanCts = new CancellationTokenSource();
            var ct = _scanCts.Token;

            var allNames = new List<string>();
            _allKeyNames[connectionName] = allNames;
            TotalKeyCount = 0;
            IsLoadingKeys = true;
            var firstPageDisplayed = false;

            try
            {
                await foreach (var batch in service.StreamAllKeyNamesAsync(5000, ct))
                {
                    allNames.AddRange(batch);
                    TotalKeyCount = allNames.Count;

                    // Show first page as soon as we have enough keys
                    if (!firstPageDisplayed)
                    {
                        _currentFilteredNames = allNames.ToList();
                        await DisplayPageAsync(_currentFilteredNames, 0);
                        firstPageDisplayed = true;
                    }
                }

                if (!firstPageDisplayed)
                {
                    // No keys at all
                    _currentFilteredNames = new List<string>();
                    Keys.Clear();
                    CurrentKeyCount = 0;
                    HasMoreKeys = false;
                }

                _notificationService?.ShowSuccess($"Loaded {allNames.Count:N0} keys");
            }
            catch (OperationCanceledException)
            {
                // Scan was cancelled (disconnect/refresh) — normal
            }
            finally
            {
                IsLoadingKeys = false;
            }
        }

        private async Task DisconnectAsync()
        {
            if (SelectedConnection == null)
                return;

            // Cancel background scan
            _scanCts?.Cancel();

            if (_redisServices.TryGetValue(SelectedConnection.Name, out var service))
            {
                await service.DisconnectAsync();
                _redisServices.Remove(SelectedConnection.Name);
                _allKeyNames.Remove(SelectedConnection.Name);
                SelectedConnection.IsConnected = false;
                Keys.Clear();
                KeyValue = string.Empty;
                KeyType = string.Empty;
                CurrentKeyCount = 0;
                TotalKeyCount = 0;
                HasMoreKeys = false;
            }
        }

        private void RestoreOrClearKeys()
        {
            Keys.Clear();
            KeyValue = string.Empty;
            KeyType = string.Empty;

            if (SelectedConnection == null || !SelectedConnection.IsConnected)
            {
                CurrentKeyCount = 0;
                TotalKeyCount = 0;
                HasMoreKeys = false;
                return;
            }

            if (_allKeyNames.TryGetValue(SelectedConnection.Name, out var keyNames))
            {
                TotalKeyCount = keyNames.Count;
                _ = SearchAndDisplayAsync();
            }
            else
            {
                CurrentKeyCount = 0;
                TotalKeyCount = 0;
                HasMoreKeys = false;
            }
        }

        private async Task RefreshKeysAsync()
        {
            if (SelectedConnection == null || !SelectedConnection.IsConnected)
                return;

            if (!_redisServices.TryGetValue(SelectedConnection.Name, out var service))
                return;

            SearchPattern = string.Empty;
            await StartKeyLoadAsync(SelectedConnection.Name, service);
        }

        private async Task SearchAndDisplayAsync()
        {
            if (SelectedConnection == null || !SelectedConnection.IsConnected)
                return;

            if (!_allKeyNames.TryGetValue(SelectedConnection.Name, out var keyNames))
                return;

            var searchText = SearchPattern?.Trim() ?? string.Empty;

            _currentFilteredNames = string.IsNullOrEmpty(searchText)
                ? keyNames.ToList()
                : keyNames.Where(k => k.Contains(searchText, StringComparison.OrdinalIgnoreCase)).ToList();

            await DisplayPageAsync(_currentFilteredNames, 0);
        }

        private async Task LoadMoreAsync()
        {
            if (_currentFilteredNames.Count == 0)
                return;

            await DisplayPageAsync(_currentFilteredNames, _currentPage);
        }

        private async Task DisplayPageAsync(List<string> keyNames, int page)
        {
            if (SelectedConnection == null || !_redisServices.TryGetValue(SelectedConnection.Name, out var service))
                return;

            IsLoading = true;
            try
            {
                var isReset = page == 0;
                if (isReset)
                {
                    Keys.Clear();
                    _currentPage = 0;
                }

                var skip = page * PageSize;
                var pageNames = keyNames.Skip(skip).Take(PageSize).ToList();

                if (pageNames.Count > 0)
                {
                    var metadata = await service.GetMetadataForKeysAsync(pageNames);

                    foreach (var (key, type, ttl) in metadata)
                    {
                        Keys.Add(new RedisKeyItem
                        {
                            Key = key,
                            Type = type,
                            TTL = ttl
                        });
                    }

                    _currentPage++;
                }

                CurrentKeyCount = Keys.Count;
                HasMoreKeys = skip + pageNames.Count < keyNames.Count;
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task DeleteKeyAsync()
        {
            if (SelectedKey == null || SelectedConnection == null || !SelectedConnection.IsConnected)
                return;

            if (!_redisServices.TryGetValue(SelectedConnection.Name, out var service))
                return;

            var result = MessageBox.Show(
                $"Are you sure you want to delete key '{SelectedKey.Key}'?",
                "Confirm Delete",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                var deleted = await service.DeleteKeyAsync(SelectedKey.Key);
                if (deleted)
                {
                    var keyName = SelectedKey.Key;

                    if (_allKeyNames.TryGetValue(SelectedConnection.Name, out var allNames))
                    {
                        allNames.Remove(keyName);
                        TotalKeyCount = allNames.Count;
                    }
                    _currentFilteredNames.Remove(keyName);

                    Keys.Remove(SelectedKey);
                    CurrentKeyCount = Keys.Count;
                    KeyValue = string.Empty;
                    KeyType = string.Empty;

                    _notificationService?.ShowSuccess($"Key '{keyName}' deleted successfully");
                }
                else
                {
                    MessageBox.Show("Failed to delete key", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async Task SaveKeyAsync()
        {
            if (SelectedKey == null || SelectedConnection == null || !SelectedConnection.IsConnected)
                return;

            if (!_redisServices.TryGetValue(SelectedConnection.Name, out var service))
                return;

            IsLoading = true;
            try
            {
                bool success = false;

                switch (KeyType)
                {
                    case "String":
                        success = await service.SetStringValueAsync(SelectedKey.Key, KeyValue);
                        break;
                    default:
                        MessageBox.Show("Editing this type is not yet fully implemented", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                }

                if (success)
                {
                    _notificationService?.ShowSuccess($"Key '{SelectedKey.Key}' saved successfully");
                }
                else
                {
                    MessageBox.Show("Failed to save key", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void CopyKey()
        {
            if (SelectedKey == null)
                return;

            try
            {
                Clipboard.SetText(SelectedKey.Key);
                _notificationService?.ShowSuccess("Key copied to clipboard");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to copy key: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CopyValue()
        {
            if (string.IsNullOrEmpty(KeyValue))
                return;

            try
            {
                Clipboard.SetText(KeyValue);
                _notificationService?.ShowSuccess("Value copied to clipboard");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to copy value: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task LoadKeyValueAsync()
        {
            if (SelectedKey == null || SelectedConnection == null || !SelectedConnection.IsConnected)
                return;

            if (!_redisServices.TryGetValue(SelectedConnection.Name, out var service))
                return;

            IsLoading = true;
            try
            {
                var (type, value) = await service.GetKeyValueAsync(SelectedKey.Key);
                KeyType = type;
                KeyValue = service.FormatValue(value, type);

                // Try to auto-format JSON if it looks like JSON
                if (KeyType == "String" && IsLikelyJson(KeyValue))
                {
                    TryFormatJsonInternal();
                }
            }
            finally
            {
                IsLoading = false;
            }
        }

        private bool IsLikelyJson(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var trimmed = value.Trim();
            return (trimmed.StartsWith("{") && trimmed.EndsWith("}")) ||
                   (trimmed.StartsWith("[") && trimmed.EndsWith("]"));
        }

        private void FormatJson()
        {
            if (string.IsNullOrWhiteSpace(KeyValue))
                return;

            if (IsJsonFormatted)
            {
                // Minify JSON
                TryMinifyJson();
            }
            else
            {
                // Prettify JSON
                TryFormatJsonInternal();
            }
        }

        private void TryFormatJsonInternal()
        {
            try
            {
                var jsonDocument = JsonDocument.Parse(KeyValue);
                var options = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                };
                KeyValue = JsonSerializer.Serialize(jsonDocument, options);
                IsJsonFormatted = true;
            }
            catch
            {
                // If parsing fails, try to parse as a JSON string (might be escaped)
                try
                {
                    var unescaped = JsonSerializer.Deserialize<string>(KeyValue);
                    if (unescaped != null)
                    {
                        var jsonDocument = JsonDocument.Parse(unescaped);
                        var options = new JsonSerializerOptions
                        {
                            WriteIndented = true,
                            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                        };
                        KeyValue = JsonSerializer.Serialize(jsonDocument, options);
                        IsJsonFormatted = true;
                    }
                }
                catch
                {
                    MessageBox.Show("Unable to format as JSON. The value may not be valid JSON.", 
                        "Format Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void TryMinifyJson()
        {
            try
            {
                var jsonDocument = JsonDocument.Parse(KeyValue);
                KeyValue = JsonSerializer.Serialize(jsonDocument);
                IsJsonFormatted = false;
            }
            catch
            {
                MessageBox.Show("Unable to minify JSON. The value may not be valid JSON.", 
                    "Format Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        public void SetNotificationService(NotificationService notificationService)
        {
            _notificationService = notificationService;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
