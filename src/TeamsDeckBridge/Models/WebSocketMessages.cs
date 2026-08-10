using System.Text.Json.Serialization;

namespace TeamsDeckBridge.Models;

/// <summary>
/// Base class for all WebSocket messages.
/// </summary>
public abstract class WebSocketMessage
{
    [JsonPropertyName("type")]
    public abstract string Type { get; }
}

/// <summary>
/// Command message received from Stream Deck plugin.
/// </summary>
public class CommandMessage : WebSocketMessage
{
    [JsonPropertyName("type")]
    public override string Type => "command";

    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("reaction")]
    public string? Reaction { get; set; }
}

/// <summary>
/// Sync request message from Stream Deck plugin.
/// </summary>
public class SyncMessage : WebSocketMessage
{
    [JsonPropertyName("type")]
    public override string Type => "sync";
}

/// <summary>
/// State update message sent to Stream Deck plugin.
/// </summary>
public class StateMessage : WebSocketMessage
{
    [JsonPropertyName("type")]
    public override string Type => "state";

    [JsonPropertyName("muted")]
    public bool Muted { get; set; }

    [JsonPropertyName("cameraOff")]
    public bool CameraOff { get; set; }

    [JsonPropertyName("handRaised")]
    public bool HandRaised { get; set; }

    [JsonPropertyName("teamsRunning")]
    public bool TeamsRunning { get; set; }

    [JsonPropertyName("inMeeting")]
    public bool InMeeting { get; set; }

    public static StateMessage FromTeamsState(TeamsState state)
    {
        return new StateMessage
        {
            Muted = state.Muted,
            CameraOff = state.CameraOff,
            HandRaised = state.HandRaised,
            TeamsRunning = state.TeamsRunning,
            InMeeting = state.InMeeting
        };
    }
}

/// <summary>
/// Identification message sent by a client immediately after connecting.
/// </summary>
public class HelloMessage : WebSocketMessage
{
    [JsonPropertyName("type")]
    public override string Type => "hello";

    /// <summary>
    /// Client kind, e.g. "streamdeck" or "companion".
    /// </summary>
    [JsonPropertyName("client")]
    public string Client { get; set; } = string.Empty;

    /// <summary>
    /// Human readable client name shown in the bridge UI and log.
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("token")]
    public string? Token { get; set; }
}

/// <summary>
/// Result of a client's "hello" handshake.
/// </summary>
public class HelloResultMessage : WebSocketMessage
{
    [JsonPropertyName("type")]
    public override string Type => "helloResult";

    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    /// <summary>
    /// Bridge version, so clients can warn about protocol mismatches.
    /// </summary>
    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;

    /// <summary>
    /// Reason the handshake failed. Null when <see cref="Ok"/> is true.
    /// </summary>
    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

/// <summary>
/// Incoming message envelope for deserialization.
/// </summary>
public class IncomingMessage
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("action")]
    public string? Action { get; set; }

    [JsonPropertyName("reaction")]
    public string? Reaction { get; set; }

    [JsonPropertyName("client")]
    public string? Client { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("token")]
    public string? Token { get; set; }
}
