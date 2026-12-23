namespace Muted.Audio.Windows.Speech;

/// <summary>One model file on the download page, pinned to exactly these contents.</summary>
public sealed record ModelFile(string Name, long Bytes, string Sha256);

/// <summary>
/// Models that are too big to give to everyone. Muted fetches a pack once, after you click
/// for it, from its own release page on GitHub.
/// </summary>
public sealed class ModelPack
{
    /// <summary>
    /// The release that holds the files. New files get a new release with the next number;
    /// this one never changes, so an old Muted keeps finding what it was tested with.
    /// </summary>
    public const string ReleaseTag = "models-1";

    private static readonly ModelFile Speaker = new(
        SpeechModels.SpeakerFileName, 29_292_684, "c46fad10b5f81e1aa4a60c162714208577093655076c5450f8c469e522ec54ef");

    /// <summary>For "Tune to my voice": follows what you read and learns what you sound like.</summary>
    public static ModelPack Tuning { get; } = new(
        new(SpeechModels.WhisperEncoderFileName, 12_937_772, "0ce578b827c94a961aacb8fa14b02f096504b337e5c94be37c36238cbe3e8bc6"),
        new(SpeechModels.WhisperDecoderFileName, 50_022_432, "cfeca67f6c6ed07737444257f30c4a28a0e4e585a795d1499c68a8ba4e83294f"),
        new(SpeechModels.WhisperTokensFileName, 835_554, "306cd27f03c1a714eca7108e03d66b7dc042abe8c258b44c199a7ed9838dd930"),
        Speaker);

    /// <summary>For Meeting: tells voices apart and takes the other one out.</summary>
    public static ModelPack Meeting { get; } = new(
        new(SpeechModels.VoxLockLearnFileName, 12_476_014, "5d06048c156bb8cd422d29848e6d38fb26a7b39f6f7fd92eccf2a6ed1ce003c6"),
        new(SpeechModels.VoxLockVoiceFileName, 8_425_208, "e1f7848b8a5c320cf1f163fe19739ba0a99b06ba034f6051b9cf390e6be22b4f"),
        new(SpeechModels.VoxLockChunkFileName, 57_746_637, "ff966efa8acd5ebc3c7452476daeedab897bc6b1186ef7c84807484bfbe0a97e"),
        Speaker);

    private ModelPack(params ModelFile[] files) => Files = files;

    public IReadOnlyList<ModelFile> Files { get; }

    /// <summary>What still has to be fetched.</summary>
    public IReadOnlyList<ModelFile> Missing => Files.Where(file => !File.Exists(SpeechModels.PathOf(file.Name))).ToArray();

    public bool IsInstalled => Missing.Count == 0;

    /// <summary>The size of the download, in whole megabytes, as shown next to the button.</summary>
    public int MissingMegabytes => (int)Math.Ceiling(Missing.Sum(file => file.Bytes) / 1_000_000d);

    public static Uri AddressOf(ModelFile file) =>
        new($"https://github.com/yyyutakaaa/Muted/releases/download/{ReleaseTag}/{file.Name}");
}
