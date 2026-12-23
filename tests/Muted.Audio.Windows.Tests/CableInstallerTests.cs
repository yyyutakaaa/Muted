using System.IO;
using System.IO.Compression;
using Muted.App.Services;

namespace Muted.Audio.Windows.Tests;

public sealed class CableInstallerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("Muted-cable-test").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Zip(string name, params string[] entries)
    {
        var path = Path.Combine(_folder, name);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var entry in entries)
        {
            using var stream = zip.CreateEntry(entry).Open();
            stream.Write("MZ"u8);
        }

        return path;
    }

    [Fact]
    public void FindsTheNewestDownload()
    {
        File.SetLastWriteTimeUtc(Zip("VBCABLE_Driver_Pack43.zip", CableInstaller.SetupName), DateTime.UtcNow.AddDays(-3));
        var newest = Zip("VBCABLE_Driver_Pack45 (1).zip", CableInstaller.SetupName, "readme.txt");
        Zip("holiday.zip", "photo.jpg");
        Assert.Equal(newest, CableInstaller.FindDownload(_folder));
    }

    [Fact]
    public void ADownloadThatIsNotFinishedIsNotFound()
    {
        File.WriteAllBytes(Path.Combine(_folder, "VBCABLE_Driver_Pack45.zip"), []);
        File.WriteAllBytes(Path.Combine(_folder, "VBCABLE_Driver_Pack45.zip.crdownload"), [1, 2, 3]);
        Assert.Null(CableInstaller.FindDownload(_folder));
        Assert.Null(CableInstaller.FindDownload(Path.Combine(_folder, "not there")));
    }

    [Fact]
    public void UnpacksIntoItsOwnFolderAndPointsAtTheSetup()
    {
        var setup = CableInstaller.Unpack(Zip("VBCABLE_Driver_Pack45.zip", CableInstaller.SetupName, "vbaudio_cable64.inf"));
        try
        {
            Assert.Equal(CableInstaller.SetupName, Path.GetFileName(setup));
            Assert.True(File.Exists(setup));
            Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(setup)!, "vbaudio_cable64.inf")));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(setup)!, recursive: true);
        }
    }

    [Theory]
    [InlineData("photo.jpg")]
    [InlineData("../VBCABLE_Setup_x64.exe")]
    public void AnotherZipIsRefused(string entry)
    {
        var zip = Zip("other.zip", entry);
        Assert.Throws<InvalidDataException>(() => CableInstaller.Unpack(zip));
        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), CableInstaller.SetupName)));
    }

    [Fact]
    public void AFileThatIsNoZipIsRefused()
    {
        var path = Path.Combine(_folder, "broken.zip");
        File.WriteAllText(path, "not a zip");
        Assert.Throws<InvalidDataException>(() => CableInstaller.Unpack(path));
    }

    [Fact]
    public void KnowsWhoSignedAFile()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        // The runtime is signed in the name of ".NET"; a copy with one byte changed by nobody.
        var signed = Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "coreclr.dll");
        Assert.Equal(".NET", CableInstaller.Publisher(signed));
        var changed = Path.Combine(_folder, "coreclr.dll");
        var bytes = File.ReadAllBytes(signed);
        bytes[bytes.Length / 2] ^= 0xFF;
        File.WriteAllBytes(changed, bytes);
        Assert.Null(CableInstaller.Publisher(changed));
        var unsigned = Path.Combine(_folder, "unsigned.exe");
        File.WriteAllText(unsigned, "MZ");
        Assert.Null(CableInstaller.Publisher(unsigned));
    }
}
