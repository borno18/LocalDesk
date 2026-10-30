using System.Text.Json;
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
    public void TestSignalingMessageSerialization()
    {
        var msg = new SignalingMessage
        {
            Type = "offer",
            Sdp = "v=0\r\no=- 0 0 IN IP4 127.0.0.1\r\ns=-\r\nt=0 0\r\n"
        };
        var json = JsonSerializer.Serialize(msg);
        var deserialized = JsonSerializer.Deserialize<SignalingMessage>(json);
        Assert.NotNull(deserialized);
        Assert.Equal("offer", deserialized.Type);
        Assert.Equal(msg.Sdp, deserialized.Sdp);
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
