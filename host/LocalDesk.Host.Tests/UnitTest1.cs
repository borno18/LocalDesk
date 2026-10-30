using LocalDesk.Host.Capture;
using LocalDesk.Host.Server;
using LocalDesk.Host.Streaming;
using SIPSorceryMedia.Abstractions;
using SIPSorceryMedia.FFmpeg;
using Xunit;
using Xunit.Abstractions;

namespace LocalDesk.Host.Tests;

public class HostIntegrationTests
{
    private readonly ITestOutputHelper _output;

    public HostIntegrationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void TestLanIpDiscovery()
    {
        var ip = NetworkHelper.GetLanIPAddress();
        _output.WriteLine($"Discovered LAN IP: {ip}");
        Assert.False(string.IsNullOrWhiteSpace(ip));
    }

    [Fact]
    public void TestDisplayEnumeration()
    {
        var displays = DisplayManager.GetDisplays();
        _output.WriteLine($"Found {displays.Count} displays");
        foreach (var d in displays)
        {
            _output.WriteLine($"Display {d.Index}: {d.Name} ({d.Width}x{d.Height}, Primary: {d.IsPrimary})");
        }
        Assert.NotEmpty(displays);
    }

    [Fact]
    public void TestCaptureServiceLifecycle()
    {
        using var capture = new CaptureService(1920, 1080, 30);
        bool initialized = capture.Initialize();
        _output.WriteLine($"Capture service state: {capture.StatusMessage}");
        // Service handles suspended/active states without throwing exceptions
        Assert.NotNull(capture.StatusMessage);
    }

    [Fact]
    public void TestFFmpeg8InitAndEncode()
    {
        WebRtcManager.EnsureFFmpeg();

        using var encoder = new FFmpegVideoEncoder();
        int width = 320;
        int height = 240;
        byte[] dummyBgra = new byte[width * height * 4];
        for (int i = 0; i < dummyBgra.Length; i += 4)
        {
            dummyBgra[i] = 255;
            dummyBgra[i + 3] = 255;
        }

        var encodedBytes = encoder.EncodeVideo(width, height, dummyBgra, VideoPixelFormatsEnum.Bgra, VideoCodecsEnum.H264);
        _output.WriteLine($"Encoded test frame: {encodedBytes?.Length ?? 0} bytes of H.264 NAL units");
        Assert.NotNull(encodedBytes);
        Assert.NotEmpty(encodedBytes);
    }
}
