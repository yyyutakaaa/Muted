# Muted

[![Latest release](https://img.shields.io/github/v/release/yyyutakaaa/Muted)](https://github.com/yyyutakaaa/Muted/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/yyyutakaaa/Muted/total)](https://github.com/yyyutakaaa/Muted/releases)
[![CI](https://github.com/yyyutakaaa/Muted/actions/workflows/ci.yml/badge.svg)](https://github.com/yyyutakaaa/Muted/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-violet)](LICENSE)

Muted is a Windows app that cleans your microphone on your own PC, before Discord,
Teams or your game hears it. It takes out fans, keyboards and room echo with small AI
models that leave your game enough processor to run. For a meeting it can take out one
other person in the room as well.

<p align="center">
  <picture>
    <source media="(prefers-reduced-motion: reduce) and (prefers-color-scheme: light)" srcset="docs/images/home-light.webp">
    <source media="(prefers-reduced-motion: reduce)" srcset="docs/images/home-dark.webp">
    <source media="(prefers-color-scheme: light)" srcset="docs/images/talk-light.gif">
    <img src="docs/images/talk-dark.gif" alt="Muted's home screen. Start fills a blue and an orange circle and slides them over each other, and their edges wave while someone talks. Mute breaks the orange circle in two, and the halves snap back together when the sound is on again." width="480">
  </picture>
</p>

**[Download the installer](https://github.com/yyyutakaaa/Muted/releases/latest)** ·
free, no account, no cloud, no telemetry.

Tutorials, answers and help are on **[muted.mehdioul.dev](https://muted.mehdioul.dev)**.

This page describes 1.0, which is in beta. Until it is done, the latest release is an
older version with a different window. You get the beta from the
[releases page](https://github.com/yyyutakaaa/Muted/releases), or inside Muted by choosing
Beta under Settings, Updates.

## A look inside

Every setting has its own tile. Hold your mouse still on one and a few words tell you what
it does. Muted offers a short tour after the setup, and the question mark at the top starts
it again whenever you want.

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: light)" srcset="docs/images/explain-light.gif">
    <img src="docs/images/explain-dark.gif" alt="The Adjust sound page. The mouse stops on Remove echo, Only my voice, Warm voice and Keep me equally loud, and each time a short explanation appears" width="49%">
  </picture>
  <picture>
    <source media="(prefers-color-scheme: light)" srcset="docs/images/tour-light.gif">
    <img src="docs/images/tour-dark.gif" alt="The tour goes through seven cards, from the two circles to Adjust sound, Settings and the small window" width="49%">
  </picture>
</p>

## Why Muted

|                                   | Muted | NVIDIA Broadcast | Krisp        |
|-----------------------------------|-------|------------------|--------------|
| Works on any PC, no RTX card      | yes   | no, needs RTX    | yes          |
| No account or sign-in             | yes   | yes              | no           |
| Free without time limits          | yes   | yes              | paid plans   |
| Open source                       | yes   | no               | no           |
| Cleans your microphone            | yes   | yes              | yes          |
| Cleans what you hear              | yes   | yes              | yes          |
| Echo cancellation for speakers    | yes   | yes              | yes          |
| Works without a virtual cable     | no    | yes              | yes          |
| Signed, no Windows warning        | no    | yes              | yes          |

Where Muted is the weaker choice: it needs a virtual audio cable, like the free
VB-CABLE, because Windows only lets signed drivers add a new microphone. Muted
helps you install it, but it is an extra step the others do not have. The installer
is not code signed yet, so Windows warns before it runs (see [Install](#install)).

If you only talk in Discord, the Krisp noise suppression built into Discord is
already there and needs no setup. Muted is for when you want the same clean
microphone in every app, including games and meetings, with nothing leaving
your PC and no account.

## Install

- **Installer**: grab `Muted-Setup-x.y.z.exe` from the
  [latest release](https://github.com/yyyutakaaa/Muted/releases/latest). It
  updates itself.
- **Scoop**:

  ```powershell
  scoop bucket add muted https://github.com/yyyutakaaa/Muted
  scoop install muted/muted
  ```

- **Portable**: unzip `Muted-win-x64.zip` anywhere and run `Muted.exe`.

The models for Game and Everyday are inside the download. Two others are only
fetched when you ask for them, once, from this repository's releases: about 110 MB for
Meeting and about 95 MB for Tune to my voice. Muted checks every file against a hash
that is built into the app.

### "Windows protected your PC"

The installer is not code signed, so Windows SmartScreen shows a blue
"Windows protected your PC" window the first time. Signing costs money or needs
a project with more users than Muted has today; it is planned. Until then:

1. Check that the file is the one from this repository. Every release has a
   `Muted-Setup-x.y.z.exe.sha256` file next to the installer. In PowerShell:

   ```powershell
   Get-FileHash .\Muted-Setup-x.y.z.exe -Algorithm SHA256
   ```

   The hash must be the same as the one in the `.sha256` file.
2. In the blue window, choose **More info**, then **Run anyway**.

The installer and the app are built from this repository by GitHub Actions; the
[release workflow](.github/workflows/release.yml) shows every step.

### Uninstall

Use **Settings → Apps** in Windows, or `scoop uninstall muted`. The uninstaller
closes Muted, turns off starting with Windows and asks whether to remove your
settings in `%LOCALAPPDATA%\Muted` as well.

## Getting started

Windows only lets an app publish a new, selectable microphone through a signed audio
driver, and that's not something Muted ships. So it relies on a virtual cable, like
[VB-CABLE](https://vb-audio.com/Cable/). **Settings → Connect your call app** walks you
through all of this:

1. Install a virtual cable. Muted opens the site of VB-CABLE, sees when the download is
   there, checks who signed it and starts the setup. Restart Windows if the cable does not
   show up.
2. Choose your real microphone under **Change devices**. The cable is found by itself.
3. Press **Start**.
4. In Discord, Teams, Zoom or your game, choose the cable's recording side as your
   microphone, usually `CABLE Output`. Home then goes from *No app listening* to *Live*.

Muted deliberately refuses to start into regular speakers or a headset.
Without that guard, a missing cable at autostart could quietly feed your own
output back into your microphone. If Muted does not recognise your cable by
its name, turn on **This is my virtual cable** under Settings → Devices. Full setup, the 48 kHz requirement, and
troubleshooting live in [docs/VIRTUAL-CABLE.md](docs/VIRTUAL-CABLE.md).

Turn off your call app's built-in noise suppression if you hear pumping or
distortion. Two suppressors stacked on top of each other don't always beat
one.

## Features

- **Game, Everyday and Meeting**: three modes for how hard Muted works. Game leaves the
  processor to your game, Everyday sounds best, and Meeting also takes out one other
  person in the room.
- **Minimal mode** for a slow PC: the lightest models, nothing that moves, and only what
  you need in a call.
- **See what goes out**: a blue circle is your microphone, an orange one is what others
  get. They move with your voice, overlap while Muted cleans it, and the orange one
  breaks in two when you mute.
- **One loudness goal** that keeps you equally loud, with a limiter behind it and a shout
  guard that catches a shout before its first loud sample.
- **Echo cancellation**, so you can use speakers instead of a headset.
- **Tune to my voice**: a short calibration that sets everything for your microphone and
  your voice. The sentence to read is in English.
- **Only my voice**: turns your microphone down while someone else talks and you don't.
- **Push to talk, push to mute** and other shortcuts that work in full-screen games,
  plus commands for Stream Deck, OBS and scripts.
- **Profiles** that can switch by themselves while a game or call app runs.
- **Clean what you hear**: the same cleaning on other people's audio.
- **Voice tests and before/after recordings**, kept in memory until you save them.
- **A small window** that stays on top of everything else, with a mute button.
- **An in-game indicator**, tray controls, a setup check and automatic updates.

The full tour, with where to find each setting, is in
[docs/FEATURES.md](docs/FEATURES.md).

## Requirements

- Windows 10 or 11, x64.
- A virtual audio cable, such as the free
  [VB-CABLE](https://vb-audio.com/Cable/).

The installer and the portable zip include everything else.

## Documentation

- [Features](docs/FEATURES.md): everything Muted does and where to find it.
- [Virtual cable guide](docs/VIRTUAL-CABLE.md): setup, the 48 kHz requirement
  and troubleshooting.
- [Architecture](docs/ARCHITECTURE.md): how the audio path works, and what a
  real driver would take.
- [Changelog](CHANGELOG.md): what changed in each version.
- [Nederlandstalige uitleg](docs/nl/UITLEG.md): wat Muted doet, in het Nederlands.

## Privacy

Muted processes your audio on your own PC. It has no account and no telemetry,
and it never uploads audio. Recordings stay in memory until you save one
yourself.

Tune to my voice and Meeting store what your voice sounds like in
`%LOCALAPPDATA%\Muted` on your PC: 512 numbers in `settings.json` and, for Meeting, a
recording of a few seconds in `voice-sample.wav`. They never leave your PC. **Forget my
voice** under Tune to my voice, or **Start over** under Help and checks, removes both.

The only network request Muted makes on its own is the update check: when it
starts, and every six hours while it runs, it asks the public GitHub API whether
a newer release exists. That
request carries no personal data, only what every web request does, such as
your IP address. Updates and extra models are downloaded from GitHub, and only after
you click for them.
GitHub's [privacy statement](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement)
applies to that request. **Report a problem** opens a pre-filled bug report in
your browser; nothing is sent until you submit it yourself.

## Contributing

Bug reports, ideas and pull requests are welcome. In Muted, **Settings → Help and
checks → Report a problem** opens a bug report with your setup filled in. For questions, use
[Discussions](https://github.com/yyyutakaaa/Muted/discussions).

To build it yourself:

```powershell
dotnet build .\Muted.sln -c Release
dotnet test .\Muted.sln -c Release
```

See [CONTRIBUTING.md](CONTRIBUTING.md) for the details, and
[SECURITY.md](SECURITY.md) to report a security problem privately.

## Support

Muted is free and always will be. If it's useful to you, a coffee helps keep
it maintained: [buymeacoffee.com/yyyutakaaa](https://www.buymeacoffee.com/yyyutakaaa).

## License

Muted is open source under the [MIT License](LICENSE). Use it wherever you
talk: at home, in calls for your work and on a stream you earn money with. You
can read the code, change it and share it, as long as the copyright notice and
the license stay with it.

The 0.10.0 betas carried the PolyForm Noncommercial License. Every release from
here on is MIT again, like 0.9.1 and everything before it.

RNNoise (BSD-3-Clause), DPDFNet (Apache-2.0), NAudio (MIT) and the other components
keep their own licenses, see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and the
`licenses` folder.
