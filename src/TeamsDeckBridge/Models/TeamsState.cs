namespace TeamsDeckBridge.Models;

/// <summary>
/// Represents the current state of Microsoft Teams.
/// </summary>
public class TeamsState
{
    public bool Muted { get; set; }
    public bool CameraOff { get; set; }
    public bool HandRaised { get; set; }
    public bool TeamsRunning { get; set; }
    public bool InMeeting { get; set; }

    /// <summary>
    /// Resets all toggle states to their defaults (unmuted, camera on, hand down).
    /// </summary>
    public void ResetToggleStates()
    {
        Muted = false;
        CameraOff = false;
        HandRaised = false;
    }

    /// <summary>
    /// Creates a copy of this state.
    /// </summary>
    public TeamsState Clone()
    {
        return new TeamsState
        {
            Muted = Muted,
            CameraOff = CameraOff,
            HandRaised = HandRaised,
            TeamsRunning = TeamsRunning,
            InMeeting = InMeeting
        };
    }
}
