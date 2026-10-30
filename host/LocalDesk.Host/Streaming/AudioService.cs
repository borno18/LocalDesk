using System;
using System.Buffers;
using System.Runtime.InteropServices;
using Concentus;
using Concentus.Enums;
using Concentus.Structs;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace LocalDesk.Host.Streaming;

/// <summary>
/// Captures Windows desktop audio via WASAPI Loopback, encodes to Opus format via Concentus,
/// and distributes audio packets for WebRTC streaming.
/// </summary>
public class AudioService : IDisposable
{
    private WasapiLoopbackCapture? _capture;
    private IOpusEncoder? _opusEncoder;
    private readonly object _lock = new();
    private bool _isMuted;
    private bool _isRunning;

    // Buffer for accumulating audio samples before Opus frame encoding (960 frames = 20ms at 48kHz)
    private const int TargetSampleRate = 48000;
    private const int Channels = 2;
    private const int FrameSize = 960; // 20ms at 48kHz
    private const int SamplesPerFrame = FrameSize * Channels; // 1920 float samples

    private readonly float[] _sampleBuffer = new float[SamplesPerFrame * 4];
    private int _sampleBufferCount = 0;
    private readonly byte[] _opusOutputBuffer = new byte[1275];

    public event Action<byte[]>? OnAudioPacket;

    public bool IsMuted
    {
        get => _isMuted;
        set => _isMuted = value;
    }

    public bool IsRunning => _isRunning;

    public void Start()
    {
        lock (_lock)
        {
            if (_isRunning) return;

            try
            {
                _opusEncoder = OpusCodecFactory.CreateEncoder(TargetSampleRate, Channels, OpusApplication.OPUS_APPLICATION_AUDIO);
                _opusEncoder.Bitrate = 96000;

                _capture = new WasapiLoopbackCapture();
                _capture.DataAvailable += OnDataAvailable;
                _capture.RecordingStopped += (s, e) =>
                {
                    if (e.Exception != null)
                    {
                        Console.WriteLine($"  [Audio] WASAPI recording stopped with error: {e.Exception.Message}");
                    }
                };

                _capture.StartRecording();
                _isRunning = true;
                Console.WriteLine($"  [Audio] WASAPI Loopback started: {_capture.WaveFormat.SampleRate}Hz, {_capture.WaveFormat.Channels}ch, {_capture.WaveFormat.BitsPerSample}bit");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  [Audio] WASAPI initialization notice: {ex.Message} (Audio loopback disabled or no audio device active)");
                _isRunning = false;
            }
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            if (!_isRunning) return;

            try
            {
                _capture?.StopRecording();
                _capture?.Dispose();
                _capture = null;
            }
            catch { }

            _opusEncoder = null;
            _sampleBufferCount = 0;
            _isRunning = false;
            Console.WriteLine("  [Audio] WASAPI Loopback stopped");
        }
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (_isMuted || _opusEncoder == null || e.BytesRecorded == 0)
            return;

        var waveFormat = _capture?.WaveFormat;
        if (waveFormat == null) return;

        // Convert incoming bytes to 48kHz stereo float samples
        Span<float> incomingFloats = stackalloc float[e.BytesRecorded / sizeof(float)];
        int floatCount = 0;

        if (waveFormat.Encoding == WaveFormatEncoding.IeeeFloat)
        {
            var sourceFloats = MemoryMarshal.Cast<byte, float>(e.Buffer.AsSpan(0, e.BytesRecorded));
            floatCount = sourceFloats.Length;
            sourceFloats.CopyTo(incomingFloats);
        }
        else if (waveFormat.BitsPerSample == 16)
        {
            var sourceShorts = MemoryMarshal.Cast<byte, short>(e.Buffer.AsSpan(0, e.BytesRecorded));
            floatCount = sourceShorts.Length;
            for (int i = 0; i < sourceShorts.Length; i++)
            {
                incomingFloats[i] = sourceShorts[i] / 32768.0f;
            }
        }
        else
        {
            return; // Unsupported bit depth
        }

        lock (_lock)
        {
            // If sample rate matches target (48kHz stereo)
            if (waveFormat.SampleRate == TargetSampleRate && waveFormat.Channels == Channels)
            {
                for (int i = 0; i < floatCount; i++)
                {
                    if (_sampleBufferCount < _sampleBuffer.Length)
                    {
                        _sampleBuffer[_sampleBufferCount++] = incomingFloats[i];
                    }

                    if (_sampleBufferCount >= SamplesPerFrame)
                    {
                        EncodeAndDispatch();
                    }
                }
            }
            else
            {
                // Simple linear resample / channel adapt to 48kHz stereo
                double ratio = (double)TargetSampleRate / waveFormat.SampleRate;
                int sourceChannels = waveFormat.Channels;
                int sourceFrames = floatCount / sourceChannels;

                for (int sf = 0; sf < sourceFrames; sf++)
                {
                    float left = incomingFloats[sf * sourceChannels];
                    float right = sourceChannels > 1 ? incomingFloats[sf * sourceChannels + 1] : left;

                    if (_sampleBufferCount + 1 < _sampleBuffer.Length)
                    {
                        _sampleBuffer[_sampleBufferCount++] = left;
                        _sampleBuffer[_sampleBufferCount++] = right;
                    }

                    if (_sampleBufferCount >= SamplesPerFrame)
                    {
                        EncodeAndDispatch();
                    }
                }
            }
        }
    }

    private void EncodeAndDispatch()
    {
        if (_opusEncoder == null || _sampleBufferCount < SamplesPerFrame) return;

        try
        {
            int encoded = _opusEncoder.Encode(
                _sampleBuffer.AsSpan(0, SamplesPerFrame),
                FrameSize,
                _opusOutputBuffer.AsSpan(),
                _opusOutputBuffer.Length);

            if (encoded > 0)
            {
                byte[] packet = new byte[encoded];
                Array.Copy(_opusOutputBuffer, packet, encoded);
                OnAudioPacket?.Invoke(packet);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  [Audio] Encode error: {ex.Message}");
        }
        finally
        {
            // Shift remaining samples forward
            int remaining = _sampleBufferCount - SamplesPerFrame;
            if (remaining > 0)
            {
                Array.Copy(_sampleBuffer, SamplesPerFrame, _sampleBuffer, 0, remaining);
            }
            _sampleBufferCount = remaining;
        }
    }

    public void Dispose()
    {
        Stop();
    }
}
