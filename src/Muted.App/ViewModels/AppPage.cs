namespace Muted.App.ViewModels;

public enum AppPage
{
    Home,
    Sound,
    Tuning,
    VoiceTest,
    Listening,
    Expert,
    Settings,
    Devices,
    CallApp,
    Shortcuts,
    Profiles,
    Startup,
    Indicators,
    Appearance,
    Updates,
    Help,
    About
}

/// <summary>What each page is called and where its Back button goes.</summary>
internal static class AppPages
{
    public static string Title(this AppPage page) => page switch
    {
        AppPage.Home => "Muted",
        AppPage.Sound => "Adjust sound",
        AppPage.Tuning => "Tune to my voice",
        AppPage.VoiceTest => "Voice test",
        AppPage.Listening => "Clean what you hear",
        AppPage.CallApp => "Connect your call app",
        AppPage.Startup => "Starting and closing",
        AppPage.Indicators => "Tray, overlay and sounds",
        AppPage.Help => "Help and checks",
        AppPage.About => "About Muted",
        _ => page.ToString()
    };

    /// <summary>The pages that Minimal mode leaves out.</summary>
    public static bool IsExtra(this AppPage page) => page is AppPage.Tuning or AppPage.Listening or AppPage.Expert
        or AppPage.Profiles or AppPage.Indicators or AppPage.Appearance;

    public static AppPage Parent(this AppPage page) => page switch
    {
        AppPage.Tuning or AppPage.VoiceTest or AppPage.Listening or AppPage.Expert => AppPage.Sound,
        AppPage.Home or AppPage.Sound or AppPage.Settings => AppPage.Home,
        _ => AppPage.Settings
    };
}
