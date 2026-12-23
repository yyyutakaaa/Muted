using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Muted.App.Services;

/// <summary>
/// Everything around installing VB-CABLE except clicking its button: finding the ZIP you
/// downloaded, unpacking it, seeing who signed the setup, and starting that. Muted does not
/// download or change VB-CABLE itself.
/// </summary>
internal static class CableInstaller
{
    public const string SetupName = "VBCABLE_Setup_x64.exe";

    private const string DownloadPattern = "VBCABLE_Driver_Pack*.zip";

    // The real package is just over 1 MB.
    private const long LargestPackage = 64 * 1024 * 1024;
    private const int CancelledByUser = 1223;

    /// <summary>The user's Downloads folder, wherever they moved it to.</summary>
    public static string DownloadsFolder()
    {
        var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        if (SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var path) == 0)
        {
            try
            {
                return Marshal.PtrToStringUni(path)!;
            }
            finally
            {
                Marshal.FreeCoTaskMem(path);
            }
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    /// <summary>The newest finished VB-CABLE download in a folder, or null.</summary>
    public static string? FindDownload(string folder)
    {
        try
        {
            return new DirectoryInfo(folder)
                .EnumerateFiles(DownloadPattern)
                .Where(file => file.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Select(file => file.FullName)
                .FirstOrDefault(HoldsSetup);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool HoldsSetup(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            return zip.GetEntry(SetupName) is not null;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            // Still downloading, or something else with the same name.
            return false;
        }
    }

    /// <summary>Unpacks the ZIP into a new folder of its own.</summary>
    /// <returns>The path of the setup program in it.</returns>
    public static string Unpack(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        if (zip.GetEntry(SetupName) is null || zip.Entries.Sum(entry => entry.Length) > LargestPackage)
        {
            throw new InvalidDataException("This is not the VB-CABLE package.");
        }

        var folder = Directory.CreateTempSubdirectory("Muted-VBCABLE-").FullName;
        zip.ExtractToDirectory(folder);
        return Path.Combine(folder, SetupName);
    }

    /// <summary>Who signed this file, or null when Windows does not trust the signature or there is none.</summary>
    public static string? Publisher(string path)
    {
        var file = new WintrustFileInfo { Size = (uint)Marshal.SizeOf<WintrustFileInfo>(), FilePath = path };
        var filePointer = Marshal.AllocHGlobal(Marshal.SizeOf<WintrustFileInfo>());
        try
        {
            Marshal.StructureToPtr(file, filePointer, false);
            var data = new WintrustData
            {
                Size = (uint)Marshal.SizeOf<WintrustData>(),
                UiChoice = 2, // no windows
                RevocationChecks = 0,
                UnionChoice = 1, // a file
                File = filePointer,
                StateAction = 0,
                ProviderFlags = 0x1000 // a revoked list that is not on this PC is not fetched
            };
            var action = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            if (WinVerifyTrust(new IntPtr(-1), ref action, ref data) != 0)
            {
                return null;
            }
        }
        finally
        {
            Marshal.DestroyStructure<WintrustFileInfo>(filePointer);
            Marshal.FreeHGlobal(filePointer);
        }

        try
        {
#pragma warning disable SYSLIB0057 // The replacement does not read the signer out of a signed program.
            using var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057
            return certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>
    /// Starts the setup as administrator, which makes Windows ask for permission, and waits
    /// until its window is closed.
    /// </summary>
    /// <returns>False when the user said no to Windows.</returns>
    public static async Task<bool> RunAsync(string setup, string publisher)
    {
        // Held open so that nothing can put another program in its place after the check.
        using var held = new FileStream(setup, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (Publisher(setup) != publisher)
        {
            throw new InvalidDataException("The setup changed after it was checked.");
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo(setup)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = Path.GetDirectoryName(setup)
            });
            if (process is not null)
            {
                await process.WaitForExitAsync();
            }

            return true;
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == CancelledByUser)
        {
            return false;
        }
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref WintrustData data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WintrustFileInfo
    {
        public uint Size;
        [MarshalAs(UnmanagedType.LPWStr)] public string FilePath;
        public IntPtr FileHandle;
        public IntPtr KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WintrustData
    {
        public uint Size;
        public IntPtr PolicyCallback;
        public IntPtr SipClient;
        public uint UiChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public IntPtr File;
        public uint StateAction;
        public IntPtr StateData;
        public IntPtr UrlReference;
        public uint ProviderFlags;
        public uint UiContext;
        public IntPtr SignatureSettings;
    }
}
