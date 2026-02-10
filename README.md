# Redis Manager

A WPF application for managing Redis key-value stores with support for multiple connections and various Redis data types.

## Features

- **Multiple Connection Management**: Connect to multiple Redis servers simultaneously
- **Persistent Connection Storage**: Connections are automatically saved and loaded on startup
- **Edit & Delete Connections**: Modify existing connection details or remove connections
- **Password Authentication**: Secure password support for Redis connections
- **Connection Status Indicator**: Visual indicator (green/red dot) showing connection status
- **High-Performance Key Loading**: Optimized batch operations for fast key retrieval
- **Lazy Loading**: Load keys in pages of 100 for better performance and responsiveness
- **Copy Functionality**: Easily copy keys and values to clipboard
- **JSON Formatting**: Auto-format and prettify JSON values for better readability
- **Key Browsing**: View all keys in your Redis database with type information
- **Search Functionality**: Search for keys using patterns (e.g., `user:*`, `session:*`)
- **Key Operations**:
  - View key values
  - Edit string values
  - Delete keys
  - View TTL (Time To Live) information
  - Copy keys and values to clipboard
- **Supported Redis Data Types**:
  - String
  - List
  - Set
  - SortedSet
  - Hash

## Performance Optimizations

### Lazy Loading (Pagination)
- **Initial Load**: Only 100 keys are loaded when you first connect
- **Load More**: Click "Load More Keys (100)" button to fetch the next 100 keys
- **Benefits**: Faster initial connection, reduced memory usage, better UI responsiveness
- **Key Count Display**: Shows the current number of loaded keys

### Batch Operations (Pipelining)
The application uses **Redis pipelining/batching** to load keys efficiently:
- Instead of making individual calls for each key's type and TTL, commands are batched together
- Keys are processed in configurable page sizes (default: 100 per page)
- This reduces network round-trips dramatically (e.g., 200 calls → 1 batched operation for 100 keys)
- Typical performance: Load 100 keys in under 1 second, 1000+ keys in under 10 seconds

## Getting Started

### Prerequisites

- .NET 8 or later
- A running Redis server

### Running the Application

1. Build and run the project
2. Click "Add Connection" to create a new Redis connection
3. Enter a connection name and connection string (e.g., `localhost:6379`)
4. Select the connection and click "Connect"
5. Browse, search, edit, and manage your Redis keys

### Data Storage

Connection information is stored locally in:
```
%AppData%\RedisManager\connections.json
```

This allows your connections to persist between application sessions.

## Connection String Examples

- Local Redis: `localhost:6379`
- Remote Redis: `your-redis-host:6379`
- Redis with password (manual): `your-redis-host:6379,password=yourpassword`
- Redis with SSL: `your-redis-host:6380,ssl=true,password=yourpassword`

**Note**: You can either enter the password in the dedicated password field when adding a connection, or include it directly in the connection string using the format `,password=yourpassword`.

## Usage

### Adding a Connection

1. Click the "Add Connection" button
2. Enter a friendly name for your connection
3. Enter the Redis connection string (e.g., `localhost:6379`)
4. (Optional) Enter a password if your Redis server requires authentication
5. Click "OK"

**The password will be automatically appended to your connection string in the format: `host:port,password=yourpassword`**

The connection is automatically saved and will be available the next time you open the application.

### Editing a Connection

1. Select a connection from the list (must be disconnected)
2. Click the "Edit Connection" button
3. Modify the connection name or connection string
4. Click "OK" to save changes

**Note**: You can only edit a connection when it's not currently connected.

### Deleting a Connection

1. Select a connection from the list (must be disconnected)
2. Click the "Delete Connection" button
3. Confirm the deletion in the dialog

**Note**: You can only delete a connection when it's not currently connected.

### Connecting to Redis

1. Select a connection from the list
2. Click the "Connect" button
3. A green dot indicates successful connection
4. The first 100 keys will be loaded automatically

**Quick Actions:**
- **Double-click** a connection to toggle connect/disconnect
- **Right-click** a connection to access quick actions:
  - Connect
  - Disconnect
  - Edit Connection
  - Delete Connection
  - Refresh Keys

### Managing Connections

**Context Menu (Right-click on a connection):**
- **Connect**: Establish connection to Redis server
- **Disconnect**: Close the current connection
- **Edit Connection**: Modify connection settings (only when disconnected)
- **Delete Connection**: Remove the connection (only when disconnected)
- **Refresh Keys**: Reload the key list

**Keyboard Shortcuts:**
- **Double-click**: Quick connect/disconnect toggle

### Searching for Keys

The search functionality uses a **"contains"** search by default:

1. Enter any text in the search box (e.g., `user`, `session`, `123`)
2. Press **Enter** or click "Search" button
3. The application will find all keys that **contain** your search text anywhere in the key name
4. Results are paginated - use "Load More" to see additional matches

**Keyboard Shortcuts:**
- **Enter**: Trigger search from the search box

**Examples:**
- Search for `user` → finds `user:123`, `session:user:abc`, `myuser`, etc.
- Search for `session` → finds `session:123`, `user:session`, `sessions`, etc.
- Search for `123` → finds `user:123`, `order:123:data`, `item123`, etc.
- Leave empty or use `*` → shows all keys

**Note**: The search automatically wraps your text with wildcards (e.g., `user` becomes `*user*`), so you don't need to add wildcards manually.

### Loading Keys

- **Initial Load**: First 100 keys load automatically upon connection
- **Load More**: Click "Load More Keys (100)" button to fetch additional keys
- **Refresh**: Click "Refresh Keys" to reload from the beginning
- **Search**: Use the search box to filter keys by text (contains search)

### Copying Keys and Values

**Copy Key:**
- **Method 1**: Right-click on a key in the list and select "Copy Key"
- **Method 2**: Select a key and click the 📋 button next to the key name

**Copy Value:**
- Select a key to load its value
- Click the "Copy Value" button at the bottom

### Viewing and Editing Keys

1. Select a key from the list
2. The key value will appear in the right panel
3. For string values, edit the text directly
4. Click "Save" to update the value

**JSON Formatting:**
- If the value is JSON, it will be automatically formatted with indentation when loaded
- Click "Format JSON" to toggle between formatted (pretty) and minified (compact) JSON
- Works with both direct JSON and escaped JSON strings
- Invalid JSON will show an error message

**Supported Formats:**
- Raw JSON objects: `{"name":"John","age":30}`
- JSON arrays: `[1,2,3,4,5]`
- Escaped JSON strings: `"{\"name\":\"John\"}"`

### Deleting Keys

**Method 1 - From Context Menu:**
1. Right-click on a key in the list
2. Select "Delete Key"
3. Confirm the deletion

**Method 2 - From Value Panel:**
1. Select a key from the list
2. Click the "Delete" button
3. Confirm the deletion in the dialog

## User Experience

### Non-Intrusive Notifications
The application uses a **toast notification system** in the top-right corner for success operations:
- **Connect**: "Connected to [connection name]"
- **Save Key**: "Key '[key name]' saved successfully"
- **Delete Key**: "Key '[key name]' deleted successfully"
- **Copy Key/Value**: "Key/Value copied to clipboard"

**Features:**
- ✅ Notifications appear in the top-right corner
- ✅ Auto-dismiss after 3 seconds
- ✅ Smooth fade-in and slide-in animations
- ✅ Non-blocking: work continues uninterrupted
- ✅ Green background for success messages
- ✅ Multiple notifications stack vertically

Only errors and confirmation dialogs use traditional popup dialogs, keeping the workflow smooth and modern.

## Architecture

The application follows the MVVM (Model-View-ViewModel) pattern:

- **Models**: Data structures for connections and keys
- **Services**: 
  - `RedisService` - Redis operation handling using StackExchange.Redis
  - `ConnectionStorageService` - Persistent storage for connection configurations
- **ViewModels**: Business logic and data binding
- **Views**: WPF UI components
- **Commands**: ICommand implementations for user actions
- **Converters**: Value converters for UI binding

## Dependencies

- StackExchange.Redis 2.10.14 - Redis client library
- System.Text.Json - JSON serialization for connection storage

## Future Enhancements

- Support for editing complex data types (Lists, Sets, Hashes)
- Bulk operations
- Key expiration/TTL management
- Export/Import functionality
- Redis pub/sub support
- Transaction support
- Pipeline operations
- Connection encryption for stored credentials

## License

This is a sample application for demonstration purposes.
