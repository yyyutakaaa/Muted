using System.Buffers.Binary;

namespace Muted.Core.Speech;

/// <summary>
/// Three seconds of your voice at 16 kHz. Meeting needs the sound itself, not only the
/// <see cref="VoiceProfile"/>, to tell your voice from someone else's. It stays on your PC as
/// an ordinary WAV file you can play or delete.
/// </summary>
public sealed class VoiceSample
{
    public const int SampleRate = 16_000;
    public const int Length = 3 * SampleRate;

    // The level the isolation was tested at: -26 dBFS.
    private const float Level = 0.0501f;
    private const float QuietestUsable = 0.0005f;
    private const int HeaderBytes = 44;

    private readonly float[] _samples;

    private VoiceSample(float[] samples) => _samples = samples;

    public ReadOnlySpan<float> Samples => _samples;

    /// <summary>
    /// Takes the loudest three seconds of a 48 kHz recording, where you talk most; null when
    /// there is too little to use. Record it in a quiet moment, on the microphone you will use.
    /// </summary>
    public static VoiceSample? FromRecording(ReadOnlySpan<float> recording48k)
    {
        var audio = Downsampler.Downsample(recording48k);
        if (audio.Length < Length)
        {
            return null;
        }

        const int step = SampleRate / 100;
        double window = 0, loudest = -1;
        var start = 0;
        for (var index = 0; index < audio.Length; index++)
        {
            window += (double)audio[index] * audio[index];
            if (index >= Length)
            {
                window -= (double)audio[index - Length] * audio[index - Length];
            }

            if (index >= Length - 1 && (index + 1) % step == 0 && window > loudest)
            {
                (loudest, start) = (window, index + 1 - Length);
            }
        }

        var level = (float)Math.Sqrt(Math.Max(0, loudest) / Length);
        if (!float.IsFinite(level) || level < QuietestUsable)
        {
            return null;
        }

        var gain = Level / level;
        return new VoiceSample(audio.AsSpan(start, Length).ToArray().Select(value => Math.Clamp(value * gain, -1f, 1f)).ToArray());
    }

    public void Save(Stream stream)
    {
        var bytes = new byte[HeaderBytes + (Length * 2)];
        "RIFF"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), bytes.Length - 8);
        "WAVEfmt "u8.CopyTo(bytes.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(24), SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), SampleRate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(32), 2);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(34), 16);
        "data"u8.CopyTo(bytes.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(40), Length * 2);
        for (var index = 0; index < Length; index++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(
                bytes.AsSpan(HeaderBytes + (index * 2)),
                (short)Math.Clamp(MathF.Round(_samples[index] * 32_767f), short.MinValue, short.MaxValue));
        }

        stream.Write(bytes);
    }

    /// <summary>Reads back exactly what <see cref="Save"/> wrote; null for anything else.</summary>
    public static VoiceSample? Load(Stream stream)
    {
        var bytes = new byte[HeaderBytes + (Length * 2)];
        if (stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false) < bytes.Length ||
            !bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) ||
            BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(24)) != SampleRate ||
            !bytes.AsSpan(36, 4).SequenceEqual("data"u8))
        {
            return null;
        }

        var samples = new float[Length];
        var loud = false;
        for (var index = 0; index < Length; index++)
        {
            samples[index] = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(HeaderBytes + (index * 2))) / 32_767f;
            loud |= MathF.Abs(samples[index]) > QuietestUsable;
        }

        return loud ? new VoiceSample(samples) : null;
    }
}
