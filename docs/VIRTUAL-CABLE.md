# Setting up a virtual audio cable

A normal Windows app can't publish a new microphone. Muted sends your cleaned
voice to the playback side of a signed virtual cable that you have installed,
and your call app uses the cable's recording side as its microphone.

## VB-CABLE

The quick way: open **Settings → Connect your call app** in Muted and choose **Get
VB-CABLE**. Muted opens the site, sees when the ZIP is in your Downloads folder, checks
who signed the setup and starts it.

By hand:

1. Download the current package from the official
   [VB-CABLE page](https://vb-audio.com/Cable/).
2. Extract the whole archive and run the x64 setup as administrator.
3. Restart Windows if the installer asks for it, or if the cable does not show up.

Then:

1. In Muted, choose your real microphone. Muted finds `CABLE Input` by itself; you can
   change it under **Settings → Devices**.
2. Press **Start**.
3. In Discord, Teams, Zoom or your game, select `CABLE Output` or `CABLE Out 16ch` as the
   microphone. Leave the call app's output on your headset or speakers.

## The 48 kHz requirement

Muted processes audio at 48 kHz. Set both ends of the cable to 48,000 Hz in
Windows: **Settings → System → Sound → More sound settings**, then open the
cable on the **Playback** and on the **Recording** tab, **Properties →
Advanced**. The check under **Settings → Help and checks** tells you when a
device runs at another rate.

If you use echo cancellation, the output you listen on has to run at 48 kHz
too.

## Tips

- Turn off your call app's own noise suppression first. Two suppressors on top
  of each other can make your voice pump or sound distorted.
- If the other side hears themselves through your speakers, switch on
  **Take my speakers out of my microphone** under Adjust sound and choose the speakers you
  listen to.

## Troubleshooting

- Check **Settings → Privacy & security → Microphone** and allow desktop apps
  to use the microphone.
- Restart your call app if you installed the cable after starting it.
- Muted only starts into a virtual cable. That stops it from feeding your own
  sound back into your microphone when a saved cable is missing and Windows
  falls back to your speakers. It knows VB-CABLE, VoiceMeeter, Virtual Audio
  Cable and SteelSeries Sonar by name. For any other cable, pick it under
  **Settings → Devices → Virtual cable** and turn on **This is my virtual
  cable**.
- If your microphone drops out, Muted keeps trying to reconnect and tells you
  from the tray when it stops and when it is back.
- Settings are stored in `%LOCALAPPDATA%\Muted\settings.json`. **Settings →
  Help and checks → Start over** puts everything back.
- Errors are logged to `%LOCALAPPDATA%\Muted\Muted.log`.
- Still stuck? Use **Settings → Help and checks → Report a problem**, or ask in
  [Discussions](https://github.com/yyyutakaaa/Muted/discussions).

The cable driver is not bundled with Muted and falls under its vendor's
license terms.
