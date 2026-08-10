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
    /// Resets all toggle states to their defaults (unmuted, camera off, hand down).
    /// </summary>
    /// <remarks>
    /// Camera defaults to <b>off</b> because that is how Teams joins a meeting.
    /// State here is optimistic - nothing reads Teams - so if this default is out
    /// of phase with reality, every client shows the camera inverted for the whole
    /// meeting: green while the camera is actually off, red once it is really on.
    /// </remarks>
    public void ResetToggleStates()
    {
        Muted = false;
        CameraOff = true;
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
