using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace RedisManager.Services
{
    public class RedisService
    {
        private ConnectionMultiplexer? _connection;
        private IDatabase? _database;

        // Cursor-based state per pattern for efficient pagination
        private readonly Dictionary<string, ScanState> _scanStates = new();

        public bool IsConnected => _connection?.IsConnected ?? false;

        public async Task<bool> ConnectAsync(string connectionString)
        {
            try
            {
                if (_connection != null && _connection.IsConnected)
                {
                    await _connection.CloseAsync();
                    _connection.Dispose();
                }

                var options = ConfigurationOptions.Parse(connectionString);
                options.ConnectTimeout = 5000;
                options.SyncTimeout = 5000;
                options.AsyncTimeout = 5000;

                _connection = await ConnectionMultiplexer.ConnectAsync(options);
                _database = _connection.GetDatabase();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public async Task DisconnectAsync()
        {
            if (_connection != null)
            {
                _scanStates.Clear();
                await _connection.CloseAsync();
                _connection.Dispose();
                _connection = null;
                _database = null;
            }
        }

        public async Task<List<string>> GetKeysAsync(string pattern = "*")
        {
            if (_connection == null || _database == null)
                return new List<string>();

            var keys = new List<string>();
            var endpoints = _connection.GetEndPoints();

            foreach (var endpoint in endpoints)
            {
                var server = _connection.GetServer(endpoint);
                await foreach (var key in server.KeysAsync(pattern: pattern, pageSize: 250))
                {
                    keys.Add(key.ToString());
                }
            }

            return keys;
        }

        /// <summary>
        /// Loads keys with cursor-based pagination. Uses SCAN internally and only
        /// reads as many keys from Redis as needed to fill the requested page.
        /// </summary>
        public async Task<List<(string key, string type, long ttl)>> GetKeysWithMetadataAsync(string pattern = "*", int skip = 0, int take = 100)
        {
            if (_connection == null || _database == null)
                return new List<(string, string, long)>();

            var isReset = skip == 0;

            // On reset, clear stored cursor state for this pattern
            if (isReset)
            {
                _scanStates.Remove(pattern);
            }

            var endpoints = _connection.GetEndPoints();
            if (endpoints.Length == 0)
                return new List<(string, string, long)>();

            var server = _connection.GetServer(endpoints[0]);

            // Collect keys using cursor-based SCAN
            var collectedKeys = await CollectKeysAsync(server, pattern, take, isReset);

            if (collectedKeys.Count == 0)
                return new List<(string, string, long)>();

            // Batch TYPE + TTL for the collected keys
            var results = await BatchGetMetadataAsync(collectedKeys);

            return results;
        }

        /// <summary>
        /// Searches for keys matching a pattern using Redis SCAN.
        /// This is separate from the paginated "*" loader — it does a targeted
        /// search and returns up to 'take' matches.
        /// </summary>
        public async Task<List<(string key, string type, long ttl)>> SearchKeysAsync(string pattern, int take = 100)
        {
            if (_connection == null || _database == null || string.IsNullOrWhiteSpace(pattern))
                return new List<(string, string, long)>();

            var endpoints = _connection.GetEndPoints();
            if (endpoints.Length == 0)
                return new List<(string, string, long)>();

            var server = _connection.GetServer(endpoints[0]);
            var keys = new List<string>(take);

            await foreach (var key in server.KeysAsync(pattern: pattern, pageSize: 250))
            {
                keys.Add(key.ToString());
                if (keys.Count >= take)
                    break;
            }

            if (keys.Count == 0)
                return new List<(string, string, long)>();

            return await BatchGetMetadataAsync(keys);
        }

        /// <summary>
        /// Uses Redis SCAN to collect up to 'count' keys, resuming from a saved
        /// cursor position when loading more pages. Stops as soon as enough keys
        /// are collected instead of scanning the entire keyspace.
        /// </summary>
        private async Task<List<string>> CollectKeysAsync(IServer server, string pattern, int count, bool isReset)
        {
            var keys = new List<string>(count);

            // Get or create scan state for this pattern
            if (!_scanStates.TryGetValue(pattern, out var state) || isReset)
            {
                state = new ScanState();
                _scanStates[pattern] = state;
            }

            // If previous scan completed, no more keys
            if (state.IsCompleted)
                return keys;

            await foreach (var key in server.KeysAsync(
                pattern: pattern,
                pageSize: 250,
                cursor: state.Cursor))
            {
                keys.Add(key.ToString());

                if (keys.Count >= count)
                    break;
            }

            // If we got fewer keys than requested, scan is complete
            if (keys.Count < count)
            {
                state.IsCompleted = true;
            }

            return keys;
        }

        /// <summary>
        /// Pipelines TYPE and TTL commands for a batch of keys in a single
        /// round-trip to Redis.
        /// </summary>
        private async Task<List<(string key, string type, long ttl)>> BatchGetMetadataAsync(List<string> keys)
        {
            if (_database == null)
                return new List<(string, string, long)>();

            var results = new List<(string key, string type, long ttl)>(keys.Count);
            var batch = _database.CreateBatch();
            var tasks = new List<(string key, Task<RedisType> typeTask, Task<TimeSpan?> ttlTask)>(keys.Count);

            foreach (var key in keys)
            {
                var typeTask = batch.KeyTypeAsync(key);
                var ttlTask = batch.KeyTimeToLiveAsync(key);
                tasks.Add((key, typeTask, ttlTask));
            }

            batch.Execute();

            // Await all in one go
            await Task.WhenAll(
                tasks.Select(t => t.typeTask).Cast<Task>()
                    .Concat(tasks.Select(t => t.ttlTask).Cast<Task>()));

            foreach (var (key, typeTask, ttlTask) in tasks)
            {
                try
                {
                    var type = typeTask.Result;
                    var ttl = ttlTask.Result;

                    var typeString = type switch
                    {
                        RedisType.String => "String",
                        RedisType.List => "List",
                        RedisType.Set => "Set",
                        RedisType.SortedSet => "SortedSet",
                        RedisType.Hash => "Hash",
                        _ => "None"
                    };

                    var ttlSeconds = ttl.HasValue ? (long)ttl.Value.TotalSeconds : -1;
                    results.Add((key, typeString, ttlSeconds));
                }
                catch
                {
                    results.Add((key, "Unknown", -2));
                }
            }

            return results;
        }

        public async Task<(string type, object? value)> GetKeyValueAsync(string key)
        {
            if (_database == null)
                return ("None", null);

            var type = await _database.KeyTypeAsync(key);

            return type switch
            {
                RedisType.String => ("String", await _database.StringGetAsync(key)),
                RedisType.List => ("List", await GetListValuesAsync(key)),
                RedisType.Set => ("Set", await GetSetValuesAsync(key)),
                RedisType.SortedSet => ("SortedSet", await GetSortedSetValuesAsync(key)),
                RedisType.Hash => ("Hash", await GetHashValuesAsync(key)),
                _ => ("None", null)
            };
        }

        private async Task<List<string>> GetListValuesAsync(string key)
        {
            if (_database == null)
                return new List<string>();

            var values = await _database.ListRangeAsync(key);
            return values.Select(v => v.ToString()).ToList();
        }

        private async Task<List<string>> GetSetValuesAsync(string key)
        {
            if (_database == null)
                return new List<string>();

            var values = await _database.SetMembersAsync(key);
            return values.Select(v => v.ToString()).ToList();
        }

        private async Task<List<(string member, double score)>> GetSortedSetValuesAsync(string key)
        {
            if (_database == null)
                return new List<(string, double)>();

            var values = await _database.SortedSetRangeByRankWithScoresAsync(key);
            return values.Select(v => (v.Element.ToString(), v.Score)).ToList();
        }

        private async Task<Dictionary<string, string>> GetHashValuesAsync(string key)
        {
            if (_database == null)
                return new Dictionary<string, string>();

            var values = await _database.HashGetAllAsync(key);
            return values.ToDictionary(
                v => v.Name.ToString(),
                v => v.Value.ToString()
            );
        }

        public async Task<long> GetTTLAsync(string key)
        {
            if (_database == null)
                return -2;

            var ttl = await _database.KeyTimeToLiveAsync(key);
            return ttl.HasValue ? (long)ttl.Value.TotalSeconds : -1;
        }

        public async Task<bool> DeleteKeyAsync(string key)
        {
            if (_database == null)
                return false;

            return await _database.KeyDeleteAsync(key);
        }

        public async Task<bool> SetStringValueAsync(string key, string value)
        {
            if (_database == null)
                return false;

            return await _database.StringSetAsync(key, value);
        }

        public async Task<bool> SetListValueAsync(string key, List<string> values)
        {
            if (_database == null || values.Count == 0)
                return false;

            await _database.KeyDeleteAsync(key);
            var redisValues = values.Select(v => (RedisValue)v).ToArray();
            await _database.ListRightPushAsync(key, redisValues);
            return true;
        }

        public async Task<bool> SetSetValueAsync(string key, List<string> values)
        {
            if (_database == null || values.Count == 0)
                return false;

            await _database.KeyDeleteAsync(key);
            var redisValues = values.Select(v => (RedisValue)v).ToArray();
            await _database.SetAddAsync(key, redisValues);
            return true;
        }

        public async Task<bool> SetHashValueAsync(string key, Dictionary<string, string> values)
        {
            if (_database == null || values.Count == 0)
                return false;

            await _database.KeyDeleteAsync(key);
            var entries = values.Select(kvp => new HashEntry(kvp.Key, kvp.Value)).ToArray();
            await _database.HashSetAsync(key, entries);
            return true;
        }

        public async Task<bool> SetSortedSetValueAsync(string key, List<(string member, double score)> values)
        {
            if (_database == null || values.Count == 0)
                return false;

            await _database.KeyDeleteAsync(key);
            var entries = values.Select(v => new SortedSetEntry(v.member, v.score)).ToArray();
            await _database.SortedSetAddAsync(key, entries);
            return true;
        }

        public async Task<bool> SetTTLAsync(string key, TimeSpan? expiry)
        {
            if (_database == null)
                return false;

            return await _database.KeyExpireAsync(key, expiry);
        }

        public string FormatValue(object? value, string type)
        {
            if (value == null)
                return string.Empty;

            return type switch
            {
                "String" => value.ToString() ?? string.Empty,
                "List" => JsonSerializer.Serialize(value),
                "Set" => JsonSerializer.Serialize(value),
                "SortedSet" => JsonSerializer.Serialize(value),
                "Hash" => JsonSerializer.Serialize(value),
                _ => string.Empty
            };
        }

        /// <summary>
        /// Streams ALL key names from Redis in batches. Each batch yields a chunk
        /// of key names so the caller can start displaying results immediately
        /// while the scan continues in the background.
        /// </summary>
        public async IAsyncEnumerable<List<string>> StreamAllKeyNamesAsync(int batchSize = 5000, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (_connection == null || _database == null)
                yield break;

            var endpoints = _connection.GetEndPoints();
            if (endpoints.Length == 0)
                yield break;

            var server = _connection.GetServer(endpoints[0]);
            var batch = new List<string>(batchSize);

            await foreach (var key in server.KeysAsync(pattern: "*", pageSize: 1000).WithCancellation(cancellationToken))
            {
                batch.Add(key.ToString());

                if (batch.Count >= batchSize)
                {
                    yield return batch;
                    batch = new List<string>(batchSize);
                }
            }

            if (batch.Count > 0)
            {
                yield return batch;
            }
        }

        /// <summary>
        /// Gets metadata (type + TTL) for a batch of keys using pipelined commands.
        /// </summary>
        public async Task<List<(string key, string type, long ttl)>> GetMetadataForKeysAsync(List<string> keyNames)
        {
            if (_database == null || keyNames.Count == 0)
                return new List<(string, string, long)>();

            return await BatchGetMetadataAsync(keyNames);
        }

        /// <summary>
        /// Tracks SCAN cursor position for a given pattern so that
        /// "Load More" can resume where the previous page left off.
        /// </summary>
        private class ScanState
        {
            public long Cursor { get; set; }
            public bool IsCompleted { get; set; }
        }
    }
}
