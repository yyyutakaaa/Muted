using System.IO;
using Muted.App.Services;
using Muted.App.ViewModels;

namespace Muted.Audio.Windows.Tests;

public sealed class CableSetupTests
{
    private sealed class Steps
    {
        public string? Download;
        public string? Publisher = "Somebody";
        public bool Allowed = true;
        public List<string> Done { get; } = [];
    }

    private static CableSetup Setup(Steps steps) => new(
        new FileLog(),
        openSite: () => steps.Done.Add("site"),
        findDownload: () => steps.Download,
        unpack: zip => zip.EndsWith(".zip", StringComparison.Ordinal) ? "setup.exe" : throw new InvalidDataException("no"),
        publisher: _ => steps.Publisher,
        run: (setup, _) =>
        {
            steps.Done.Add("run " + setup);
            return Task.FromResult(steps.Allowed);
        },
        showFolder: folder => steps.Done.Add("folder " + folder),
        pickZip: () => "picked.zip");

    [Fact]
    public async Task GoesFromTheSiteToTheInstallation()
    {
        var steps = new Steps();
        var setup = Setup(steps);
        var installed = 0;
        setup.Finished += (_, _) => installed++;
        Assert.Equal("Get VB-CABLE", setup.ActionText);
        await setup.ActAsync();
        Assert.Equal(["site"], steps.Done);
        Assert.Equal(string.Empty, setup.ActionText);
        await setup.LookAsync();
        Assert.Contains("Waiting", setup.Text);

        steps.Download = "VBCABLE_Driver_Pack45.zip";
        await setup.LookAsync();
        Assert.Contains("Somebody", setup.Text);
        Assert.Equal("Install", setup.ActionText);
        await setup.ActAsync();
        Assert.Equal(["site", "run setup.exe"], steps.Done);
        Assert.Equal(1, installed);
        Assert.Contains("Restart Windows", setup.Text);
    }

    [Fact]
    public async Task DoesNotStartAFileThatNobodySigned()
    {
        var steps = new Steps { Publisher = null };
        var setup = Setup(steps);
        await setup.UseAsync("VBCABLE_Driver_Pack45.zip");
        Assert.NotEmpty(setup.Problem);
        Assert.Equal("Open the folder", setup.ActionText);
        await setup.ActAsync();
        Assert.Single(steps.Done);
        Assert.StartsWith("folder ", steps.Done[0]);
    }

    [Fact]
    public async Task SayingNoToWindowsLeavesTheButton()
    {
        var steps = new Steps { Allowed = false };
        var setup = Setup(steps);
        await setup.UseAsync("VBCABLE_Driver_Pack45.zip");
        await setup.ActAsync();
        Assert.Equal("Install", setup.ActionText);
        Assert.NotEmpty(setup.Problem);
    }

    [Fact]
    public async Task AnotherFileSaysSoAndChangesNothing()
    {
        var setup = Setup(new Steps());
        await setup.UseAsync("holiday.jpg");
        Assert.NotEmpty(setup.Problem);
        Assert.Equal("Get VB-CABLE", setup.ActionText);
    }
}
