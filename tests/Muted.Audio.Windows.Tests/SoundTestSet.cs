using System.IO;
using Muted.Core.Dsp;

namespace Muted.Audio.Windows.Tests;

internal enum ClipKind
{
    Noisy,
    Whispered,
    Clean,
    NoiseOnly
}

/// <summary>One recording of the sound test.</summary>
/// <param name="Name">What the report calls it.</param>
/// <param name="Kind">Which rules it is judged by.</param>
/// <param name="Microphone">What goes into Muted.</param>
/// <param name="Speech">The speech in it on its own; silent for <see cref="ClipKind.NoiseOnly"/>.</param>
internal sealed record SoundClip(string Name, ClipKind Kind, float[] Microphone, float[] Speech);

/// <summary>
/// The recordings of the sound test: six voices, each against four of eight kinds of noise,
/// plus whispering, clean speech and noise alone. Built from the files in
/// <c>fixtures/quality</c> in the same way every time.
/// </summary>
internal static class SoundTestSet
{
    private const int SampleRate = 48_000;

    // Models need a moment to learn the noise, so every clip starts and ends with noise alone.
    internal const int LeadIn = SampleRate;
    private const int LeadOut = SampleRate / 4;

    private static readonly string[] Noises = ["fan", "keyboard", "mouse", "rain", "washing-machine", "dog", "babble", "hum"];

    public static IReadOnlyList<SoundClip> Build()
    {
        var voices = Enumerable.Range(1, 6).Select(index => Load($"speech-{index}")).ToArray();
        var clips = new List<SoundClip>();
        for (var index = 0; index < 24; index++)
        {
            var voice = index % voices.Length;
            var noise = Noises[(index + (index / voices.Length)) % Noises.Length];
            var snr = index / 6 % 2 == 0 ? 0 : 10;
            var speech = Pad(voices[voice]);

            // Every sixth clip is recorded in a room instead of close to the mouth.
            var heard = index % 6 == index / 6 ? InARoom(speech, seed: index) : speech;
            clips.Add(new SoundClip(
                $"{noise}-{snr}dB-voice{voice + 1}",
                ClipKind.Noisy,
                WithNoise(heard, Noise(noise, index, speech.Length, voices, voice), snr),
                speech));
        }

        for (var index = 0; index < 4; index++)
        {
            var speech = Pad(Load($"whisper-{(index % 2) + 1}"));
            var noise = index < 2 ? "fan" : "rain";
            clips.Add(new SoundClip(
                $"whisper{(index % 2) + 1}-{noise}",
                ClipKind.Whispered,
                WithNoise(speech, Noise(noise, 40 + index, speech.Length, voices, -1), 15),
                speech));
        }

        foreach (var voice in new[] { 1, 4 })
        {
            var speech = Pad(voices[voice]);
            clips.Add(new SoundClip($"clean-voice{voice + 1}", ClipKind.Clean, speech, speech));
        }

        foreach (var noise in new[] { "fan", "keyboard" })
        {
            var length = SampleRate * 6;
            var sound = Noise(noise, 50, length, voices, -1);
            AudioMath.ApplyGain(sound, MathF.Pow(10, (-42 - (float)SoundScores.LevelDb(sound)) / 20f));
            clips.Add(new SoundClip($"{noise}-alone", ClipKind.NoiseOnly, sound, new float[length]));
        }

        return clips;
    }

    public static float[] Load(string name) => SpeechFixture.Read(Path.Combine(AppContext.BaseDirectory, "fixtures", "quality", name + ".wav"));

    private static float[] Pad(float[] speech)
    {
        var length = LeadIn + speech.Length + LeadOut;
        var padded = new float[length + ((480 - (length % 480)) % 480)];
        speech.CopyTo(padded.AsSpan(LeadIn));
        return padded;
    }

    private static float[] WithNoise(float[] speech, float[] noise, double snr)
    {
        // Speech level over the part where someone talks, noise level over the whole clip:
        // a dog that barks once is as loud on average as a fan.
        var level = SoundScores.LevelDb(speech.AsSpan(LeadIn, speech.Length - LeadIn - LeadOut));
        var gain = (float)Math.Pow(10, (level - snr - SoundScores.LevelDb(noise)) / 20);
        return speech.Zip(noise, (voice, sound) => Math.Clamp(voice + (gain * sound), -1f, 1f)).ToArray();
    }

    private static float[] Noise(string kind, int seed, int length, float[][] voices, int speaker)
    {
        var random = new Random(seed);
        var noise = new float[length];
        switch (kind)
        {
            case "fan":
                // Low-passed noise with the slow beat of the blades.
                var smooth = 0f;
                for (var index = 0; index < length; index++)
                {
                    smooth = (smooth * 0.97f) + (((random.NextSingle() * 2f) - 1f) * 0.03f);
                    noise[index] = smooth * (1f + (0.2f * MathF.Sin(MathF.Tau * 23f * index / SampleRate)));
                }

                break;
            case "hum":
                // A bad cable: mains hum with its harmonics and a little hiss.
                for (var index = 0; index < length; index++)
                {
                    var hum = 0f;
                    for (var harmonic = 1; harmonic <= 9; harmonic += 2)
                    {
                        hum += MathF.Sin(MathF.Tau * 50f * harmonic * index / SampleRate) / harmonic;
                    }

                    noise[index] = hum + (((random.NextSingle() * 2f) - 1f) * 0.1f);
                }

                break;
            case "babble":
                // Everyone except the speaker talks at once, twice over.
                for (var other = 0; other < voices.Length * 2; other++)
                {
                    if (other % voices.Length != speaker)
                    {
                        AddLooped(noise, voices[other % voices.Length], random.Next(SampleRate * 3));
                    }
                }

                break;
            default:
                var file = kind switch
                {
                    "keyboard" => "noise-keyboard-" + ((seed % 3) + 1),
                    "mouse" => "noise-mouse-" + ((seed % 2) + 1),
                    "rain" => "noise-rain-" + ((seed % 2) + 1),
                    _ => "noise-" + kind
                };
                AddLooped(noise, Load(file), random.Next(SampleRate));
                break;
        }

        return noise;
    }

    /// <summary>Repeats a sound with a 20 ms crossfade, so the seam is no click.</summary>
    private static void AddLooped(float[] target, float[] sound, int offset)
    {
        const int fade = 960;
        var period = sound.Length - fade;
        for (var index = 0; index < target.Length; index++)
        {
            var position = (index + offset) % period;
            target[index] += position < fade
                ? (sound[position] * position / fade) + (sound[period + position] * (fade - position) / fade)
                : sound[position];
        }
    }

    /// <summary>A small room: the direct voice, followed by a tail that dies out in 0.35 s.</summary>
    private static float[] InARoom(float[] speech, int seed)
    {
        const float reverberation = 0.35f;
        var random = new Random(seed);
        var size = 1 << 19;
        var fft = new Fft(size);
        var (real, imaginary) = (new float[size], new float[size]);
        speech.CopyTo(real, 0);
        var (roomReal, roomImaginary) = (new float[size], new float[size]);
        roomReal[0] = 1f;
        var tail = (int)(reverberation * SampleRate);
        for (var index = 240; index < tail; index++)
        {
            roomReal[index] = ((random.NextSingle() * 2f) - 1f) * 0.012f * MathF.Pow(10, -3f * index / tail);
        }

        fft.Forward(real, imaginary);
        fft.Forward(roomReal, roomImaginary);
        for (var bin = 0; bin < size; bin++)
        {
            (real[bin], imaginary[bin]) = (
                (real[bin] * roomReal[bin]) - (imaginary[bin] * roomImaginary[bin]),
                (real[bin] * roomImaginary[bin]) + (imaginary[bin] * roomReal[bin]));
        }

        fft.Inverse(real, imaginary);
        return real.AsSpan(0, speech.Length).ToArray();
    }
}
