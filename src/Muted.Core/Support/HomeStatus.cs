namespace Muted.Core.Support;

/// <summary>Everything the words on the home screen depend on.</summary>
/// <param name="IsReady">Devices are chosen and the output is a virtual cable.</param>
/// <param name="IsMuted">Nobody hears you, whatever the reason.</param>
/// <param name="WaitsForPushToTalk">Muted only because the push-to-talk key is up.</param>
/// <param name="RemovesNoise">False when noise removal is switched off.</param>
/// <param name="BusyText">What starting or stopping is called.</param>
/// <param name="Listeners">The apps that record from the cable; null while that is not known.</param>
public readonly record struct HomeState(
    bool IsRunning = false,
    bool IsRecovering = false,
    bool IsBusy = false,
    bool HasError = false,
    bool IsReady = false,
    bool IsMuted = false,
    bool WaitsForPushToTalk = false,
    bool RemovesNoise = false,
    string BusyText = "",
    IReadOnlyList<string>? Listeners = null);

/// <summary>The one or two words on the home screen, and the same in a full sentence.</summary>
public static class HomeStatus
{
    public static string Headline(HomeState state) => state switch
    {
        { IsRecovering: true } => "Reconnecting…",
        { IsRunning: true, IsMuted: true, WaitsForPushToTalk: true } => "Push to talk",
        { IsRunning: true, IsMuted: true } => "Muted",
        { IsRunning: true, RemovesNoise: false } => "Filter off",
        { IsRunning: true, Listeners.Count: 0 } => "No app listening",
        { IsRunning: true } => "Live",
        { IsBusy: true } => state.BusyText,
        { HasError: true } => "Couldn't start",
        { IsReady: false } => "Not set up yet",
        _ => "Stopped"
    };

    public static string Detail(HomeState state) => state switch
    {
        { IsRecovering: true, IsMuted: true } => "Waiting for your microphone. You stay muted.",
        { IsRecovering: true } => "Waiting for your microphone",
        { IsRunning: true, IsMuted: true, WaitsForPushToTalk: true } => "Hold your push-to-talk key to talk",
        { IsRunning: true, IsMuted: true } => "Nobody hears you",
        { IsRunning: true, RemovesNoise: false } => "Your microphone goes out as it is",
        { IsRunning: true, Listeners: { } listeners } => Listening(listeners),
        { IsRunning: false, IsBusy: false, HasError: false, IsReady: true } => "Your call app hears nothing",
        _ => ""
    };

    /// <summary>Everything runs, but no app picked the cable as its microphone.</summary>
    public static bool OffersListeningHelp(HomeState state) =>
        state is { IsRunning: true, IsRecovering: false, IsMuted: false, RemovesNoise: true, Listeners.Count: 0 };

    private static string Listening(IReadOnlyList<string> apps) => apps.Count switch
    {
        0 => "No app is listening yet",
        1 => $"{apps[0]} is listening",
        2 => $"{apps[0]} and {apps[1]} are listening",
        _ => $"{apps[0]}, {apps[1]} and {apps.Count - 2} more are listening"
    };
}
