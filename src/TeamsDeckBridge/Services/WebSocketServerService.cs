using System.Text.Json;
using Fleck;
using TeamsDeckBridge.Models;

namespace TeamsDeckBridge.Services;

/// <summary>
/// WebSocket server for communication with Stream Deck plugin.
/// </summary>
public class WebSocketServerService : IDisposable
{
    private WebSocketServer? _server;
    private readonly List<IWebSocketConnection> _clients = new();
    private readonly object _clientsLock = new();
    private readonly JsonSerializerOptions _jsonOptions;

    public event EventHandler<CommandReceivedEventArgs>? CommandReceived;
    public event EventHandler? SyncRequested;
    public event EventHandler<int>? ClientCountChanged;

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
    /// Starts the WebSocket server on the specified port.
    /// </summary>
    public void Start(int port)
    {
        if (IsRunning)
            return;

        _server = new WebSocketServer($"ws://127.0.0.1:{port}");
        _server.Start(socket =>
        {
            socket.OnOpen = () => OnClientConnected(socket);
            socket.OnClose = () => OnClientDisconnected(socket);
            socket.OnMessage = message => OnMessageReceived(socket, message);
            socket.OnError = ex => OnClientError(socket, ex);
        });

        IsRunning = true;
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
            foreach (var client in _clients)
            {
                try
                {
                    client.Close();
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
        var message = StateMessage.FromTeamsState(state);
        var json = JsonSerializer.Serialize(message, _jsonOptions);

        List<IWebSocketConnection> clientsCopy;
        lock (_clientsLock)
        {
            clientsCopy = new List<IWebSocketConnection>(_clients);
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

    private void OnClientConnected(IWebSocketConnection socket)
    {
        lock (_clientsLock)
        {
            _clients.Add(socket);
        }

        ClientCountChanged?.Invoke(this, ClientCount);
        System.Diagnostics.Debug.WriteLine($"Client connected. Total clients: {ClientCount}");
    }

    private void OnClientDisconnected(IWebSocketConnection socket)
    {
        lock (_clientsLock)
        {
            _clients.Remove(socket);
        }

        ClientCountChanged?.Invoke(this, ClientCount);
        System.Diagnostics.Debug.WriteLine($"Client disconnected. Total clients: {ClientCount}");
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
                case "command":
                    if (!string.IsNullOrEmpty(incomingMessage.Action))
                    {
                        CommandReceived?.Invoke(this, new CommandReceivedEventArgs
                        {
                            Action = incomingMessage.Action,
                            Reaction = incomingMessage.Reaction
                        });
                    }
                    break;

                case "sync":
                    SyncRequested?.Invoke(this, EventArgs.Empty);
                    break;

                default:
                    System.Diagnostics.Debug.WriteLine($"Unknown message type: {incomingMessage.Type}");
                    break;
            }
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to parse message: {ex.Message}");
        }
    }

    private void OnClientError(IWebSocketConnection socket, Exception ex)
    {
        System.Diagnostics.Debug.WriteLine($"Client error: {ex.Message}");
    }

    public void Dispose()
    {
        Stop();
    }
}

/// <summary>
/// Event arguments for command received events.
/// </summary>
public class CommandReceivedEventArgs : EventArgs
{
    public required string Action { get; init; }
    public string? Reaction { get; init; }
}
