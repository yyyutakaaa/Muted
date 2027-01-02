# Changelog

All notable changes to Muted are listed here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/).

When you cut a release, move the entries under **Unreleased** into a new section
named after the version, for example `## [0.9.0] - 2026-11-20`. The release
workflow puts that section at the top of the GitHub release notes.

## [Unreleased]

## [1.0.1] - 2027-01-02

### Added

- You can choose how big Live or Muted is over your game, from half to one and a half times
  the normal size. It is under Settings, Tray, overlay and sounds.

## [1.0.0] - 2027-01-01

This is everything that changed since 0.9.1. If you have 0.9.1, Muted offers the update by
itself and your settings and profiles come along.

### Added

- **Game, Everyday and Meeting.** You choose what you use Muted for, and Muted picks the
  model. Game leaves the processor to your game, and Everyday sounds best.
- **Meeting takes out one other person in the room.** It downloads its models once, about
  110 MB, and asks you to read a short text so it knows your voice. It is too heavy next to
  a game, and two voices that sound alike are still hard for it. Record a test first.
- **Only my voice** turns your microphone down while someone else talks and you don't.
- **Tune to my voice follows what you read**, with speech recognition that runs on your own
  PC. The models for it are downloaded the first time, about 95 MB.
- **Minimal mode, for a PC that can hardly keep up.** It uses the lightest models and turns
  off the extras. You find it at the bottom of Settings, and Muted restarts for it.
- A mute button on Home.
- Home names the app that is listening, and helps you when there is none.
- Muted helps you install VB-CABLE, and you can use a virtual cable that it doesn't know.
- A warning when your microphone runs at a low quality, as most Bluetooth headsets do.
- A short tour of Muted. The question mark in the title bar starts it again.

### Changed

- **A new window.** Blue is your microphone, orange is what others get, and Muted is where
  the two circles overlap. They wave when you talk, and the orange one breaks in two when
  you mute. The tray icon, the small window and the indicator over your game show the same.
- **Settings are easier to find.** How you sound is under Adjust sound, and the app itself is
  under Settings. Hold the pointer still on a setting to read what it does.
- **One goal for loudness** keeps you equally loud. If you had set your own levels, they stay.
- **The best model is about five times lighter**, so Everyday can use it.
- When your PC is too busy, Muted fades to something lighter instead of leaving gaps.
- The first word after a pause is no longer cut off.
- Muted looks for updates every six hours while it runs, and only tells you with a notice.
- Muted runs on .NET 10, which is inside the download.

### Fixed

- **Muted keeps trying when your microphone drops out**, and comes back to the one you chose.
  It used to give up after about a minute.
- It never takes the virtual cable as its microphone any more.
- You stay muted when you switch profiles or when your microphone comes back.
- Loud speech no longer crackles, and a busy game causes fewer gaps.
- Push to talk no longer stays open when you lock your PC while you talk.
- A damaged settings file no longer costs you your setup. Muted goes back to a copy.

### Removed

- The Classic model, DeepFilterNet3. Game is better and lighter.
- The voice presets. Presets that you used stay as a profile.

## [1.0.0-30101] - 2027-01-01

Beta 3 of 1.0.0.

### Added

- **Minimal mode, for a PC that can hardly keep up.** Switch it on at the bottom of Settings.
  Muted then uses its lightest models, the circles stand still, and echo removal, profiles,
  the in-game indicator and the other extras are off. Noise removal, loudness, mute, shortcuts
  and the voice test still work. Meeting is grey and tells you why. Muted restarts when you
  switch and remembers how you had everything.

## [1.0.0-20101] - 2027-01-01

Beta 2 of 1.0.0.

### Changed

- **Mute breaks the orange circle in two.** The halves jump apart and spring back to a narrow
  crack, which moves with your voice. When you unmute they snap together. The small window
  and the tray icon show the crack too.
- **The indicator over your game is larger and moves.** Its circles wave when you talk and
  break when you mute. While it is quiet it draws nothing.
- The installer shows the two circles too.

### Fixed

- **The old icon no longer comes back after an update.** Windows keeps the icon of a program
  it has shown before. The Start menu, the desktop and the list of apps now use a file with
  the new one, and the installer asks Windows to draw its icons again.

## [1.0.0-10101] - 2027-01-01

Beta 1 of 1.0.0, to test what becomes the first 1.0. It replaces 0.12.0, which only came
out as betas.

### Added

- **A short tour of Muted.** After this update Muted offers to show you what you use most, in
  seven cards. You can skip it at any point. If you are new, it comes after you set Muted up.
- **A question mark in the title bar.** It starts the tour again, or explains the page you
  choose.

### Changed

- The window has one size. Where the maximize button was, a button now opens the small window.
- **Settings and Adjust sound are quiet now.** Every setting has a tile of its own, and the
  explanation only comes up when you hold the pointer still on it for a moment. With the
  keyboard it comes up on the setting you are at.
- Some settings have a shorter name. "Take my speakers out of my microphone" is now
  **Remove echo**, and "Draw my voice in the Windows accent colour" is **Use my Windows
  colour**.

## [0.12.0-30101] - 2027-01-01

Beta 3 of 0.12.0.

### Changed

- The circles move as smoothly as your screen can show, also at 144 Hz and above.

### Fixed

- Stop slides the circles apart instead of making them jump.

## [0.12.0-20101] - 2027-01-01

Beta 2 of 0.12.0. The window gets a new look.

### Changed

- **Home shows two circles instead of a table.** Blue is your microphone, orange is what
  others get, and Muted is where they overlap. They move in waves when you talk, and the
  orange one turns purple when you mute. With noise removal off they stand apart.
- Home only says more when something needs you. The microphone picker is under Settings,
  Devices, and the loudness bar and the noise reading are under Adjust sound.
- A new icon, and the same circles in the tray, the small window and the indicator over
  your game.
- New colours for light and dark, and round buttons without an edge.

## [0.12.0-11223] - 2026-12-23

Beta 1 of 0.12.0. A new window, three modes instead of a list of models, and a mode for
meetings.

### Added

- **Game, Everyday and Meeting.** You choose what you use Muted for, not a model. Game is
  light, Everyday sounds best.
- **Meeting takes out one other person in the room.** It downloads its models once, about
  110 MB, and asks you to read a short text so it knows your voice. It only works while
  someone else is around and is too heavy next to a game. Two voices that sound alike are
  still hard for it, and in a loud room with a lot of echo it can weaken your own voice
  for a moment, so record a test first.
- **Home shows what is sent**: the last five seconds of your microphone, with what others
  get right under it.
- **Home names the app that is listening**, and helps you when there is none.
- **Muted helps you install VB-CABLE.** It opens the site, sees when the download is there,
  checks who signed the setup and starts it when you say so.
- A warning when your microphone runs at a low quality, as most Bluetooth headsets do.
- The mode is in the tray menu too.
- The window follows the contrast themes of Windows.

### Changed

- **A new window**: Home, Adjust sound and Settings, with everything for experts on one
  page. New typefaces, plain greys, and violet only for your voice.
- **The best model is about five times lighter.** DPDFNet 8, which was called Maximum, now
  takes about 1.5 ms of every 10 ms on one core of our build machine. That is why Everyday
  uses it.
- **One goal for loudness.** Muted keeps you equally loud. If you had set your own levels,
  it leaves them alone.
- Sound goes before other programs in Windows, so a busy game crackles less.
- When your PC is too busy, Muted fades to something lighter instead of leaving gaps.
- Switching profiles keeps the sound going, unless the other profile uses other devices.
- **The installer is almost half the size**, 93 MB instead of 168 MB. The models for Tune to
  my voice are downloaded when you use it, about 95 MB.
- Your settings and profiles come along. A profile called Gaming becomes Game, everything
  else becomes Everyday, and the voice gate starts switched off because the models already
  do its work.

### Removed

- The Classic model, DeepFilterNet3. The new Game mode is better and lighter.
- Keep tuning while I talk. The loudness goal does that now.
- The voice presets. Presets that you used stay as a profile.

## [0.11.0-41223] - 2026-12-23

Beta 4 of 0.11.0.

### Added

- **A mute button on Home.** Until now you could only mute from the tray, the
  compact window, the overlay or with a shortcut.
- When noise removal is off, Home says so and has a button to turn it back on.

### Changed

- **Studio Voice starts with Balanced** instead of Classic. It removes more of
  the noise that sits in the same band as your voice. If you are using Classic
  now, you keep it.
- Natural room tone is quieter: 30 dB down instead of 20 dB, so less of the
  noise comes back.
- Turning Studio Voice on also turns noise removal on, because without it Studio
  Voice did nothing.
- The Meeting preset only switches echo cancellation on when you listen on
  speakers, and says what it did.

### Fixed

- **You stay muted.** Switching profiles, reconnecting or returning to your own
  microphone could unmute you.
- **Home no longer says "Cleaning your mic" while noise removal is off.**
- When another microphone takes over for the one you unplugged, Muted says so
  instead of "Your microphone is back", and says whether you are still muted.
- Push to talk no longer stays open when Windows misses that you let go of the
  key, for example when you lock your PC while you talk.
- When Muted can't start together with Windows, it says so and keeps trying.
  After an outage it also remembers that it should be running.
- **Loud speech no longer crackles.** Peaks were cut off before they reached the
  limiter; now the limiter turns them down.
- Echo cancellation gets the sound of your speakers on time. It came in lumps of
  50 ms, often later than the echo itself.
- The voice gate no longer cuts words off in noise. It ignored the hold time you
  set as soon as Studio Voice doubted.
- Studio Voice also works on a PC without the Visual C++ runtime. The installer
  now brings the files it needs.
- ONNX Runtime, which runs the AI models, no longer reports usage through
  Windows telemetry.
- The standard noise removal needs less of your processor. RNNoise ran on a copy
  of its weights that is only meant for debugging.
- The updater accepts installers up to 500 MB, so a bigger version can never
  leave you stuck on an old one.

## [0.11.0-31201] - 2026-12-01

Beta 3 of 0.11.0.

### Fixed

- The notice that your microphone stopped now also comes when Windows only
  takes the device away, for example when you switch it off in the sound
  settings. Before, Muted went to Reconnecting without a word.
- While it waits for an unplugged microphone, Muted says that the microphone is
  not connected, instead of "Windows did not report any usable audio devices".
- A copy that starts while its microphone or cable is missing now waits for it
  and starts by itself, like after an outage, instead of staying stopped.

## [0.11.0-21201] - 2026-12-01

Beta 2 of 0.11.0.

### Fixed

- **Muted no longer takes the virtual cable as its microphone.** When your
  microphone was unplugged or switched off, Windows made the cable the default
  and Muted switched to it, so it listened to its own output and never went back.
  Muted now only stands in with another real microphone, waits when there is
  none, and returns to the microphone you chose as soon as it is back.

## [0.11.0-11201] - 2026-12-01

Beta 1 of 0.11.0, for testing before the stable release.

### Added

- **A cable Muted does not know can be used.** Muted only started into an output
  whose name it knew, such as VB-CABLE or VoiceMeeter. With any other virtual
  cable there was no way in. Settings, Devices now shows "This is my virtual
  cable" for an output Muted does not know; turn it on and Muted uses it.
- **A close button and Quit.** The window has a close button next to Settings,
  and Settings, Startup has a Quit row. Before, the only way to quit was the
  tray menu.
- Muted looks for updates every six hours while it runs, not only when it
  starts. It tells you with a notice from the tray and does not open a window in
  the middle of a call.
- Uninstalling asks to close Muted when it is still running, turns off starting
  with Windows, removes the downloaded update installers and offers to remove
  your settings.

### Changed

- **"Keep tuning while I talk" is off unless you turn it on.** It was on for
  everyone and changed the microphone level and the voice gate by itself. If you
  already use Muted, your setting stays as it is. Its description now says what
  it does: it can turn the microphone down and back up, and it saves what it
  changes.
- **Muted runs on .NET 10.** .NET 9, which the earlier versions carried inside
  them, stopped getting security fixes in November 2026. Nothing changes in how
  you install or use Muted; the runtime is still inside the installer and the
  zip.
- **Starting with Windows is one switch.** The box in the installer and the
  setting in the app were two separate things that did not know about each
  other. The installer now sets the same switch as Settings, Startup, and an
  update never changes it. A shortcut from an earlier install is taken over.
- **Muted is MIT licensed again.** The 0.10.0 betas carried the PolyForm
  Noncommercial License, which left open whether you could use Muted in a call
  for your work or on a stream you earn money with. You can. Every release from
  here on is MIT, like 0.9.1 and everything before it.
- The license is now part of every copy, as LICENSE.txt in the installation
  folder and in the portable zip. About pointed to a file that was not there.

### Fixed

- **Muted no longer gives up on a lost microphone.** Reconnecting stopped after six
  attempts, about a minute, and never started again, even when the microphone came
  back. It now keeps trying, quickly at first and then every 30 seconds, until the
  device is back or you stop it. While it is reconnecting, the power button stops
  the attempts.
- **You are told when your microphone drops out.** A notice from the tray says the
  microphone stopped and that Muted is reconnecting, and another one says it is
  back. Before, Muted in the tray went silent without a word. A copy that starts
  with Windows and finds its microphone or cable missing says so too.
- A restart Muted does itself, for a profile or a new default microphone, is
  retried when it fails instead of leaving Muted stopped.
- **A damaged settings file no longer costs you your setup.** Muted keeps a copy
  of the last settings that loaded, as settings.backup.json, and goes back to it
  when settings.json cannot be read. The damaged file is kept as
  settings.damaged.json, and Muted tells you what happened.
- An unexpected error in the window no longer closes Muted and cuts your
  microphone. Muted says where the log is and keeps running; only a run of errors
  still closes it.
- The report from Check setup names the full version, such as 0.10.0-51201,
  instead of only 0.10.0.
- The Scoop and winget manifests named the PolyForm license for versions 0.9.1
  and 0.8.0, which were released under MIT.

## [0.10.0-51201] - 2026-12-01

Beta 5. From now on a beta is named with a code: the beta number, then the day
as MMDD. 51201 is beta 5 from 1 December.

### Fixed

- Releases no longer fail at random on the speech-quality test. Its scores depend on
  the processor of the build machine, and the allowed drop in voice quality is now
  0.15 instead of 0.05, just above the largest drop measured across machines.

- Beta updates are offered again. A beta of the same version, such as beta4 for
  someone on beta3, was always seen as older, because the running build counts
  four version numbers and a release tag three. From this version on, the next
  beta is found. Copies on beta1 to beta4 have to install this one by hand.

## [0.10.0-beta4] - 2026-12-01

### Changed

- Less text on the home screen. While Muted runs, the headline is enough: the
  line about the cable and the note under the microphone are gone. Why the
  microphone cannot be changed is in its tooltip again.
  Before setup, one line says what to do next, with a Set up devices button,
  instead of the same advice twice.
- The rest of the app got the same pass. Every margin and padding sits on one
  4 px grid, all motion uses one easing curve without the springy overshoot,
  and short one-line captions end without a period.
- The compact window shows only the waveform; the level meter under it showed
  the same thing.
- This beta also checks that 0.10.0-beta3 finds a newer beta on its own and
  installs it. Beta1 and beta2 compared only the version numbers, so they never
  offered beta3; install beta3 once by hand to get betas again.

## [0.10.0-beta3] - 2026-11-28

### Changed

- **The home screen says what Muted is doing.** The big line reads Cleaning your
  mic, Stopped, Your mic is muted or Choose your devices instead of a slogan, and
  the line under it says where your voice goes or what to do next.
- **Calmer while it runs.** The rings around the power button, the pulsing dot
  and the zoom on hover are gone; the lit ring and the live waveform show that
  Muted is on. Pages fade in once instead of piece by piece.
- **Every setting has one place.** Noise removal, its switch and how much it
  removes, is all on one card under Advanced > Sound; the card under Processing is
  gone. Where you hear yourself (voice tests, Hear yourself, the push-to-talk
  clicks) is now Headphones or speakers under Settings > Devices instead of hidden
  in the voice test.
- The tray menu uses the app's own words: Start processing, Noise removal and
  Compact window.
- When the microphone picker is locked, the reason is on the screen instead of in
  a tooltip.
- The setup check shows a check, a warning sign or a cross with each result, so it
  reads without colour. Its results, the shortcuts and the automatic-profile rules
  are plain rows instead of boxes inside a card.
- The voice gate description no longer says it goes completely silent; it turns
  the room down.
- Reset everything is drawn in the danger colour, and the version in the corner is
  easier to read.
- **The first word after a pause is no longer cut off.** The voice gate used to
  open only when both RNNoise and Studio Voice were sure, which meant it opened
  after the word had arrived. It now opens on RNNoise, which hears the word 40 to
  50 ms before it reaches the gate, and stays open while Studio Voice confirms it.
  A click that Studio Voice never confirms closes it again after 80 ms. Measured on
  speech after five seconds of fan noise, the first 60 ms of the word went from
  7% (Maximum), 22% (Balanced) and 26% (Classic) through to all of it.
- **Natural room tone**, on by default: under Studio Voice the room comes back
  20 dB down instead of dead silence, and the voice gate then only turns it down
  another 10 dB between words, so the room stays audible. Voices keep more detail
  and nobody wonders whether you dropped out. In a quiet room there is little to
  hear. It can be turned off under Advanced > Sound, which also brings back the
  deeper 30 dB gate.
- A closed voice gate turns the sound down by 30 dB instead of muting it, and it
  fades out over 50 ms instead of snapping shut.
- Only my voice turns another voice down by 12 dB instead of 30, so a wrong guess
  never makes you disappear.
- The setup guide now names what to switch off in Discord and Teams: their own
  noise suppression (Krisp), echo cancellation and automatic gain control.
- Behind the scenes: a quality harness runs every setup through the real models,
  then through Opus as Discord sends it, and scores it with Microsoft's DNSMOS. It
  fails the build when a change makes the voice sound worse. With the new gate and
  room tone, DNSMOS rates the voice higher for every Studio Voice model.

### Fixed

- The beta channel never offered a newer beta of the same version, such as
  0.10.0-beta2 to someone on 0.10.0-beta1, because it compared only the
  numbers. It now reads the beta number too, so beta1 < beta2 < the release
  itself. This works from beta2 on: earlier copies did not know they were a beta.
  The update dialog and the "skip this version" choice use the full name, so
  skipping one beta no longer skips the next.

## [0.10.0-beta2] - 2026-11-08

### Added

- The version in the corner of the window now says whether it is a Beta or a
  Stable release, and which build it is: the first 7 characters of the commit
  it was built from, such as "Beta · c6bd6a6". About shows the same.

## [0.10.0-beta1] - 2026-11-08

### Added

- **Tune to my voice listens to what you say.** Whisper tiny.en runs on your PC
  and follows the sentence while you read it. As soon as the end is heard, the
  calibration moves on to the loud phrase, and it finishes when you have said
  that. No more waiting for a timer. What it heard shows under the sentence. If
  speech recognition cannot run, a pause after enough speech ends a step, and
  every step still has a time limit.
- **Only my voice**, under Advanced > Your voice. Tune to my voice now also
  learns how your voice sounds. With Only my voice on, Muted holds other voices
  back, like someone talking behind you or the TV, while you are not talking.
  A slider sets how strict it is, and Forget my voice deletes what it learned.
  When you and someone else talk at the same time, part of the other voice can
  still come through. The check runs in the background with WeSpeaker's CAM++
  model and never on the audio thread. When it is unsure, it lets the sound
  through.
- The installer is about 90 MB bigger because of the two speech models.

### Changed

- Muted is now source available under the PolyForm Noncommercial License 1.0.0
  instead of MIT. You can still read the code and use Muted for yourself.
  Commercial use needs permission. Versions up to and including 0.9.1 stay MIT.
- Advanced and Settings are reorganised, so every setting is in exactly one
  place. Advanced is how you sound: Sound, Your voice and Processing, then Voice
  test, Profiles, What you hear and Shortcuts. Fine-tune is gone; its controls
  and their "i" cards are on Processing, which also no longer hides half of the
  chain. Settings is the app itself, with the same menu on the left as Advanced:
  Devices, Startup, Indicators, Appearance, Updates, Help and About. Session
  statistics moved to the setup check.
- The cards under Processing fold shut, so the page is a short list until you
  open a card. A card keeps its on/off switch in its header; Levels and Buffer
  size say what they are set to. Noise removal and echo cancellation start open,
  and cards stay the way you leave them while Muted runs.
- The big Start processing button under the Advanced menu is now a quiet status
  line, such as "Stopped · Start". Clicking the logo goes back home from any
  page; right-click it for the window menu.
- Noise removal strength lives in one place, under Sound, with a Fine-tune
  slider below Gentle, Balanced and Strong. Processing links there instead of
  repeating it.
- The light theme is easier to read. Cards were white on an almost white page;
  the page is now grey-violet so every card stands out, and secondary text,
  borders, warnings and switches that are off are clearly darker. Secondary
  text is at least 7:1 against what it sits on.

### Fixed

- Studio Voice Maximum crackled while a heavy game such as Fortnite used the
  processor. Measured with every core busy, about one frame in five came too
  late. Maximum now steps down to Balanced by itself when frames come late or
  the output runs dry, and goes back to Maximum after a minute with room to
  spare. If the game is still running, it waits twice as long before the next
  try. The switch crossfades, so it is not heard. It can be turned off under
  Advanced > Sound with "Step down when the PC is busy".
- With Studio Voice on, Muted keeps 20 ms more audio in reserve, so one late
  frame no longer becomes a gap.

## [0.9.1] - 2026-11-08

### Added

- The version number now shows in the bottom right corner of the window, on
  every page.

### Changed

- New screenshots in the README and on the website.

### Removed

- The SignPath code signing policy and the optional signing step in the
  release workflow, because the SignPath Foundation application was not
  approved. Installers are not code signed, so Windows SmartScreen may warn
  when you run one.

## [0.9.0] - 2026-11-08

### Added

- **Studio Voice**: AI noise removal that also removes room echo, switchable on
  the home screen and under Advanced > Sound. Pick one of three models:
  **Classic** (DeepFilterNet3, the lightest), **Balanced** (DPDFNet 2) or
  **Maximum** (DPDFNet 8). The two DPDFNet models use dual-path recurrent blocks,
  which also remove noise that sits in the same frequency band as your voice.
  - Studio Voice takes over noise removal completely: nothing of the noisy
    original is mixed back in, and Gentle, Balanced and Strong step aside while
    it is on. It only removes noise; it never changes your gate, level,
    high-pass or limiter.
  - A model loads in the background. Until it is ready, or if it cannot run, the
    standard noise removal keeps working. Choosing another model loads it next
    to the one that is cleaning, lets it settle for 0.3 seconds and crossfades
    over 0.1 seconds, so the microphone never drops out.
  - All three models deliver the same 50 ms of delay, run on one processor
    thread and need about 2.5 ms (Classic, Balanced) or 6 ms (Maximum) of
    processing for every 10 ms of audio. The chosen model is remembered.
  - The voice gate opens only when both Studio Voice and the standard model hear
    a voice, so key and mouse clicks no longer open it.
  - If the model ever stops removing room noise, Muted restarts it by itself,
    the same state that used to need an off-and-on.
- Every slider under Advanced > Fine-tune has a small "i" next to its name.
  Hover it, or tab to it, and a card explains in plain words what the slider
  does, when it works best and what to expect. It also works while the slider
  itself is greyed out, and screen readers read the same three answers.

### Changed

- "Tune to my voice" no longer raises the microphone boost. A digital boost lifts
  the noise that is left over after the noise removal by the same amount, and
  before the noise removal loud peaks clip against the ceiling, so a quiet
  microphone used to end up at +10 dB and sound worse. The calibration now only
  turns a signal down when it is too hot. Quiet speech gets up to +6 dB of voice
  level after the noise removal (not when Automatic level is on), and when that
  is not enough it says how many dB to raise in the Windows sound settings.
  "Keep tuning while I talk" follows the same rule: it can turn the microphone
  down but never up.
- Automatic level follows your average speech level over a few seconds instead
  of reacting to every syllable, so soft word endings no longer push it up. Its
  largest boost is 12 dB instead of 15.5 dB.
- Every profile has its own name. The preset buttons (Natural, Gaming, Podcast,
  Meeting, Warm Radio) used to add a second "Meeting" or "Gaming" next to the
  default profile of the same name; now they update the profile that already
  carries the name. Saving a profile under a name that is taken adds " (2)".
  Settings from before are tidied up when Muted starts: of two profiles with the
  same name the one you are using stays, otherwise the preset one, and the
  active profile and program rules follow to the one that stayed.
- The update prompt is now a Muted window instead of a Windows message box.
  It shows the installed and new version, links to the release notes and
  shows download progress while the update installs.
- A calmer, easier-to-read look. The dark theme is less black, secondary
  text has more contrast, cards lose their outlines and the Advanced page
  drops its divider lines. The home screen title uses a heavier weight and
  Settings has less explanatory text.
- Buttons no longer keep a purple outline after a click; the focus ring only
  shows while you move through the app with the keyboard.
- Smoother motion: hover effects fade, buttons give under the cursor,
  sections slide open with a turning arrow, the home screen builds up in
  steps and the power button pulses while Muted is on.
- Checkboxes match the rest of Muted instead of the Windows default.
- The window keeps one size (780 x 880) instead of growing when you open
  Advanced and shrinking again on the home screen. Content keeps the same
  width too: room for the scrollbar is always reserved, so pages no longer
  get narrower when they are long enough to scroll.
- Advanced has a menu: Sound, Devices and Voice test, plus Fine-tune,
  Processing, Profiles & tools and Shortcuts under More. Only the chosen
  section is shown, the menu stays in place while it scrolls, and Muted
  remembers the last section you opened.

### Fixed

- The menu behind the three dots next to the preset picker showed empty boxes
  instead of text: it inherited the icon font of the button. Menus now always
  use the normal font.

## [0.8.1] - 2026-11-08

### Changed

- The installer now lists the publisher and links to the project, issues and
  releases in Windows' installed apps.
- Local builds report the current version instead of 0.5.0.
- The winget manifests point at 0.8.0.
- The README is shorter; the full feature tour moved to `docs/FEATURES.md`,
  with menu paths for the Home, Advanced and Settings pages.
- The architecture and virtual cable guides are in English; the Dutch versions
  moved to `docs/nl`.

### Fixed

- Installers from earlier updates no longer pile up in the `Updates` folder.
  Muted keeps only the installer of the version it runs and removes the rest
  at startup and before it downloads a new update.

### Added

- `CHANGELOG.md`, `CONTRIBUTING.md` and `SECURITY.md`.
- Release notes are taken from this changelog.
- A code signing policy and a privacy section in the README, linked from the
  website, for the SignPath Foundation application. Signed releases carry the
  SignPath attribution in their notes.

## [0.8.0] - 2026-10-29

### Changed

- The app is built around two pages: a simple microphone home screen and one
  Advanced page with every other setting.
- Settings are reorganised, with the voice test moved there.
- New installs start with automatic tuning and the dark theme. Existing
  settings are kept.

## [0.7.0] - 2026-10-29

### Added

- A four-step setup guide on first start.
- Clean what you hear: RNNoise on other people's audio, through a second
  virtual cable.
- Before/after recordings saved as one WAV file.
- An in-game indicator that shows whether you are live or muted.
- Automatic profiles that switch while a chosen program runs.
- Command-line commands for Stream Deck, OBS and scripts, such as
  `--toggle-mute` and `--profile`.
- Report a problem from the setup check, with the results filled in.
- Lifetime statistics.
- Install through Scoop, and winget manifests for a first submission.
- Optional code signing of the installer through SignPath.
- CI on every pull request, and a landing page on GitHub Pages.

## [0.6.0] - 2026-10-20

### Added

- Voice presets (Natural, Gaming, Podcast, Meeting, Warm Radio).
- Profile import and export as JSON.
- In-memory microphone recordings with playback and WAV export.
- Warm radio voice: warmth, proximity, smoothness, compression and
  saturation, after RNNoise.
- Shout guard, which uses the 20 ms RNNoise delay as look-ahead to catch a
  shout before its first loud sample.
- Tune to my voice: a guided 24-second calibration with Keep and Undo, and
  optional tuning while you talk.
- Tray status, audio health warnings and session statistics.

### Changed

- The main window is redesigned around a live waveform, segmented meters and
  a slide-out Advanced panel.

### Fixed

- A crash when the echo reference or monitor device was compared from the UI
  thread.
- Audio devices are released on the thread that created them.

## [0.5.1] - 2026-09-10

### Changed

- One violet palette across the app; amber and rose only for warnings and
  errors.

### Fixed

- The light theme now actually switches, also while Muted is running, and
  follows Windows by default.

## [0.5.0] - 2026-08-24

### Added

- Echo cancellation, so speakers work without a headset.
- Pages animate in, and controls react to the mouse.

### Changed

- The Audio page shows four switches; everything else moved behind an
  Advanced setting.
- The logo keeps its own colour instead of following the Windows accent.

### Fixed

- Most sound cards were refused by the echo reference format check.
- A missing style could crash the main window on open.

## [0.4.1] - 2026-08-23

### Fixed

- The level meters no longer starve the UI thread.

## [0.4.0] - 2026-08-22

### Added

- Global shortcuts for push to talk, push to mute, mute, RNNoise and
  start/stop, which keep working in full-screen games.
- Monitoring of your processed voice on a second output.
- High-pass filter, automatic level, input and output gain and a limiter.
- A hold-to-compare button that bypasses RNNoise while pressed.
- Automatic reconnect when a device disappears, and an option to follow the
  Windows default microphone.
- A live waveform, dBFS meters with peak hold, a compact always-on-top panel
  and a light theme.
- A beta update channel, and skipping a version.

### Changed

- Releases can be started from the Actions tab, and the tag is only created
  once the installer has built.

## [0.3.1] - 2026-07-14

### Added

- Muted asks before installing an update, and you can check for updates by
  hand.

## [0.3.0] - 2026-07-14

### Added

- Audio profiles, tray controls and a setup check.

## [0.2.2] - 2026-07-14

### Fixed

- Installed copies detect updates, and the version label is correct.

## [0.2.1] - 2026-07-14

### Added

- Automatic updates for installed copies, and a release workflow.

## [0.2.0] - 2026-07-12

Tagged only; there is no GitHub release for this version.

### Added

- A sponsor link.

### Fixed

- Broken icon references.

## [0.1.0] - 2026-07-12

First public preview.

### Added

- RNNoise noise suppression on your microphone, into a virtual audio cable.
- A dry/wet mix, an optional voice gate and live meters.
- Device refresh on hotplug, tray mode and autostart.
- An installer.

[Unreleased]: https://github.com/yyyutakaaa/Muted/compare/v1.0.1...HEAD
[1.0.1]: https://github.com/yyyutakaaa/Muted/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/yyyutakaaa/Muted/compare/v0.9.1...v1.0.0
[0.10.0-51201]: https://github.com/yyyutakaaa/Muted/compare/v0.10.0-beta4...v0.10.0-51201
[0.10.0-beta4]: https://github.com/yyyutakaaa/Muted/compare/v0.10.0-beta3...v0.10.0-beta4
[0.10.0-beta3]: https://github.com/yyyutakaaa/Muted/compare/v0.10.0-beta2...v0.10.0-beta3
[0.10.0-beta2]: https://github.com/yyyutakaaa/Muted/compare/v0.10.0-beta1...v0.10.0-beta2
[0.10.0-beta1]: https://github.com/yyyutakaaa/Muted/compare/v0.9.1...v0.10.0-beta1
[0.9.1]: https://github.com/yyyutakaaa/Muted/compare/v0.9.0...v0.9.1
[0.9.0]: https://github.com/yyyutakaaa/Muted/compare/v0.8.1...v0.9.0
[0.8.1]: https://github.com/yyyutakaaa/Muted/compare/v0.8.0...v0.8.1
[0.8.0]: https://github.com/yyyutakaaa/Muted/compare/v0.7.0...v0.8.0
[0.7.0]: https://github.com/yyyutakaaa/Muted/compare/v0.6.0...v0.7.0
[0.6.0]: https://github.com/yyyutakaaa/Muted/compare/v0.5.1...v0.6.0
[0.5.1]: https://github.com/yyyutakaaa/Muted/compare/v0.5.0...v0.5.1
[0.5.0]: https://github.com/yyyutakaaa/Muted/compare/v0.4.1...v0.5.0
[0.4.1]: https://github.com/yyyutakaaa/Muted/compare/v0.4.0...v0.4.1
[0.4.0]: https://github.com/yyyutakaaa/Muted/compare/v0.3.1...v0.4.0
[0.3.1]: https://github.com/yyyutakaaa/Muted/compare/v0.3.0...v0.3.1
[0.3.0]: https://github.com/yyyutakaaa/Muted/compare/v0.2.2...v0.3.0
[0.2.2]: https://github.com/yyyutakaaa/Muted/compare/v0.2.1...v0.2.2
[0.2.1]: https://github.com/yyyutakaaa/Muted/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/yyyutakaaa/Muted/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/yyyutakaaa/Muted/releases/tag/v0.1.0
