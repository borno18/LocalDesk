using LocalDesk.Host.Capture;
using LocalDesk.Host.Input;
using LocalDesk.Host.Security;

namespace LocalDesk.Host.Tests;

public class ExtendedDisplayTests
{
    [Theory]
    [InlineData(-1920, 0, 0, 0, -1920, 0)]
    [InlineData(3840, -1200, 1, 1, 5759, -121)]
    public void CoordinatesIncludeExtendedDesktopOrigin(int left, int top, double x, double y, int expectedX, int expectedY)
    {
        Assert.Equal((expectedX, expectedY), CoordinateMapper.ToScreenCoordinates(x, y, 1920, 1080, left, top));
    }

    [Theory]
    [InlineData("Virtual Display Driver", true)]
    [InlineData("IddSampleDriver Device", true)]
    [InlineData("NVIDIA GeForce RTX 5070", false)]
    [InlineData("third-party display Display", false)]
    public void OnlyRecognizesSupportedVirtualDrivers(string description, bool expected) =>
        Assert.Equal(expected, DisplayManager.IsVirtualDescription(description));

    [Fact]
    public void SendsAllFingersAndReleasesAtLastSuccessfulPosition()
    {
        var frames = new List<TouchFrameContact[]>();
        var input = new InputService(1920, 1080) { ScreenLeft = -1920, ScreenTop = 120 };
        using var touch = new TouchInjectionService(input, frame => { frames.Add(frame.ToArray()); return true; }, false);
        Assert.True(touch.Contact("ipad", 1, 0, 0, "down"));
        Assert.Equal(-1920, frames[0][0].X);
        Assert.Equal(120, frames[0][0].Y);
        Assert.True(touch.Contact("ipad", 2, 1, 1, "down"));
        Assert.Equal(2, frames[1].Length);
        Assert.True(touch.Contact("ipad", 1, 0.5, 0.5, "move"));
        var last = frames.Last().Single(c => c.Id == 1);
        Assert.True(touch.Contact("ipad", 1, 0.9, 0.9, "up"));
        var released = frames.Last().Single(c => c.Id == 1);
        Assert.Equal((last.X, last.Y), (released.X, released.Y));
        Assert.Equal(0x40000u, released.Flags);
        Assert.Equal(1, touch.ActiveContacts);
        touch.Cancel("other-client");
        Assert.Equal(1, touch.ActiveContacts);
        touch.Cancel("ipad");
        Assert.Equal(0, touch.ActiveContacts);
        Assert.True((frames.Last()[0].Flags & 0x8000) != 0);
    }

    [Fact]
    public void RejectsMalformedContactsAndCompetingClientsBeforeInjection()
    {
        int calls = 0;
        using var touch = new TouchInjectionService(new InputService(), _ => { calls++; return true; }, false);
        Assert.False(touch.Contact("ipad", 0, 0, 0, "down"));
        Assert.False(touch.Contact("ipad", 11, 0, 0, "down"));
        Assert.False(touch.Contact("ipad", 1, double.NaN, 0, "down"));
        Assert.False(touch.Contact("ipad", 1, 2, 0, "down"));
        Assert.False(touch.Contact("ipad", 1, 0, 0, "move"));
        Assert.False(touch.Contact("ipad", 1, 0, 0, "wrong"));
        Assert.Equal(0, calls);
        Assert.True(touch.Contact("ipad", 1, 0, 0, "down"));
        Assert.False(touch.Contact("other", 2, 0, 0, "down"));
        Assert.False(touch.Contact("ipad", 1, 0, 0, "down"));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void FailedInjectionReleasesOwnedContactsAndReportsFailure()
    {
        bool fail = false;
        using var touch = new TouchInjectionService(new InputService(), _ => !fail, false);
        Assert.True(touch.Contact("ipad", 1, 0.5, 0.5, "down"));
        fail = true;
        Assert.False(touch.Contact("ipad", 1, 0.6, 0.6, "move"));
        Assert.Equal(0, touch.ActiveContacts);
        Assert.NotNull(touch.LastError);
    }

    [Fact]
    public void ProtocolDispatchesNativeTouchAndTargetedErrorsAndCancellation()
    {
        using var touch = new TouchInjectionService(new InputService(), _ => true, false);
        var protocol = new InputProtocol(new InputService(), touch);
        string? target = null;
        protocol.OnClientReply += (id, _) => target = id;
        protocol.ProcessMessage("""{"type":"touch.contact","id":1,"x":0.1,"y":0.2,"state":"down"}""", "ipad");
        Assert.Equal(1, touch.ActiveContacts);
        protocol.ProcessMessage("""{"type":"touch.contact","id":2,"x":0.1,"y":0.2,"state":"down"}""", "other");
        Assert.Equal("other", target);
        protocol.ProcessMessage("""{"type":"input.release"}""", "other");
        Assert.Equal(1, touch.ActiveContacts);
        protocol.Release("ipad");
        Assert.Equal(0, touch.ActiveContacts);
        protocol.ProcessMessage("""{"type":"touch.contact","id":"bad","x":0,"y":0,"state":"down"}""");
        Assert.Equal(0, touch.ActiveContacts);
    }

    [Fact]
    public void WatchdogCancelsContactsWhenClientHeartbeatsStop()
    {
        using var touch = new TouchInjectionService(new InputService(), _ => true);
        Assert.True(touch.Contact("ipad", 1, 0.5, 0.5, "down"));
        Assert.True(SpinWait.SpinUntil(() => touch.ActiveContacts == 0, TimeSpan.FromSeconds(4)));
    }

    [Fact]
    public void OnlyLiveAuthorizedSessionCanOwnDisplayMode()
    {
        var pairing = new PairingService();
        var pair = pairing.TryPair(pairing.CurrentCode, "iPad");
        var sessions = new SessionManager(pairing);
        Assert.Null(sessions.GetAuthorizedClientId(pair.DeviceToken));
        Assert.True(sessions.AuthorizeSession("ipad", pair.DeviceToken));
        Assert.Equal("ipad", sessions.GetAuthorizedClientId(pair.DeviceToken));
        sessions.RevokeDevice(pair.DeviceToken!);
        Assert.Null(sessions.GetAuthorizedClientId(pair.DeviceToken));
    }
}
