namespace Muted.Core.Support;

/// <summary>Everything the words on the home screen depend on.</summary>
/// <param name="IsReady">Devices are chosen and the output is a virtual cable.</param>
/// <param name="IsMuted">Nobody hears you, whatever the reason.</param>
/// <param name="WaitsForPushToTalk">Muted only because the push-to-talk key is up.</param>
/// <param name="RemovesNoise">False when noise removal is switched off.</param>
/// <param name="BusyText">What starting or stopping is called.</param>
public readonly record struct HomeState(
    bool IsRunning = false,
    bool IsRecovering = false,
    bool IsBusy = false,
    bool HasError = false,
    bool IsReady = false,
    bool IsMuted = false,
    bool WaitsForPushToTalk = false,
    bool RemovesNoise = false,
    string BusyText = "");

/// <summary>The headline of the home screen and the short line under it.</summary>
public static class HomeStatus
{
    public static string Headline(HomeState state) => state switch
    {
        { IsRecovering: true } => "Reconnecting…",
        { IsRunning: true, IsMuted: true } => "Your mic is muted",
        { IsRunning: true, RemovesNoise: false } => "Noise removal is off",
        { IsRunning: true } => "Cleaning your mic",
        { IsBusy: true } => state.BusyText,
        { HasError: true } => "Couldn't start",
        { IsReady: false } => "Choose your devices",
        _ => "Stopped"
    };

    public static string Detail(HomeState state) => state switch
    {
        { IsRecovering: true, IsMuted: true } => "Waiting for your microphone. You stay muted.",
        { IsRecovering: true } => "Waiting for your microphone",
        { IsRunning: true, IsMuted: true, WaitsForPushToTalk: true } => "Hold your push-to-talk key to talk",
        { IsRunning: true, IsMuted: true } => "Nobody hears you",
        { IsRunning: true, RemovesNoise: false } => "Your microphone goes out as it is",
        _ => ""
    };
}
