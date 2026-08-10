using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fleck;
using TeamsDeckBridge.Models;

namespace TeamsDeckBridge.Services;

/// <summary>
/// WebSocket server for communication with Stream Deck plugin and Companion module.
/// </summary>
public class WebSocketServerService : IDisposable
{
    private WebSocketServer? _server;
    private readonly Dictionary<Guid, ClientInfo> _clients = new();
    private readonly object _clientsLock = new();
    private readonly JsonSerializerOptions _jsonOptions;

    private string _authToken = string.Empty;
    private bool _requireToken;

    public event EventHandler<CommandReceivedEventArgs>? CommandReceived;
    public event EventHandler? SyncRequested;
    public event EventHandler<int>? ClientCountChanged;
    public event EventHandler<ClientIdentifiedEventArgs>? ClientIdentified;

    /// <summary>
    /// Action for logging to the bridge UI.
    /// </summary>
    public Action<string>? LogAction { get; set; }

    public int ClientCount
    {
        get
        {
            lock (_clientsLock)
            {
                return _clients.Count;
            }
        }
    }

    public bool IsRunning { get; private set; }

    public WebSocketServerService()
    {
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };
    }

    /// <summary>
    /// Gets a summary of connected clients by kind, e.g. "1 Stream Deck, 1 Companion".
    /// </summary>
    public string GetClientSummary()
    {
        lock (_clientsLock)
        {
            if (_clients.Count == 0)
                return "None";

            return string.Join(", ", _clients.Values
                .GroupBy(c => c.KindDisplayName)
                .OrderBy(g => g.Key)
                .Select(g => $"{g.Count()} {g.Key}"));
        }
    }

    /// <summary>
    /// Starts the WebSocket server on the specified port.
    /// </summary>
    public void Start(int port, string authToken, bool requireToken)
    {
        if (IsRunning)
            return;

        _authToken = authToken ?? string.Empty;
        _requireToken = requireToken;

        // Bound to loopback only - Companion and Stream Deck run on the same PC.
        _server = new WebSocketServer($"ws://127.0.0.1:{port}");
        _server.Start(socket =>
        {
            socket.OnOpen = () => OnClientConnected(socket);
            socket.OnClose = () => OnClientDisconnected(socket);
            socket.OnMessage = message => OnMessageReceived(socket, message);
            socket.OnError = ex => OnClientError(socket, ex);
        });

        IsRunning = true;
        Console.WriteLine($"[WebSocket] Server started on ws://127.0.0.1:{port}");
        Log($"Token required: {(_requireToken ? "Yes" : "No")}");
    }

    /// <summary>
    /// Stops the WebSocket server.
    /// </summary>
    public void Stop()
    {
        if (!IsRunning)
            return;

        lock (_clientsLock)
        {
            foreach (var client in _clients.Values)
            {
                try
                {
                    client.Connection.Close();
                }
                catch
                {
                    // Ignore errors during shutdown
                }
            }
            _clients.Clear();
        }

        _server?.Dispose();
        _server = null;
        IsRunning = false;
    }

    /// <summary>
    /// Broadcasts a state update to all connected clients.
    /// </summary>
    public void BroadcastState(TeamsState state)
    {
        var json = Serialize(StateMessage.FromTeamsState(state));

        List<IWebSocketConnection> clientsCopy;
        lock (_clientsLock)
        {
            clientsCopy = _clients.Values.Select(c => c.Connection).ToList();
        }

        foreach (var client in clientsCopy)
        {
            try
            {
                client.Send(json);
            }
            catch
            {
                // Client may have disconnected
            }
        }
    }

    /// <summary>
    /// Sends a message to a single client.
    /// </summary>
    private void SendTo(IWebSocketConnection socket, WebSocketMessage message)
    {
        try
        {
            socket.Send(Serialize(message));
        }
        catch
        {
            // Client may have disconnected
        }
    }

    private string Serialize<T>(T message) where T : WebSocketMessage
    {
        // Serialize as the concrete type so derived properties are included.
        return JsonSerializer.Serialize(message, message.GetType(), _jsonOptions);
    }

    private void OnClientConnected(IWebSocketConnection socket)
    {
        lock (_clientsLock)
        {
            _clients[socket.ConnectionInfo.Id] = new ClientInfo(socket);
        }

        ClientCountChanged?.Invoke(this, ClientCount);
        Console.WriteLine($"[WebSocket] Client connected. Total clients: {ClientCount}");
    }

    private void OnClientDisconnected(IWebSocketConnection socket)
    {
        lock (_clientsLock)
        {
            _clients.Remove(socket.ConnectionInfo.Id);
        }

        ClientCountChanged?.Invoke(this, ClientCount);
        Console.WriteLine($"[WebSocket] Client disconnected. Total clients: {ClientCount}");
    }

    private void OnMessageReceived(IWebSocketConnection socket, string message)
    {
        try
        {
            var incomingMessage = JsonSerializer.Deserialize<IncomingMessage>(message, _jsonOptions);
            if (incomingMessage == null)
                return;

            switch (incomingMessage.Type)
            {
                case "hello":
                    HandleHello(socket, incomingMessage);
                    break;

                case "command":
                    if (!EnsureAuthorized(socket, "command"))
                        return;

                    if (!string.IsNullOrEmpty(incomingMessage.Action))
                    {
                        Console.WriteLine($"[WebSocket] Command received: {incomingMessage.Action}");
                        CommandReceived?.Invoke(this, new CommandReceivedEventArgs
                        {
                            Action = incomingMessage.Action,
                            Reaction = incomingMessage.Reaction,
                            ClientName = GetClientDisplayName(socket)
                        });
                    }
                    break;

                case "sync":
                    if (!EnsureAuthorized(socket, "sync"))
                        return;

                    Console.WriteLine($"[WebSocket] Sync requested");
                    SyncRequested?.Invoke(this, EventArgs.Empty);
                    break;

                default:
                    Console.WriteLine($"[WebSocket] Unknown message type: {incomingMessage.Type}");
                    System.Diagnostics.Debug.WriteLine($"Unknown message type: {incomingMessage.Type}");
                    break;
            }
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"[WebSocket] Failed to parse message: {ex.Message}");
            System.Diagnostics.Debug.WriteLine($"Failed to parse message: {ex.Message}");
        }
    }

    /// <summary>
    /// Handles a client's identification handshake.
    /// </summary>
    private void HandleHello(IWebSocketConnection socket, IncomingMessage message)
    {
        var kind = ClientInfo.ParseKind(message.Client);
        var tokenValid = IsTokenValid(message.Token);

        ClientInfo? client;
        lock (_clientsLock)
        {
            _clients.TryGetValue(socket.ConnectionInfo.Id, out client);
            if (client != null)
            {
                client.Kind = kind;
                client.Name = string.IsNullOrWhiteSpace(message.Name) ? null : message.Name;
                client.IsAuthenticated = tokenValid;
            }
        }

        var displayName = client?.DisplayName ?? kind.ToString();

        if (_requireToken && !tokenValid)
        {
            Log($"[Client] REJECTED {displayName} - invalid token");
            SendTo(socket, new HelloResultMessage
            {
                Ok = false,
                Version = BridgeVersion,
                Error = "Invalid token"
            });
            socket.Close();
            return;
        }

        Log($"[Client] {displayName} identified - Total: {ClientCount}");

        SendTo(socket, new HelloResultMessage
        {
            Ok = true,
            Version = BridgeVersion
        });

        ClientIdentified?.Invoke(this, new ClientIdentifiedEventArgs
        {
            Kind = kind,
            DisplayName = displayName
        });
    }

    /// <summary>
    /// Rejects and disconnects unauthenticated clients when a token is required.
    /// </summary>
    private bool EnsureAuthorized(IWebSocketConnection socket, string messageType)
    {
        if (!_requireToken)
            return true;

        bool authenticated;
        string displayName;
        lock (_clientsLock)
        {
            _clients.TryGetValue(socket.ConnectionInfo.Id, out var client);
            authenticated = client?.IsAuthenticated ?? false;
            displayName = client?.DisplayName ?? "unknown client";
        }

        if (authenticated)
            return true;

        Log($"[Client] REJECTED {messageType} from {displayName} - no valid token presented");
        socket.Close();
        return false;
    }

    /// <summary>
    /// Compares a presented token against the configured one in constant time.
    /// </summary>
    private bool IsTokenValid(string? presented)
    {
        if (string.IsNullOrEmpty(_authToken))
            return true;

        if (string.IsNullOrEmpty(presented))
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(presented),
            Encoding.UTF8.GetBytes(_authToken));
    }

    private string GetClientDisplayName(IWebSocketConnection socket)
    {
        lock (_clientsLock)
        {
            return _clients.TryGetValue(socket.ConnectionInfo.Id, out var client)
                ? client.DisplayName
                : "unknown client";
        }
    }

    private static string BridgeVersion =>
        System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

    private void OnClientError(IWebSocketConnection socket, Exception ex)
    {
        System.Diagnostics.Debug.WriteLine($"Client error: {ex.Message}");
    }

    private void Log(string message)
    {
        Console.WriteLine($"[WebSocket] {message}");
        LogAction?.Invoke(message);
    }

    public void Dispose()
    {
        Stop();
    }
}

/// <summary>
/// The kind of client connected to the bridge.
/// </summary>
public enum ClientKind
{
    Unknown,
    StreamDeck,
    Companion
}

/// <summary>
/// Tracks a connected client and what it has told us about itself.
/// </summary>
public class ClientInfo
{
    public ClientInfo(IWebSocketConnection connection)
    {
        Connection = connection;
    }

    public IWebSocketConnection Connection { get; }
    public ClientKind Kind { get; set; } = ClientKind.Unknown;
    public string? Name { get; set; }
    public bool IsAuthenticated { get; set; }

    public string KindDisplayName => Kind switch
    {
        ClientKind.StreamDeck => "Stream Deck",
        ClientKind.Companion => "Companion",
        _ => "Unidentified"
    };

    public string DisplayName => string.IsNullOrWhiteSpace(Name)
        ? KindDisplayName
        : $"{KindDisplayName} ({Name})";

    public static ClientKind ParseKind(string? client) => client?.ToLowerInvariant() switch
    {
        "streamdeck" => ClientKind.StreamDeck,
        "companion" => ClientKind.Companion,
        _ => ClientKind.Unknown
    };
}

/// <summary>
/// Event arguments for command received events.
/// </summary>
public class CommandReceivedEventArgs : EventArgs
{
    public required string Action { get; init; }
    public string? Reaction { get; init; }
    public string? ClientName { get; init; }
}

/// <summary>
/// Event arguments raised when a client completes its handshake.
/// </summary>
public class ClientIdentifiedEventArgs : EventArgs
{
    public required ClientKind Kind { get; init; }
    public required string DisplayName { get; init; }
}
