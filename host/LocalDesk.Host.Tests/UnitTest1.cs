using LocalDesk.Host.Capture;
using LocalDesk.Host.Input;
using LocalDesk.Host.Security;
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
    public void TestPairingCodeGenerationAndVerification()
    {
        var pairing = new PairingService();
        var code = pairing.CurrentCode;
        _output.WriteLine($"Generated code: {code}");

        Assert.Equal(9, code.Length); // XXXX-XXXX (8 chars + 1 hyphen)
        Assert.Contains("-", code);

        // Test invalid attempt
        var badRes = pairing.TryPair("WRONG-CODE", "iPad");
        Assert.False(badRes.Success);
        Assert.Null(badRes.DeviceToken);

        // Test valid pairing attempt
        var goodRes = pairing.TryPair(code, "iPad Air 11");
        Assert.True(goodRes.Success);
        Assert.NotNull(goodRes.DeviceToken);
        Assert.Equal(64, goodRes.DeviceToken!.Length); // 256-bit hex token = 64 chars

        // Verify token validity
        Assert.True(pairing.IsTokenValid(goodRes.DeviceToken));
        Assert.False(pairing.IsTokenValid("random-token"));

        // Verify code is invalidated after successful pair
        var reuseRes = pairing.TryPair(code, "iPad");
        Assert.False(reuseRes.Success);
    }

    [Fact]
    public void TestSessionManagerAuthorization()
    {
        var pairing = new PairingService();
        var sessionMgr = new SessionManager(pairing);

        var code = pairing.CurrentCode;
        var pairRes = pairing.TryPair(code, "iPad");
        Assert.True(pairRes.Success);

        // Test session authorization
        bool authed = sessionMgr.AuthorizeSession("client1", pairRes.DeviceToken);
        Assert.True(authed);
        Assert.True(sessionMgr.IsSessionAuthorized("client1"));
        Assert.False(sessionMgr.IsSessionAuthorized("client2"));

        // Test session cleanup
        sessionMgr.EndSession("client1");
        Assert.False(sessionMgr.IsSessionAuthorized("client1"));

        // Test token revocation
        pairing.RevokeToken(pairRes.DeviceToken!);
        Assert.False(pairing.IsTokenValid(pairRes.DeviceToken));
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

        protocol.ProcessMessage("{\"type\":\"pointer.move\",\"x\":0.5,\"y\":0.5}");
        protocol.ProcessMessage("{\"type\":\"pointer.button\",\"button\":\"left\",\"state\":\"down\"}");
        protocol.ProcessMessage("{\"type\":\"pointer.button\",\"button\":\"left\",\"state\":\"up\"}");
        protocol.ProcessMessage("{\"type\":\"pointer.scroll\",\"deltaX\":0,\"deltaY\":-1.5}");
        protocol.ProcessMessage("{\"type\":\"keyboard.key\",\"code\":\"KeyA\",\"state\":\"down\"}");
        protocol.ProcessMessage("{\"type\":\"keyboard.key\",\"code\":\"KeyA\",\"state\":\"up\"}");

        protocol.ProcessMessage("");
        protocol.ProcessMessage("invalid json");
        protocol.ProcessMessage("{\"unknown\":\"format\"}");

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
