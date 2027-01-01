namespace Muted.App.ViewModels;

/// <summary>One card of the tour.</summary>
/// <param name="Marks">
/// The names of what it is about, in the page or the title bar; none is the whole page.
/// </param>
internal sealed record TourStep(string Title, string Text, params string[] Marks);

/// <summary>The explanation of one page, to ask for under the question mark.</summary>
internal sealed record TourTopic(string Title, AppPage Page, params TourStep[] Steps)
{
    /// <summary>What you use every day first, every other page after it.</summary>
    public static IReadOnlyList<TourTopic> All { get; } =
    [
        new("Home", AppPage.Home,
            new TourStep("The two circles", "Blue is your microphone. Orange is what others hear. The purple part, where they overlap, is Muted taking out the noise. When you talk, the edges move.", "Circles"),
            new TourStep("Start and Mute", "Start turns Muted on. After that the same button mutes you: the orange circle breaks in two and nobody hears you.", "MuteButton"),
            new TourStep("Game, Everyday and Meeting", "Everyday sounds best. Game is lighter, so your game keeps the processor. Meeting also takes out one other person in the room. It needs a download and a recording of your voice first.", "Modes"),
            new TourStep("The row at the bottom", "From here you record a test, adjust your sound or open Settings. While Muted runs there is a square too, which stops it.", "BottomRow")),
        new("Small window and help", AppPage.Home,
            new TourStep("Small window and help", "The square next to the cross turns Muted into a small window that stays on top, with a mute button. Under the question mark you can start this tour again or get the explanation of one page.", "HelpButton", "SmallWindowButton")),
        new(AppPage.Sound.Title(), AppPage.Sound,
            new TourStep("Echo", "For when you use speakers. Muted takes their sound out of your microphone, so people in your call don't hear themselves.", "EchoSwitch"),
            new TourStep("Noise", "Remove noise is what Muted is for, so leave it on. Only my voice turns you down while someone else talks. Muted has to learn your voice first, with Tune to my voice.", "NoiseSwitch", "OnlyMyVoiceSwitch"),
            new TourStep("Warm voice and loudness", "Warm voice makes you sound fuller and closer. The bar shows how loud others hear you. Keep me equally loud turns you up or down while you talk.", "WarmVoice", "LoudnessSwitch"),
            new TourStep("Shout guard and Hear yourself", "Shout guard cuts your microphone when you shout. Hear yourself plays what you send on your own headphones.", "ShoutGuard", "HearYourself"),
            new TourStep("More about your sound", "The last four on this page each open a page of their own.", "TuningRow", "ExpertRow")),
        new(AppPage.Tuning.Title(), AppPage.Tuning,
            new TourStep("Tune to my voice", "You read a few lines aloud and Muted sets the levels for your voice. You hear the result and choose to keep it or not. The first time it downloads the speech models.")),
        new(AppPage.VoiceTest.Title(), AppPage.VoiceTest,
            new TourStep("Voice test", "Record a few seconds and play them back to hear what others hear. You can also save a file with your voice before and after Muted.")),
        new(AppPage.Listening.Title(), AppPage.Listening,
            new TourStep("Clean what you hear", "This takes the fans and keyboards out of other people's microphones. You need a second virtual cable for it.")),
        new(AppPage.Expert.Title(), AppPage.Expert,
            new TourStep("Expert", "Every separate setting is here. Most people never need this page. If you do change something, record a test after it.")),
        new(AppPage.Settings.Title(), AppPage.Settings,
            new TourStep("Settings", "Your devices, shortcuts, profiles and updates are here, and the rest of the app. Hold your mouse still on something to read what it does."),
            new TourStep("Minimal mode", "For a PC that can hardly keep up. Muted then only removes noise, mutes and listens to your shortcuts. Nothing moves, and Meeting and the extras are off. Muted restarts when you switch, and remembers how you had everything.", "MinimalSwitch")),
        new(AppPage.Devices.Title(), AppPage.Devices,
            new TourStep("Devices", "Choose the microphone you talk into and the virtual cable your voice goes out on. Muted plays your voice tests on the headphones you pick here.")),
        new(AppPage.CallApp.Title(), AppPage.CallApp,
            new TourStep("Connect your call app", "You go through these steps once. Don't skip the last one: in Discord, Teams or your game you choose the cable as your microphone, usually CABLE Output.")),
        new(AppPage.Shortcuts.Title(), AppPage.Shortcuts,
            new TourStep("Shortcuts", "Click a button and press the keys you want, for example to mute or for push to talk. They work everywhere in Windows, also in a game.")),
        new(AppPage.Profiles.Title(), AppPage.Profiles,
            new TourStep("Profiles", "A profile saves your devices and your sound under one name. With Switch by itself, Muted picks a profile when a program starts, such as your game.")),
        new(AppPage.Startup.Title(), AppPage.Startup,
            new TourStep("Starting and closing", "Here you choose if Muted starts with Windows, and if it keeps running when you close the window. Quit really stops it.")),
        new(AppPage.Indicators.Title(), AppPage.Indicators,
            new TourStep("Tray, overlay and sounds", "Muted can show Live or Muted over your game and light up its icon next to the clock while you talk. It can also tell you when you talk while muted.")),
        new(AppPage.Appearance.Title(), AppPage.Appearance,
            new TourStep("Appearance", "Choose dark, light or the same as Windows.")),
        new(AppPage.Updates.Title(), AppPage.Updates,
            new TourStep("Updates", "Muted looks for a new version when it starts, and you can check here yourself. Beta gets new things first, and now and then a new bug.")),
        new(AppPage.Help.Title(), AppPage.Help,
            new TourStep("Help and checks", "If something is wrong, start with Check my setup. It goes through your devices and says what to look at. Report a problem puts the results in a bug report, and you decide if you send it.")),
        new(AppPage.About.Title(), AppPage.About,
            new TourStep("About Muted", "Which version you have, who made the parts inside it, and a way to support Muted."))
    ];

    /// <summary>What is different in Minimal mode. The pages it leaves out are not here, the others stay the same.</summary>
    private static readonly TourTopic[] Minimal =
    [
        new("Home", AppPage.Home,
            new TourStep("The two circles", "Blue is your microphone. Orange is what others hear. The purple part, where they overlap, is Muted taking out the noise. In Minimal mode they don't move.", "Circles"),
            new TourStep("Start and Mute", "Start turns Muted on. After that the same button mutes you: the orange circle breaks in two and nobody hears you.", "MuteButton"),
            new TourStep("Game and Everyday", "Game is the lightest. Everyday cleans better, but uses more of your processor. Meeting doesn't work in Minimal mode.", "Modes"),
            new TourStep("The row at the bottom", "From here you record a test, adjust your sound or open Settings. While Muted runs there is a square too, which stops it.", "BottomRow")),
        new(AppPage.Sound.Title(), AppPage.Sound,
            new TourStep("Adjust sound", "Remove noise is what Muted is for, so leave it on. Keep me equally loud turns you up or down while you talk. With Voice test you hear how you sound to others.")),
        new(AppPage.Settings.Title(), AppPage.Settings,
            new TourStep("Settings", "Your devices, shortcuts and updates are here, and the rest of the app. Hold your mouse still on something to read what it does."),
            new TourStep("Minimal mode", "Turn this off to get Meeting, profiles and the other extras back. Muted restarts, and everything is the way you had it.", "MinimalSwitch"))
    ];

    /// <summary>What is under the question mark.</summary>
    public static IReadOnlyList<TourTopic> For(bool minimal) => !minimal ? All :
    [
        .. All.Where(topic => !topic.Page.IsExtra())
            .Select(topic => Minimal.FirstOrDefault(other => other.Title == topic.Title) ?? topic)
    ];

    public static IReadOnlyList<(AppPage Page, TourStep Step)> TourFor(bool minimal) => !minimal ? Tour :
    [
        .. StepsOf(For(true), AppPage.Home, 0),
        .. StepsOf(For(true), AppPage.Sound, 0),
        .. StepsOf(For(true), AppPage.Settings, 0),
        .. StepsOf(For(true), AppPage.Home, 1)
    ];

    /// <summary>The tour itself: short, because every page can explain itself when you ask for it.</summary>
    public static IReadOnlyList<(AppPage Page, TourStep Step)> Tour { get; } =
    [
        .. StepsOf(All, AppPage.Home, 0),
        (AppPage.Sound, new TourStep("Adjust sound", "This is about how you sound to others: echo, noise, a warmer voice and how loud you are. At the bottom you can record a test and hear it back.")),
        .. StepsOf(All, AppPage.Settings, 0).Take(1),
        .. StepsOf(All, AppPage.Home, 1)
    ];

    public IEnumerable<(AppPage Page, TourStep Step)> Cards => Steps.Select(step => (Page, step));

    private static IEnumerable<(AppPage Page, TourStep Step)> StepsOf(IReadOnlyList<TourTopic> topics, AppPage page, int which) =>
        topics.Where(topic => topic.Page == page).ElementAt(which).Cards;
}
