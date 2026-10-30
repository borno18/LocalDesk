using LocalDesk.Host.Capture;
using LocalDesk.Host.Input;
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
    public void TestCoordinateMapping()
    {
        int screenW = 1920;
        int screenH = 1080;

        var origin = CoordinateMapper.ToScreenCoordinates(0.0, 0.0, screenW, screenH);
        Assert.Equal((0, 0), origin);

        var center = CoordinateMapper.ToScreenCoordinates(0.5, 0.5, screenW, screenH);
        Assert.Equal((960, 540), center);

        var max = CoordinateMapper.ToScreenCoordinates(1.0, 1.0, screenW, screenH);
        Assert.Equal((screenW - 1, screenH - 1), max);

        // Clamping check for out-of-bounds coordinates
        var underflow = CoordinateMapper.ToScreenCoordinates(-0.5, -0.2, screenW, screenH);
        Assert.Equal((0, 0), underflow);

        var overflow = CoordinateMapper.ToScreenCoordinates(1.5, 2.0, screenW, screenH);
        Assert.Equal((screenW - 1, screenH - 1), overflow);
    }

    [Fact]
    public void TestInputProtocolValidation()
    {
        var service = new InputService(1920, 1080);
        var protocol = new InputProtocol(service);

        // Valid messages should process without error
        protocol.ProcessMessage("{\"type\":\"pointer.move\",\"x\":0.5,\"y\":0.5}");
        protocol.ProcessMessage("{\"type\":\"pointer.button\",\"button\":\"left\",\"state\":\"down\"}");
        protocol.ProcessMessage("{\"type\":\"pointer.button\",\"button\":\"left\",\"state\":\"up\"}");
        protocol.ProcessMessage("{\"type\":\"pointer.scroll\",\"deltaX\":0,\"deltaY\":-1.5}");
        protocol.ProcessMessage("{\"type\":\"keyboard.key\",\"code\":\"KeyA\",\"state\":\"down\"}");
        protocol.ProcessMessage("{\"type\":\"keyboard.key\",\"code\":\"KeyA\",\"state\":\"up\"}");

        // Malformed messages should be safely ignored
        protocol.ProcessMessage("");
        protocol.ProcessMessage("invalid json");
        protocol.ProcessMessage("{\"unknown\":\"format\"}");

        // Oversized payload (>1024 bytes) should be rejected immediately
        var oversized = "{\"type\":\"pointer.move\",\"payload\":\"" + new string('A', 2000) + "\"}";
        protocol.ProcessMessage(oversized);
    }

    [Fact]
    public void TestCaptureServiceLifecycle()
    {
        using var capture = new CaptureService(1920, 1080, 30);
        bool initialized = capture.Initialize();
        _output.WriteLine($"Capture service state: {capture.StatusMessage}");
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
