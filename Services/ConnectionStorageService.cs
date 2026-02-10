using RedisManager.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace RedisManager.Services
{
    public class ConnectionStorageService
    {
        private readonly string _storageFilePath;

        public ConnectionStorageService()
        {
            var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var appFolder = Path.Combine(appDataPath, "RedisManager");
            
            if (!Directory.Exists(appFolder))
            {
                Directory.CreateDirectory(appFolder);
            }

            _storageFilePath = Path.Combine(appFolder, "connections.json");
        }

        public async Task<List<RedisConnection>> LoadConnectionsAsync()
        {
            try
            {
                if (!File.Exists(_storageFilePath))
                {
                    return new List<RedisConnection>();
                }

                var json = await File.ReadAllTextAsync(_storageFilePath);
                var connections = JsonSerializer.Deserialize<List<RedisConnection>>(json);
                return connections ?? new List<RedisConnection>();
            }
            catch
            {
                return new List<RedisConnection>();
            }
        }

        public async Task SaveConnectionsAsync(IEnumerable<RedisConnection> connections)
        {
            try
            {
                var options = new JsonSerializerOptions
                {
                    WriteIndented = true
                };

                var json = JsonSerializer.Serialize(connections, options);
                await File.WriteAllTextAsync(_storageFilePath, json);
            }
            catch
            {
                // Handle errors silently for now
            }
        }
    }
}
