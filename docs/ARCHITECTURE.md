# Architecture

## Why a virtual cable

A desktop app can open existing capture and render endpoints through WASAPI,
but it can't publish a new microphone endpoint on its own. Discord and games
enumerate capture endpoints that audio drivers expose. A real "Muted
Microphone" would need a Windows WaveRT/AVStream driver, an administrator
install and Microsoft driver signing.

So the current version works like this:

```text
microphone capture endpoint
  → Muted user-mode DSP
  → virtual cable render endpoint
  → paired virtual cable capture endpoint
  → call app
```

That works with an existing, signed cable and keeps RNNoise entirely in user
mode.

## Realtime path

- WASAPI in shared, event-driven mode asks Windows for 48 kHz IEEE float mono.
  Shared mode converts the endpoint format when the physical microphone runs
  at another hardware format.
- The capture callback only writes into a fixed single-producer,
  single-consumer float ring buffer.
- The processing thread handles exactly 480 samples per call. It, the capture and the
  render thread register with MMCSS as *Pro Audio* (`AudioThreadPriority`), so Windows
  lets them go before a game.
- Samples are scaled from `[-1, 1]` to the 16-bit amplitude range RNNoise
  expects, and back.
- The dry path is delayed by 960 samples before the dry/wet mix. The pinned
  RNNoise build combines an overlapping analysis window with an explicitly
  delayed spectrum; an impulse measurement confirms the 20 ms.
- On start, the requested WASAPI buffer plus 20 ms of headroom is filled. After
  that the output provider keeps a small 20 ms software FIFO. After a render
  stall the consumer drops old backlog above the high-water mark, so latency
  doesn't keep growing for minutes. Underruns are filled with silence, and
  drop and underrun counters stay measurable.
- The physical capture device and the virtual render device can run on
  different clocks, so the drift corrector occasionally makes a frame 479 or
  481 samples long through linear interpolation.

## Processing chain

Per frame of 480 samples, in this order:

```text
echo cancellation (optional) → input gain → high-pass (optional)
  → [shout analysis] → RNNoise ∥ dry delay → voice cleaner (DPDFNet, Meeting)
  → voice gate (optional) → voice character (optional) → automatic level → output gain
  → shout guard (optional) → limiter → mute → drift correction → cable
```

- The voice character (`VoiceCharacter`) is a low shelf, a proximity bell and
  dip, a high shelf with a split-band de-esser, an RMS compressor with a soft
  knee and make-up gain that doesn't lift silence, and 2x oversampled
  asymmetric tanh saturation. Switched on it adds 15 samples (0.31 ms); switched
  off it is bit-exact.
- The shout guard (`ShoutGuard`) analyses the input frame before RNNoise and
  applies its gain to the processed frame. Because that is exactly the 960
  samples of RNNoise and the dry delay later, the guard gets that look-ahead for
  free: the gain is fully closed before the first sample that is too loud,
  holds for 400 ms and opens in 150 ms.
- Calibration looks at the microphone before the input gain. The audio thread copies every
  raw frame plus RNNoise's speech probability into a preallocated `CalibrationRecorder`;
  `VoiceAnalyzer` measures and advises afterwards, outside the realtime chain.
- `SpeechLevel` measures how loud the sent speech is, over the moments with speech only.
  The loudness bar and its goal use that number, not the peak.
- The high-pass is a second-order Butterworth before the delay, so dry and wet
  get the same filtering. Denormals are flushed per frame.
- Automatic level measures RMS and only adjusts while RNNoise reports speech;
  the gain ramps to its new value within the frame, without zipper noise.
- The limiter first finds the peak of the whole frame and the gain it needs, so
  the 0.97 ceiling is never exceeded. A per-sample safety covers the 1.5 ms
  attack. Automatic level, the voice character and the output gain may go above
  full scale: clipping there would leave the limiter nothing to save. The only
  clamp sits behind the limiter, for when it is off.
- The reduction figure compares the RMS before and after RNNoise; that is what
  the UI shows as "noise removed".
- An optional second render path sends the same frame to a monitor output. That
  path has its own clock and trims its own backlog; if it fails, the cable keeps
  running and the engine only reports `MonitorFaulted`.

No managed objects are allocated in the capture callback or per DSP frame. The
UI only reads atomic measurements, five times a second, and pauses that timer when no
window is visible. The circles on Home read ring buffers with one peak value per
frame: the microphone, delayed by as much as the cleaning takes, and what was sent.

A separate 5 Hz timer drives the tray speaking state and optional
notifications, also while the window is hidden. Session counters are built up
per audio frame, so window or timer delays don't affect the measured speaking
time. A session is one engine run.

Tests and diagnosis clips that you start yourself copy post-mute samples into a
preallocated buffer of at most 30 seconds. The audio thread never writes files.
Sealing the buffer prevents writes after it ends; WAV conversion and saving
happen outside the realtime chain. Playback uses a separate WASAPI render path
to a listening device and mutes the microphone output for the duration. Without
an export, a clip only lives in memory.

## The modes and their models

`SoundMode` picks the model: Game runs DPDFNet 2, Everyday DPDFNet 8, and Meeting adds
VoxLock behind DPDFNet 8. `StudioVoiceHost` loads a model in the background, crossfades
when it changes, and falls back to RNNoise when it cannot load. RNNoise always runs next
to it: its speech probability drives the voice gate and the measurements. The models add
50 ms of delay and Meeting 100 ms more; `VoiceCleaner` keeps each of these on its own
timeline, so loading or switching a model never moves the sound.

- **DPDFNet** runs on Ceva's C runtime, `dpdfnet.dll`, built from pinned source by
  `native/dpdfnet/build.py`. It does the same sums as the ONNX model; a test compares the
  two. Without AVX2, `DpdfNetOnnx` runs the light model on ONNX Runtime.
- **Too busy**: when frames keep coming late, the host fades to the lighter model or to
  RNNoise, and tries again later. A late frame never becomes a gap.
- **Minimal mode** moves every mode one model down: RNNoise alone for Game, DPDFNet 2 for
  Everyday, and no Meeting. `SuppressionOptions.Minimal` decides that. The mode is read once,
  at startup, and `App` restarts the process to change it. Settings of features that it leaves
  out are never overwritten; they are only ignored where they are used.
- **VoxLock** (`MeetingVoice`) learns from a sample of three seconds and works in pieces
  of 40 ms on its own thread. `SecondVoiceSwitch` decides when it may be heard: after
  CAM++ scored two pieces of speech in a row as somebody else, for half a minute, and not
  while it takes more than 10 dB away from a voice that is yours. Left on all the time it
  removed a quarter of the user's own speech in our recordings of echoing rooms.

Outside the realtime path, under `Speech`, Whisper tiny.en (`WhisperRecognizer`) follows
the sentence during Tune to my voice, and WeSpeaker CAM++ (`SpeakerEmbedder`,
`SpeakerVerifier`) turns a voice into 512 numbers.

Every ONNX model opens through `OnnxModel`, which switches ONNX Runtime's Windows
telemetry off first.

### Model files

The files for Game and Everyday are in the package, each with a `.sha256` next to it that
the build and the release check. The rest is a `ModelPack`: a list of names, sizes and
SHA-256 hashes compiled into the app. `ModelDownloader` downloads a pack from a release of this
repository (`models-1`) after a click, checks size and hash, and only then moves a file to
`%LOCALAPPDATA%\Muted\Models`. A release of models never changes; new files get a new
number.

## Echo cancellation

The reference is a WASAPI loopback of the render endpoint the user listens to.
Loopback taps the render mix before it leaves the device, so the reference is by
definition ahead of its own echo, and a causal filter is enough.

- The filter is a partitioned frequency-domain adaptive filter: twenty
  partitions of 480 taps, 200 ms of tail in total, using overlap-save over a
  1024-point FFT. That costs six transforms per frame instead of twenty,
  because only one partition per frame is trimmed back in the time domain.
- The step size is normalised per bin on the summed reference power across the
  whole delay line (MDF normalisation).
- Double-talk detection: once the filter is worth anything, the rule is simply
  that the microphone contains more than the filter can explain. Before there
  is a model, it falls back to Geigel. Confidence in the model is tracked
  separately with a slowly decaying peak, because the reported ERLE collapses
  the moment you speak, and a detector that believed it would train on your own
  voice at exactly the wrong time.
- What the linear filter can't model, mostly loudspeaker distortion, is
  suppressed across the band based on the ratio between the residual error and
  the estimated echo. During double talk your own voice dominates that ratio,
  so nothing happens there.
- `EventDrivenLoopbackCapture` lets Windows signal new speaker sound, about every
  10 ms. NAudio's own loopback class polls every 50 ms, and those lumps were
  often later than the echo they belonged to.
- Loopback delivers nothing while nothing plays. The reference then runs dry,
  the filter gets silence, and without excitation it doesn't adapt.
- `EchoReferenceQueue` measures how far the reference runs behind the
  microphone. More than 30 ms, or more than 10 ms during a whole second, is not
  jitter, so it skips ahead: a reference that lags describes audio older than
  the echo that needs to go. The setup report says how often that happened. Audio that both sides wait for, because the
  processing thread was held up, does not count as lag.

.NET has no FFT, so there is one in `Muted.Core.Dsp.Fft`: radix-2, in place,
with precomputed twiddles and no allocation per call.

## The window

- `App.xaml` holds every colour, font and control style once. `ThemeService` swaps the
  colours for light, dark or a Windows contrast theme. Blue is the microphone, orange is
  what goes out, and purple is Muted.
- `CirclesMotion` in `Muted.Core` decides how the two circles on Home move, and `VoiceWave`
  turns the level of a sound into the height of a wave. `VoiceCircles` only draws them, in
  step with the screen, and not at all while it is quiet or the window is hidden.
- Titles are Montserrat, everything else is Inter; both are inside the app.
- `AppPage` lists the pages with their titles and where Back goes. `MainWindow` shows one
  page at a time. It draws its own title bar, because Windows has no room there for the
  question mark and the small window. The window has one size.
- `TourTopic` holds the texts of the tour and the names of what each card points at, and
  `TourViewModel` keeps track of where you are. `TourView` lights that part up and puts the
  card next to it. Raise `TourViewModel.Edition` to offer the tour to everyone again.
- `CableListeners` reads which programs have a recording session open on the cable, on a
  background thread, every two seconds while the window is visible.

## Installing VB-CABLE

`CableInstaller` finds the ZIP in the Downloads folder, unpacks it into a new folder and
asks `WinVerifyTrust` whether the signature of the setup is good. Without one Muted does
not start it. The setup runs elevated through Windows' own prompt, with the file held open
so that it cannot be replaced after the check.

## Global shortcuts

`RegisterHotKey` only sees key-down, while push to talk also needs key-up. So
Muted uses a `WH_KEYBOARD_LL` hook on the UI thread, installed only once a key
is assigned. The hook passes every key on to the rest of Windows, so a game or
call keeps seeing it.

## A path without an external cable

A standalone distribution could later add a minimal, capture-only virtual
microphone based on Microsoft's SysVAD/WaveRT sample. The driver should only
provide the endpoint, the clock and ring-buffer transport. Capture, RNNoise,
settings and model updates stay in the existing user-mode process.

Such a driver is only ready for end users after, among other things:

- a slimmed-down, secured private driver interface;
- clocking, underrun and recovery tests;
- an installer with uninstall and upgrade paths;
- HLK/WHCP validation and Microsoft signing;
- crash, sleep/resume and hotplug tests on several Windows versions.

A generic capture APO is no replacement: modern APO distribution is tied to the
underlying audio driver and hardware, and it doesn't create a new endpoint
either. WASAPI process loopback intercepts render audio, not a physical
microphone.

Official references:

- [Microsoft SysVAD sample](https://learn.microsoft.com/en-us/samples/microsoft/windows-driver-samples/sysvad-virtual-audio-device-driver-sample/)
- [Audio Processing Object architecture](https://learn.microsoft.com/en-us/windows-hardware/drivers/audio/audio-processing-object-architecture)
- [Low-latency audio](https://learn.microsoft.com/en-us/windows-hardware/drivers/audio/low-latency-audio)
- [Xiph RNNoise](https://github.com/xiph/rnnoise)
