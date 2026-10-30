using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using LocalDesk.Host.Capture;
using LocalDesk.Host.Input;
using SIPSorcery.Net;
using SIPSorceryMedia.Abstractions;
using SIPSorceryMedia.FFmpeg;

namespace LocalDesk.Host.Streaming;

/// <summary>
/// Manages WebRTC peer connections, live desktop video streaming, and remote input handling.
/// </summary>
public class WebRtcManager : IDisposable
{
    private static bool _ffmpegInitialized;
    private static readonly object _initLock = new();

    private readonly InputService _inputService = new();
    private readonly InputProtocol _inputProtocol;
    private readonly TouchInjectionService _touch;
    private readonly VirtualDisplayService _virtualDisplay = new();
    private readonly SemaphoreSlim _displayModeLock = new(1, 1);
    private string? _displayModeOwner;
    private int _displayGeneration;
    private string? _selectedDisplayName;
    private readonly AudioService _audioService = new();

    private readonly ConcurrentDictionary<string, RTCPeerConnection> _sessions = new();
    private readonly ConcurrentDictionary<string, RTCDataChannel> _dataChannels = new();
    private readonly CancellationTokenSource _cts = new();
    private Task? _streamingTask;
    private int _frameCount;
    private volatile bool _forceKeyFrame = true;

    private int _targetWidth = 1920;
    private int _targetHeight = 1080;
    private int _targetFps = 60;
    private int _targetBitrate = 8000;
    private int _displayIndex = 0;
    private CaptureService? _activeCapture;

    public void SetProfile(string profile)
    {
        switch (profile.ToLowerInvariant())
        {
            case "smooth":
                _targetWidth = 1280;
                _targetHeight = 720;
                _targetFps = 60;
                _targetBitrate = 4000;
                break;
            case "ipad":
                _targetWidth = 1728;
                _targetHeight = 1200;
                _targetFps = 60;
                _targetBitrate = 8000;
                break;
            case "quality":
                _targetWidth = 2560;
                _targetHeight = 1440;
                _targetFps = 30;
                _targetBitrate = 14000;
                break;
            case "balanced":
            default:
                _targetWidth = 1920;
                _targetHeight = 1080;
                _targetFps = 60;
                _targetBitrate = 8000;
                break;
        }

        _activeCapture?.SetProfile(_targetWidth, _targetHeight, _targetFps);
        Console.WriteLine($"  [Video] Quality profile changed to '{profile}': {_targetWidth}x{_targetHeight} @ {_targetFps} FPS ({_targetBitrate} kbps)");
    }

    public void SwitchDisplay(int displayIndex)
    {
        var selected = DisplayManager.GetDisplays().FirstOrDefault(d => d.Index == displayIndex)
            ?? throw new ArgumentException("The selected display is no longer connected");
        foreach (var client in _sessions.Keys) _inputProtocol.Release(client);
        _displayIndex = displayIndex;
        _selectedDisplayName = selected.Name;
        ApplyInputBounds(selected);
        _activeCapture?.SwitchDisplay(displayIndex);
        Interlocked.Increment(ref _displayGeneration);
        _forceKeyFrame = true;
        Console.WriteLine($"  [Video] Selected {selected.Name} at ({selected.Left},{selected.Top})");
    }

    private void ApplyInputBounds(DisplayInfo display)
    {
        if (_inputService.ScreenLeft != display.Left || _inputService.ScreenTop != display.Top ||
            _inputService.ScreenWidth != display.Width || _inputService.ScreenHeight != display.Height)
            _touch.Cancel();
        _inputService.ScreenLeft = display.Left;
        _inputService.ScreenTop = display.Top;
        _inputService.ScreenWidth = display.Width;
        _inputService.ScreenHeight = display.Height;
    }

    public async Task<DisplayInfo> SetDisplayModeAsync(string clientId, string mode, CancellationToken ct)
    {
        if (mode is not ("mirror" or "extend")) throw new ArgumentException("Display mode must be mirror or extend");
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _cts.Token);
        ct = linked.Token;
        await _displayModeLock.WaitAsync(ct);
        try
        {
            if (_displayModeOwner != null && _displayModeOwner != clientId)
                throw new InvalidOperationException("Another session owns the extended display");
            DisplayInfo selected;
            if (mode == "extend")
            {
                _displayModeOwner = clientId;
                try { selected = await _virtualDisplay.ExtendAsync(ct); }
                catch { _displayModeOwner = null; throw; }
                if (!_sessions.ContainsKey(clientId))
                {
                    _virtualDisplay.Restore();
                    _displayModeOwner = null;
                    throw new InvalidOperationException("Session disconnected while extending the desktop");
                }
            }
            else
            {
                _virtualDisplay.Restore();
                _displayModeOwner = null;
                selected = DisplayManager.GetDisplays().First(d => d.IsPrimary);
            }
            SwitchDisplay(selected.Index);
            return selected;
        }
        finally { _displayModeLock.Release(); }
    }

    public string DisplayMode => _virtualDisplay.IsExtended ? "extend" : "mirror";

    private async Task RestoreDisplayForClient(string clientId)
    {
        await _displayModeLock.WaitAsync();
        try
        {
            if (_displayModeOwner != clientId) return;
            _inputProtocol.Release(clientId);
            _virtualDisplay.Restore();
            _displayModeOwner = null;
            var primary = DisplayManager.GetDisplays().FirstOrDefault(d => d.IsPrimary);
            if (primary != null) SwitchDisplay(primary.Index);
        }
        catch (Exception ex) { Console.WriteLine($"  [Display] Restore failed: {ex.Message}"); }
        finally { _displayModeLock.Release(); }
    }

    public WebRtcManager()
    {
        _touch = new TouchInjectionService(_inputService);
        _inputProtocol = new InputProtocol(_inputService, _touch);
        _inputProtocol.OnClientReply += (clientId, json) =>
        {
            if (_dataChannels.TryGetValue(clientId, out var channel) && channel.readyState == RTCDataChannelState.open)
                channel.send(json);
        };
        _audioService.OnAudioPacket += BroadcastAudioPacket;

        // Set primary display dimensions if available
        var displays = DisplayManager.GetDisplays();
        var primary = displays.FirstOrDefault(d => d.IsPrimary) ?? displays.FirstOrDefault();
        if (primary != null)
        {
            _displayIndex = primary.Index;
            _selectedDisplayName = primary.Name;
            ApplyInputBounds(primary);
        }
    }

    public AudioService Audio => _audioService;

    private void BroadcastAudioPacket(byte[] packet)
    {
        foreach (var (_, pc) in _sessions)
        {
            if (pc.connectionState == RTCPeerConnectionState.connected)
            {
                pc.SendAudio(960, packet);
            }
        }
    }

    public static void EnsureFFmpeg()
    {
        if (_ffmpegInitialized) return;
        lock (_initLock)
        {
            if (_ffmpegInitialized) return;
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var ffmpegDir = Path.Combine(localAppData, "Microsoft", "WinGet", "Packages");
            if (Directory.Exists(ffmpegDir))
            {
                var binDirs = Directory.GetDirectories(ffmpegDir, "bin", SearchOption.AllDirectories)
                    .Where(d => File.Exists(Path.Combine(d, "avcodec-62.dll")))
                    .ToList();
                if (binDirs.Count > 0)
                {
                    FFmpegInit.Initialise(FfmpegLogLevelEnum.AV_LOG_WARNING, binDirs[0]);
                    _ffmpegInitialized = true;
                    return;
                }
            }
            FFmpegInit.Initialise(FfmpegLogLevelEnum.AV_LOG_WARNING, null);
            _ffmpegInitialized = true;
        }
    }

    /// <summary>
    /// Handle an incoming SDP offer and return an SDP answer.
    /// </summary>
    public async Task<string?> HandleOffer(string clientId, string offerSdp)
    {
        // Clean up any existing session for this client
        RemoveSession(clientId);

        var pc = CreatePeerConnection(clientId);

        var offerInit = new RTCSessionDescriptionInit
        {
            type = RTCSdpType.offer,
            sdp = offerSdp
        };

        var setResult = pc.setRemoteDescription(offerInit);
        if (setResult != SetDescriptionResultEnum.OK)
        {
            Console.WriteLine($"  [WebRTC] Failed to set remote description: {setResult}");
            pc.close();
            return null;
        }

        var answer = pc.createAnswer();
        await pc.setLocalDescription(answer);

        _sessions[clientId] = pc;

        return answer.sdp;
    }

    /// <summary>
    /// Add a remote ICE candidate for a session.
    /// </summary>
    public void AddIceCandidate(string clientId, string candidateStr)
    {
        if (!_sessions.TryGetValue(clientId, out var pc))
            return;

        // Parse candidate into RTCIceCandidateInit
        var candidate = new RTCIceCandidateInit { candidate = candidateStr };
        pc.addIceCandidate(candidate);
    }

    /// <summary>
    /// Remove and clean up a session.
    /// </summary>
    public void RemoveSession(string clientId)
    {
        _inputProtocol.Release(clientId);
        _ = RestoreDisplayForClient(clientId);
        _dataChannels.TryRemove(clientId, out _);
        if (_sessions.TryRemove(clientId, out var pc))
        {
            pc.close();
        }
    }

    private RTCPeerConnection CreatePeerConnection(string clientId)
    {
        var config = new RTCConfiguration
        {
            // For LAN-only, we only need host candidates
            iceServers = new List<RTCIceServer>()
        };

        var pc = new RTCPeerConnection(config);

        // Add H.264 video track
        // Use H.264 Constrained Baseline for Safari compatibility
        var videoFormat = new VideoFormat(
            VideoCodecsEnum.H264,
            96,
            90000,
            "profile-level-id=42e01f;packetization-mode=1;level-asymmetry-allowed=1");

        var videoTrack = new MediaStreamTrack(
            new List<VideoFormat> { videoFormat },
            MediaStreamStatusEnum.SendOnly);

        pc.addTrack(videoTrack);

        // Add Opus audio track for system audio streaming
        var audioFormat = new AudioFormat(
            AudioCodecsEnum.OPUS,
            111,
            48000,
            2,
            "minptime=10;useinbandfec=1");

        var audioTrack = new MediaStreamTrack(
            new List<AudioFormat> { audioFormat },
            MediaStreamStatusEnum.SendOnly);

        pc.addTrack(audioTrack);

        // DataChannel for low-latency remote control input
        pc.ondatachannel += (dc) =>
        {
            Console.WriteLine($"  [DataChannel] Client {clientId}: DataChannel opened ('{dc.label}')");
            _dataChannels[clientId] = dc;

            dc.onclose += () => { _inputProtocol.Release(clientId); _dataChannels.TryRemove(clientId, out _); };

            dc.onmessage += (dataChannel, protocol, data) =>
            {
                try
                {
                    var json = Encoding.UTF8.GetString(data);
                    if (_sessions.ContainsKey(clientId) && _dataChannels.TryGetValue(clientId, out var active) && active == dc)
                        _inputProtocol.ProcessMessage(json, clientId);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  [Input] Error processing client {clientId} input: {ex.Message}");
                }
            };
        };

        // Connection state logging
        pc.onconnectionstatechange += (state) =>
        {
            Console.WriteLine($"  [WebRTC] Client {clientId}: connection state → {state}");

            if (state == RTCPeerConnectionState.connected)
            {
                Console.WriteLine($"  [WebRTC] Client {clientId}: ✅ Connected! Starting video...");
                _forceKeyFrame = true;
                EnsureStreamingRunning();
            }
            else if (state == RTCPeerConnectionState.disconnected ||
                     state == RTCPeerConnectionState.failed ||
                     state == RTCPeerConnectionState.closed)
            {
                _inputProtocol.Release(clientId);
                _ = RestoreDisplayForClient(clientId);
                Console.WriteLine($"  [WebRTC] Client {clientId}: Connection ended");
            }
        };

        pc.onicecandidate += (candidate) =>
        {
            // ICE candidates are gathered automatically
            // For LAN, host candidates are sufficient
        };



        return pc;
    }

    /// <summary>
    /// Ensures the test-pattern frame generator is running.
    /// In M0 this generates colored frames. In M1+ this becomes real desktop capture.
    /// </summary>
    private void EnsureStreamingRunning()
    {
        _audioService.Start();

        if (_streamingTask != null && !_streamingTask.IsCompleted)
            return;

        _streamingTask = Task.Run(() => StreamingLoop(_cts.Token));
    }

    /// <summary>
    /// Capture desktop frames via DXGI Desktop Duplication and stream H.264 video.
    /// Falls back to standby pattern if display is locked or sleeping.
    /// </summary>
    private async Task StreamingLoop(CancellationToken ct)
    {
        Console.WriteLine($"  [Video] Live streaming pipeline started ({_targetWidth}x{_targetHeight} @ {_targetFps} FPS)");

        EnsureFFmpeg();
        using var encoder = new FFmpegVideoEncoder();
        try
        {
            encoder.SetCodec("h264_nvenc");
            Console.WriteLine("  [Video] NVIDIA NVENC hardware encoder enabled");
        }
        catch
        {
            Console.WriteLine("  [Video] Software H.264 encoder enabled (fallback)");
        }

        using var captureService = new CaptureService(_targetWidth, _targetHeight, _targetFps);
        _activeCapture = captureService;

        captureService.Initialize(_displayIndex);
        Console.WriteLine($"  [Video] Capture service state: {captureService.StatusMessage}");

        byte[]? lastGoodPixels = null;
        int generation = _displayGeneration;

        while (!ct.IsCancellationRequested)
        {
            var frameStart = DateTime.UtcNow;
            if (generation != _displayGeneration)
            {
                generation = _displayGeneration;
                lastGoodPixels = null;
            }
            if (_frameCount % 60 == 0)
            {
                var display = DisplayManager.GetDisplays().FirstOrDefault(d => d.Name == _selectedDisplayName);
                if (display != null) ApplyInputBounds(display);
            }
            int width = captureService.TargetWidth;
            int height = captureService.TargetHeight;
            int fps = _targetFps;
            uint rtpIncrement = (uint)(90000 / fps);
            var frameDuration = TimeSpan.FromMilliseconds(1000.0 / fps);

            // Periodic or on-connect keyframe for fast connection sync
            if (_forceKeyFrame || _frameCount % (fps * 2) == 0)
            {
                encoder.ForceKeyFrame();
                _forceKeyFrame = false;
            }

            byte[] currentFramePixels;

            // Try capturing live desktop
            if (captureService.TryCaptureFrame(16, out var captured) && captured != null)
            {
                width = captured.Width;
                height = captured.Height;
                currentFramePixels = captured.BgraPixels;
                lastGoodPixels = currentFramePixels;
            }
            else if (lastGoodPixels?.Length == width * height * 4)
            {
                currentFramePixels = lastGoodPixels;
            }
            else
            {
                currentFramePixels = GenerateTestPattern(width, height, _frameCount);
            }

            // Encode to H.264 Constrained Baseline
            var h264Sample = encoder.EncodeVideo(
                width,
                height,
                currentFramePixels,
                VideoPixelFormatsEnum.Bgra,
                VideoCodecsEnum.H264);

            if (h264Sample != null && h264Sample.Length > 0)
            {
                foreach (var (clientId, pc) in _sessions)
                {
                    if (pc.connectionState != RTCPeerConnectionState.connected)
                        continue;

                    try
                    {
                        // SIPSorcery SendVideo expects the frame duration in RTP timestamp units (e.g. 1500 for 60 FPS)
                        pc.SendVideo(rtpIncrement, h264Sample);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"  [Video] Error sending to {clientId}: {ex.Message}");
                    }
                }
            }

            _frameCount++;

            var elapsed = DateTime.UtcNow - frameStart;
            var sleepTime = frameDuration - elapsed;
            if (sleepTime > TimeSpan.Zero)
            {
                await Task.Delay(sleepTime, ct).ConfigureAwait(false);
            }

            if (_frameCount % (fps * 5) == 0)
            {
                Console.WriteLine($"  [Video] Frames: {_frameCount}, FPS: {fps}, Capture: {captureService.StatusMessage}, " +
                    $"Peers: {_sessions.Count(kv => kv.Value.connectionState == RTCPeerConnectionState.connected)}");
            }
        }

        _activeCapture = null;
        Console.WriteLine("  [Video] Streaming loop stopped");
    }

    /// <summary>
    /// Generate a simple test pattern as raw BGRA bytes.
    /// Shows colored bars, a moving indicator, and frame counter text.
    /// </summary>
    private static byte[] GenerateTestPattern(int width, int height, int frameNumber)
    {
        // Create raw BGRA pixel buffer
        var pixels = new byte[width * height * 4];

        // Define color bars (BGRA format)
        var colors = new (byte B, byte G, byte R)[]
        {
            (255, 255, 255), // White
            (0, 255, 255),   // Yellow (BGR)
            (255, 255, 0),   // Cyan
            (0, 255, 0),     // Green
            (255, 0, 255),   // Magenta
            (0, 0, 255),     // Red
            (255, 0, 0),     // Blue
            (0, 0, 0),       // Black
        };

        int barWidth = width / colors.Length;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int barIndex = Math.Min(x / barWidth, colors.Length - 1);
                var (b, g, r) = colors[barIndex];

                int pixelOffset = (y * width + x) * 4;
                pixels[pixelOffset + 0] = b;     // Blue
                pixels[pixelOffset + 1] = g;     // Green
                pixels[pixelOffset + 2] = r;     // Red
                pixels[pixelOffset + 3] = 255;   // Alpha
            }
        }

        // Draw a moving white bar to show animation
        int barY = (frameNumber * 4) % height;
        int barHeight = 4;
        for (int y = barY; y < Math.Min(barY + barHeight, height); y++)
        {
            for (int x = 0; x < width; x++)
            {
                int pixelOffset = (y * width + x) * 4;
                pixels[pixelOffset + 0] = 255; // B
                pixels[pixelOffset + 1] = 255; // G
                pixels[pixelOffset + 2] = 255; // R
                pixels[pixelOffset + 3] = 255; // A
            }
        }

        // Draw a bouncing box
        int boxSize = 60;
        int period = 300;
        int boxX = (int)(Math.Sin(frameNumber * 2.0 * Math.PI / period) * (width / 2 - boxSize) + width / 2);
        int boxY = (int)(Math.Cos(frameNumber * 2.0 * Math.PI / (period * 0.7)) * (height / 2 - boxSize) + height / 2);

        for (int y = Math.Max(0, boxY - boxSize / 2); y < Math.Min(height, boxY + boxSize / 2); y++)
        {
            for (int x = Math.Max(0, boxX - boxSize / 2); x < Math.Min(width, boxX + boxSize / 2); x++)
            {
                int pixelOffset = (y * width + x) * 4;
                pixels[pixelOffset + 0] = 0;     // B
                pixels[pixelOffset + 1] = 200;   // G
                pixels[pixelOffset + 2] = 0;     // R
                pixels[pixelOffset + 3] = 255;   // A
            }
        }

        return pixels;
    }

    public void Dispose()
    {
        _cts.Cancel();
        _touch.Dispose();
        _displayModeLock.Wait();
        try { _virtualDisplay.Dispose(); }
        finally { _displayModeLock.Release(); }
        _audioService.Dispose();
        foreach (var (_, pc) in _sessions)
        {
            pc.close();
        }
        _sessions.Clear();
        _dataChannels.Clear();
        _cts.Dispose();
    }
}

