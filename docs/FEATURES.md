# Features

A tour of what Muted does and where to find it. For setup, start with the
[README](../README.md#getting-started) and the [virtual cable guide](VIRTUAL-CABLE.md).

## The audio path

```text
physical microphone
  → WASAPI shared mode (48 kHz mono)
  → optional: take the sound of your speakers out
  → boost and optional rumble filter
  → AI cleaner of the mode you chose, with RNNoise as the safety net
  → Meeting only: take out one other voice
  → optional voice gate and warm voice
  → loudness: one goal, slow and only while you talk
  → optional shout guard (looks 20 ms ahead), limiter
  → drift correction
  → playback side of a virtual audio cable
  → recording side of that cable in Discord / your call app / game
```

## Where things are

- **Home** shows what Muted does right now, in two circles. Blue is your microphone and
  orange is what others get. Where they overlap is Muted, so with the filter off they
  stand apart. Their edges move in waves when you talk and are round when it is quiet.
  When you mute, the orange circle breaks in two. The blue one still moves, and the
  crack moves with your voice too.
  Below the circles are Mute and the three modes.
- **Adjust sound** is about how you sound: echo, noise, loudness, the voice test,
  Tune to my voice and Clean what you hear. **Expert**, at the bottom, has every
  separate step.
- **Settings** is about the app: devices, your call app, shortcuts, profiles, how it
  starts, the tray, how it looks, updates and help.

The arrow at the top, or Esc, goes back to where you came from.

After an update that brings a new tour, Muted offers a short one of what you use most. The
question mark in the title bar starts it again, or explains the page you choose. The square next to the
cross opens the small window.

## Game, Everyday and Meeting

You choose a mode on Home. It decides which AI model cleans your microphone.

- **Game** uses DPDFNet 2. It is light, so the game keeps the processor.
- **Everyday** uses DPDFNet 8, the best one for a single voice. It takes out noise,
  keyboards and room echo. This is where you start.
- **Meeting** is Everyday plus a second model, VoxLock, that takes out one other
  person talking in the room. It needs a download of about 110 MB and a short
  recording of your voice, once. It is too heavy next to a game.

Changing the mode keeps the sound going: the new model loads in the background and
fades in when it is ready. If a model can't run on your PC, RNNoise does the work and
Home says so. The models add 50 ms of delay, and Meeting 100 ms more.

DPDFNet runs on Ceva's own small C runtime instead of ONNX Runtime. On a build
machine Everyday takes about 1.5 ms of every 10 ms on one core. The audio threads ask
Windows for priority over other programs. When your PC is still too busy, Muted fades to
something lighter, says so, and goes back by itself.

### Minimal mode

**Settings → Minimal mode** is for a PC that can hardly keep up. It keeps what you need in a
call: noise removal, one loudness, mute, shortcuts, the voice test and the small window.

- Game cleans with RNNoise alone, the lightest Muted has. Everyday uses DPDFNet 2.
- Meeting is grey and can't be chosen.
- Remove echo, Only my voice, warm voice, the shout guard, Hear yourself, Clean what you
  hear, profiles, Expert and the in-game indicator are off, and their settings are hidden.
- The circles stand still. They still show whether you are live or muted.

Muted asks first and then restarts, so nobody hears you for a few seconds. If you were
muted, you still are after it. Your other settings stay saved, and come back when you
switch Minimal mode off.

### What Meeting does and does not do

The second model only works while someone else is around. Muted compares each voice
with yours; after another voice was heard twice in a row it switches the model on, and
half a minute without that voice switches it off again. When it takes away your own
voice, it steps back.

It works for one other person, and best when that person sounds different from you.
Two similar voices, two people at once, or a TV with music still come through in part.
In a loud room with a lot of echo it can weaken your own voice for a moment. Record a
test before an important call.

### Everything else about noise

With **Keep a little of the room** on, the default, the untouched signal comes back
30 dB down: a faint room instead of dead silence. **Only my voice** turns your
microphone down by 12 dB while someone else talks and you don't, also in Game and
Everyday. In Expert you can switch the AI cleaner off for a very slow PC; RNNoise then
cleans alone.

Hard keyboard clicks during speech can still partly leak through. That is a limit of
the models, not a bug.

## Loudness

There is one goal instead of three volume knobs. **Keep me equally loud** turns you up
when you are quiet and down when you are loud, slowly and only while you talk, towards
the goal you set. The bar under Adjust sound shows where you are, with the good zone
marked. The limiter behind it keeps peaks from crackling.

**Shout guard** cuts the output when you get too loud, so friends are spared an
earful. It silences by default, or turns a shout down 20 dB. It looks at the input
20 ms ahead and is closed before the first loud sample, then holds for 400 ms and fades
back in over 150 ms.

## Which app is listening

**Connect your call app** names the apps that record from your cable: *Discord is
listening*. When no app does, Home says *No app listening* and links to that page.
Muted reads this from Windows' list of audio sessions; it cannot see what those apps do
with the sound. It also warns when your microphone runs at a low quality, which happens
with most Bluetooth headsets as soon as their microphone is on.

## Installing VB-CABLE

**Settings → Connect your call app** helps you install VB-CABLE. It opens the site of
VB-Audio, waits until the ZIP is in your Downloads folder, unpacks it and checks with
Windows who signed the setup. Only when that signature is good does it offer to start
the setup, and Windows asks for permission first. Without a good signature it opens the
folder and leaves the rest to you. Muted never downloads the cable itself.

## Voice tools

### Tune to my voice

**Tune to my voice**, under Adjust sound, is a guided calibration. The first time it
downloads about 95 MB of speech models. It asks you to stay quiet for four seconds, read
a sentence aloud and then say one thing loudly. Whisper tiny.en listens on your PC and
shows what it heard, so the sentence is in English. Each step ends as soon as you are
done. Nothing is uploaded.

From that Muted sets the rumble filter, the shout limit, the loudness and the warm
voice. It turns the microphone down when it is too hot (normal peaks above -3 dBFS) and
never boosts it: when quiet speech needs more, it says how much to raise the microphone in
the Windows sound settings. The result plays straight away; **Keep** or **Undo**.

The calibration also learns how your voice sounds, for Only my voice and Meeting. That
is a list of 512 numbers, made by WeSpeaker's CAM++ model and stored in your settings.
Meeting keeps a recording of a few seconds next to it, `voice-sample.wav`, because its
model needs real sound. **Forget my voice** deletes both.

### Warm voice

A fuller, closer sound with one slider; Expert has the five parts of it. It runs on the
cleaned voice and adds 0.3 ms.

### Voice test

**Record a test** on Home records what others hear, up to two minutes, until you stop.
You can play it, scrub through it, go back 10 seconds, delete it and save it as WAV.
**Before and after in one file** saves the same moment twice: first without Muted, then
with it. **File for a bug report** has the microphone and what was sent next to each
other. Your microphone is muted during playback, so nothing loops. A test stays in memory
until you delete it or close Muted; only Save writes a file.

### Profiles

A profile is your devices and your sound under one name. Switching keeps the sound
going, unless the other profile uses other devices. **Switch by itself** uses a profile
while a program runs, for example Game while `valorant` runs, and puts the old one back
when it closes. You can import and export profiles as JSON. Device names are left out of
the file, and there is room for 20.

## Clean what you hear

The same RNNoise model can clean other people's audio: their fans, keyboards
and traffic. Muted can't sit between your call app and your headphones on its
own, so this takes a second virtual cable (VB-CABLE A+B, or Voicemeeter):

1. In Discord or Teams, set the **output** device to the second cable's
   playback side, for example `CABLE-A Input`.
2. In Muted, under **Adjust sound → Clean what you hear**, pick that cable's recording side (`CABLE-A Output`)
   to listen to, and your headphones to play on.
3. Switch it on. The strength slider mixes in some of the original if you want
   it less strict.

This runs separately from your microphone, in mono, and adds about 20 ms.

## Tray, overlay and sounds

The tray icon has the same two circles as Home. The right one is broken while you are
muted, and two grey rings mean that Muted is stopped. Its menu can start and stop,
mute, change the mode or the profile, and open the small window.

**Settings → Tray, overlay and sounds → In-game indicator** puts the circles and
*Live* or *Muted* on top of every window while Muted runs. They move with your voice and
stand still while it is quiet. Clicks go through them. You choose the place and
the size. Exclusive
full-screen games draw over all windows, so use borderless or windowed mode to see it.
There are also optional sounds for push to talk, and a reminder when you keep talking
while muted.

## Stream Deck, OBS and scripts

Start `Muted.exe` with a command and it is passed to the copy that is already
running, without opening a window. Point a Stream Deck *Open* action, an OBS
hotkey script or AutoHotkey at it:

```text
Muted.exe --toggle-mute        Muted.exe --mute / --unmute
Muted.exe --toggle             start or stop audio (also --start, --stop)
Muted.exe --toggle-suppression Muted.exe --toggle-overlay
Muted.exe --toggle-listening   Muted.exe --profile "Gaming"
Muted.exe --show
```

Commands only reach a copy run by the same Windows user.

## Speakers instead of a headset

Noise removal has no idea what your speakers play, so on its own it cannot stop the
other side from hearing themselves. **Adjust sound → Remove echo** can.

Switch it on and choose the speakers you listen to. Muted takes a loopback of that
device and learns, in about a second of sound, how it travels through the room into your
microphone, then subtracts it. The tail covers 200 ms. Learning stops while you talk over
the other side, because a filter that adapts to your own voice would subtract that too.

The speakers have to run at 48 kHz; the check under Help says so if they don't. Move them
or change their volume and it learns again. What is left, mostly distortion of the
speakers, is pushed down by **Leftover echo** in Expert; lower that if you sound chopped
when both of you talk. On headphones there is no echo to remove.

## Automatic updates

Installed copies check the latest published GitHub release in the background
when Muted starts, and every six hours while it runs. If a newer version exists
at startup, Muted asks before it downloads anything: install now, remind me
later, or skip this version. A version found while Muted is running is only
announced with a notice from the tray, so no window opens in the middle of a
call; **Settings → Updates** installs it. A skipped
version stays quiet in the background but still shows up when you press
**Check for updates** yourself. After approval it downloads the installer and
its SHA-256 checksum, checks it, installs silently, and restarts on the new
version. The **Beta** channel in Settings also offers prereleases. Portable ZIP
copies do not install updates.

## And the rest

- Your microphone comes back by itself when a device disappears during a call. The tray
  tells you, and you stay muted if you were.
- Muted can follow the Windows default microphone.
- Clock drift between your microphone and the cable is corrected sample by sample, so
  long calls stay in sync.
- The window follows light and dark in Windows, and contrast themes. The purple in
  the middle can take the Windows accent colour. With animations off in Windows the
  circles stay round, and a ring shows that you talk.
- **Settings → Help and checks** looks at the cable, sample rates, your microphone, the
  speed and dropouts, and copies the result for a bug report.
- Settings are in `%LOCALAPPDATA%\Muted\settings.json`, with a copy of the last ones that
  loaded in `settings.backup.json`. Errors go to `Muted.log` in the same folder.
- There is no account, no cloud and no telemetry.
