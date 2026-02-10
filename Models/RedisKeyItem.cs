using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace RedisManager.Models
{
    public class RedisKeyItem : INotifyPropertyChanged
    {
        private string _key = string.Empty;
        private string _type = string.Empty;
        private string _value = string.Empty;
        private long _ttl;

        public string Key
        {
            get => _key;
            set
            {
                _key = value;
                OnPropertyChanged();
            }
        }

        public string Type
        {
            get => _type;
            set
            {
                _type = value;
                OnPropertyChanged();
            }
        }

        public string Value
        {
            get => _value;
            set
            {
                _value = value;
                OnPropertyChanged();
            }
        }

        public long TTL
        {
            get => _ttl;
            set
            {
                _ttl = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
