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
}
