using NAudio.CoreAudioApi;

namespace Muted.Audio.Windows.Engine;

/// <summary>
/// Captures what a speaker is playing and hands it over as soon as Windows has it.
/// </summary>
/// <remarks>
/// NAudio's own <c>WasapiLoopbackCapture</c> looks for new sound every 50 ms, so it arrives
/// in lumps that are often later than the echo they belong to. Windows can signal new
/// loopback sound itself since Windows 10 version 1703, which brings that down to about
/// 10 ms. While nothing is playing there is no signal and no data, which is fine: then
/// there is no echo either. The buffer only decides how long this PC may be too busy
/// before sound is lost, not how late it arrives.
/// </remarks>
internal sealed class EventDrivenLoopbackCapture(MMDevice device)
    : WasapiCapture(device, useEventSync: true, audioBufferMillisecondsLength: 50)
{
    protected override AudioClientStreamFlags GetAudioClientStreamFlags() =>
        AudioClientStreamFlags.Loopback | base.GetAudioClientStreamFlags();
}
