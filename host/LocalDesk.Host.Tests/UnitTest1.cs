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
    public void TestQualityProfileSwitching()
    {
        using var rtc = new WebRtcManager();

        // Test smooth profile
        rtc.SetProfile("smooth");
        // Test quality profile
        rtc.SetProfile("quality");
        // Test balanced profile
        rtc.SetProfile("balanced");

        // Test display switching
        rtc.SwitchDisplay(0);
    }

    [Fact]
    public void TestPairingCodeGenerationAndVerification()
    {
        var pairing = new PairingService();
        var code = pairing.CurrentCode;
        _output.WriteLine($"Generated code: {code}");

        Assert.Equal(9, code.Length);
        Assert.Contains("-", code);

        var badRes = pairing.TryPair("WRONG-CODE", "iPad");
        Assert.False(badRes.Success);

        var goodRes = pairing.TryPair(code, "iPad Air 11");
        Assert.True(goodRes.Success);
        Assert.NotNull(goodRes.DeviceToken);
        Assert.Equal(64, goodRes.DeviceToken!.Length);

        Assert.True(pairing.IsTokenValid(goodRes.DeviceToken));
        Assert.False(pairing.IsTokenValid("random-token"));
    }

    [Fact]
    public void TestSessionManagerAuthorization()
    {
        var pairing = new PairingService();
        var sessionMgr = new SessionManager(pairing);

        var code = pairing.CurrentCode;
        var pairRes = pairing.TryPair(code, "iPad");
        Assert.True(pairRes.Success);

        bool authed = sessionMgr.AuthorizeSession("client1", pairRes.DeviceToken);
        Assert.True(authed);
        Assert.True(sessionMgr.IsSessionAuthorized("client1"));
        Assert.False(sessionMgr.IsSessionAuthorized("client2"));

        sessionMgr.EndSession("client1");
        Assert.False(sessionMgr.IsSessionAuthorized("client1"));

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

        protocol.ProcessMessage("");
        protocol.ProcessMessage("invalid json");
        protocol.Release("local");
    }

    [Fact]
    public void TestCaptureServiceLifecycle()
    {
        using var capture = new CaptureService(1920, 1080, 60);
        capture.SetProfile(1280, 720, 60);
        Assert.Equal(60, capture.TargetFps);
        Assert.Equal(1280, capture.TargetWidth);
        Assert.Equal(720, capture.TargetHeight);

        bool initialized = capture.Initialize(0);
        Assert.NotNull(capture.StatusMessage);
    }

    [Fact]
    public void TestNvencSteadyStatePerformance()
    {
        WebRtcManager.EnsureFFmpeg();

        using var encoder = new FFmpegVideoEncoder();
        try { encoder.SetCodec("h264_nvenc"); } catch { }

        int width = 1920;
        int height = 1080;
        byte[] dummyBgra = new byte[width * height * 4];

        // Warmup
        encoder.EncodeVideo(width, height, dummyBgra, VideoPixelFormatsEnum.Bgra, VideoCodecsEnum.H264);

        var times = new List<double>();
        for (int i = 0; i < 15; i++)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            encoder.EncodeVideo(width, height, dummyBgra, VideoPixelFormatsEnum.Bgra, VideoCodecsEnum.H264);
            sw.Stop();
            times.Add(sw.Elapsed.TotalMilliseconds);
        }

        var avg = times.Average();
        _output.WriteLine($"NVENC 1080p Steady-State Frame Encode: {avg:F2} ms (60 FPS budget = 16.6 ms)");
        Assert.True(avg < 16.6, $"Average frame encode time ({avg:F2} ms) exceeds 60 FPS budget");
    }

    [Fact]
    public void TestOpusEncoding()
    {
        using var encoder = new Concentus.Structs.OpusEncoder(48000, 2, Concentus.Enums.OpusApplication.OPUS_APPLICATION_AUDIO);
        encoder.Bitrate = 96000;

        short[] pcm = new short[960 * 2];
        byte[] opusPacket = new byte[1275];
        int encodedBytes = encoder.Encode(pcm, 0, 960, opusPacket, 0, opusPacket.Length);

        _output.WriteLine($"Concentus Opus encoded {pcm.Length} PCM samples into {encodedBytes} bytes");
        Assert.True(encodedBytes > 0);

        using var pc = new SIPSorcery.Net.RTCPeerConnection();
        var audioFormat = new AudioFormat(AudioCodecsEnum.OPUS, 111, 48000, 2, "minptime=10;useinbandfec=1");
        var audioTrack = new SIPSorcery.Net.MediaStreamTrack(new List<AudioFormat> { audioFormat }, SIPSorcery.Net.MediaStreamStatusEnum.SendOnly);
        pc.addTrack(audioTrack);
        pc.SendAudio(960, opusPacket[..encodedBytes]);
    }

    [Fact]
    public void TestClipboardNativeService()
    {
        string testText = $"LocalDesk-Test-{Guid.NewGuid():N}";
        bool setOk = ClipboardService.SetText(testText);
        Assert.True(setOk, "Setting native clipboard text should succeed");

        string? retrieved = ClipboardService.GetText();
        _output.WriteLine($"Clipboard retrieved: {retrieved}");
        Assert.Equal(testText, retrieved);
    }

    [Fact]
    public void TestClipboardProtocolMessage()
    {
        var inputService = new InputService();
        var protocol = new InputProtocol(inputService);

        string? replyReceived = null;
        protocol.OnReplyMessage += (reply) => replyReceived = reply;

        // Test clipboard.set
        string expectedText = "Host-DataChannel-Clipboard-Test";
        protocol.ProcessMessage($"{{\"type\":\"clipboard.set\",\"text\":\"{expectedText}\"}}");

        Assert.Equal(expectedText, ClipboardService.GetText());

        // Test clipboard.get
        protocol.ProcessMessage("{\"type\":\"clipboard.get\"}");
        Assert.NotNull(replyReceived);
        Assert.Contains("clipboard.data", replyReceived);
        Assert.Contains(expectedText, replyReceived);
    }

    [Fact]
    public void TestAudioServiceLifecycle()
    {
        using var audioService = new AudioService();
        Assert.False(audioService.IsMuted);

        audioService.IsMuted = true;
        Assert.True(audioService.IsMuted);

        audioService.Start();
        // audioService should not throw even if audio device is unavailable
        audioService.Stop();
    }

    [Fact]
    public void TestDeviceRevocationClosesActiveSession()
    {
        var pairing = new PairingService();
        var sessionMgr = new SessionManager(pairing);

        var code = pairing.CurrentCode;
        var pairRes = pairing.TryPair(code, "iPad Air Test");
        Assert.True(pairRes.Success);
        var token = pairRes.DeviceToken!;

        bool authed = sessionMgr.AuthorizeSession("client-m6", token);
        Assert.True(authed);
        Assert.True(sessionMgr.IsSessionAuthorized("client-m6"));

        string? revokedClientId = null;
        sessionMgr.OnSessionRevoked += (cid) => revokedClientId = cid;

        // Perform revocation
        sessionMgr.RevokeDevice(token);

        Assert.Equal("client-m6", revokedClientId);
        Assert.False(sessionMgr.IsSessionAuthorized("client-m6"));
        Assert.False(pairing.IsTokenValid(token));
        Assert.Equal(0, sessionMgr.ActiveSessionCount);
        Assert.Equal(0, pairing.ApprovedDeviceCount);
    }

    [Fact]
    public void TestPairingLockoutAfterMaxAttempts()
    {
        var pairing = new PairingService();
        var goodCode = pairing.CurrentCode;

        // Attempt 5 bad codes
        for (int i = 0; i < 5; i++)
        {
            var res = pairing.TryPair("0000-0000", "Attacker");
            Assert.False(res.Success);
        }

        // Even with the correct code, lockout is enforced
        var lockedRes = pairing.TryPair(goodCode, "Legitimate Device");
        Assert.False(lockedRes.Success);
        Assert.Contains("locked", lockedRes.ErrorMessage ?? "", StringComparison.OrdinalIgnoreCase);

        // Regenerating code resets failed attempts
        var freshCode = pairing.GenerateNewCode();
        var freshRes = pairing.TryPair(freshCode, "Legitimate Device");
        Assert.True(freshRes.Success);
    }
}
