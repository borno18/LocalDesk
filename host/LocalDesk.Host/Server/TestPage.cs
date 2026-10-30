namespace LocalDesk.Host.Server;

/// <summary>
/// Embedded test page for M0 WebRTC verification.
/// This page handles WebRTC signaling and displays the test-pattern video.
/// Will be replaced by the React PWA in M3.
/// </summary>
public static class TestPage
{
    public const string Html = """
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0, user-scalable=no">
    <title>LocalDesk — M0 Test</title>
    <style>
        * { margin: 0; padding: 0; box-sizing: border-box; }
        body {
            background: #0a0a0f;
            color: #e0e0e0;
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', system-ui, sans-serif;
            min-height: 100vh;
            display: flex;
            flex-direction: column;
            align-items: center;
            padding: 20px;
        }
        h1 {
            font-size: 1.5rem;
            font-weight: 600;
            margin-bottom: 4px;
            color: #fff;
        }
        .subtitle {
            font-size: 0.85rem;
            color: #888;
            margin-bottom: 20px;
        }
        .status-bar {
            display: flex;
            gap: 16px;
            align-items: center;
            margin-bottom: 16px;
            font-size: 0.85rem;
        }
        .status-dot {
            width: 10px;
            height: 10px;
            border-radius: 50%;
            display: inline-block;
            margin-right: 6px;
        }
        .status-dot.disconnected { background: #666; }
        .status-dot.connecting { background: #f59e0b; animation: pulse 1s infinite; }
        .status-dot.connected { background: #22c55e; }
        .status-dot.failed { background: #ef4444; }
        @keyframes pulse {
            0%, 100% { opacity: 1; }
            50% { opacity: 0.4; }
        }
        .video-container {
            position: relative;
            background: #111;
            border: 1px solid #333;
            border-radius: 8px;
            overflow: hidden;
            width: 100%;
            max-width: 1280px;
            aspect-ratio: 16/9;
        }
        video {
            width: 100%;
            height: 100%;
            object-fit: contain;
            background: #000;
        }
        .overlay {
            position: absolute;
            top: 12px;
            left: 12px;
            background: rgba(0,0,0,0.7);
            padding: 8px 12px;
            border-radius: 6px;
            font-size: 0.75rem;
            font-family: 'SF Mono', 'Cascadia Code', monospace;
            color: #aaa;
            pointer-events: none;
        }
        .controls {
            margin-top: 16px;
            display: flex;
            gap: 12px;
            flex-wrap: wrap;
            justify-content: center;
        }
        button {
            background: #1a1a2e;
            border: 1px solid #333;
            color: #e0e0e0;
            padding: 10px 20px;
            border-radius: 8px;
            font-size: 0.9rem;
            cursor: pointer;
            transition: all 0.15s;
        }
        button:hover { background: #252545; border-color: #555; }
        button:active { transform: scale(0.97); }
        button.primary { background: #1e40af; border-color: #3b82f6; }
        button.primary:hover { background: #2563eb; }
        button.danger { background: #7f1d1d; border-color: #ef4444; }
        button.danger:hover { background: #991b1b; }
        .log {
            margin-top: 20px;
            width: 100%;
            max-width: 1280px;
            background: #111;
            border: 1px solid #222;
            border-radius: 8px;
            padding: 12px;
            font-family: 'SF Mono', 'Cascadia Code', monospace;
            font-size: 0.75rem;
            max-height: 200px;
            overflow-y: auto;
            color: #888;
        }
        .log .info { color: #60a5fa; }
        .log .success { color: #22c55e; }
        .log .error { color: #ef4444; }
        .log .warn { color: #f59e0b; }
        .stats-grid {
            display: grid;
            grid-template-columns: repeat(auto-fit, minmax(120px, 1fr));
            gap: 8px;
            margin-top: 12px;
            width: 100%;
            max-width: 1280px;
        }
        .stat-card {
            background: #111;
            border: 1px solid #222;
            border-radius: 6px;
            padding: 10px;
            text-align: center;
        }
        .stat-label { font-size: 0.7rem; color: #666; text-transform: uppercase; }
        .stat-value { font-size: 1.1rem; color: #fff; margin-top: 2px; }
    </style>
</head>
<body>
    <h1>🖥️ LocalDesk</h1>
    <p class="subtitle">M0 — WebRTC Test Pattern</p>

    <div class="status-bar">
        <span><span class="status-dot disconnected" id="statusDot"></span><span id="statusText">Disconnected</span></span>
        <span id="resolution">—</span>
    </div>

    <div class="video-container">
        <video id="remoteVideo" autoplay playsinline muted></video>
        <div class="overlay" id="videoOverlay">Waiting for connection...</div>
    </div>

    <div class="controls">
        <button class="primary" id="connectBtn" onclick="connect()">Connect</button>
        <button class="danger" id="disconnectBtn" onclick="disconnect()" disabled>Disconnect</button>
    </div>

    <div class="stats-grid">
        <div class="stat-card">
            <div class="stat-label">State</div>
            <div class="stat-value" id="statState">—</div>
        </div>
        <div class="stat-card">
            <div class="stat-label">ICE</div>
            <div class="stat-value" id="statIce">—</div>
        </div>
        <div class="stat-card">
            <div class="stat-label">Frames</div>
            <div class="stat-value" id="statFrames">—</div>
        </div>
        <div class="stat-card">
            <div class="stat-label">FPS</div>
            <div class="stat-value" id="statFps">—</div>
        </div>
        <div class="stat-card">
            <div class="stat-label">Bitrate</div>
            <div class="stat-value" id="statBitrate">—</div>
        </div>
        <div class="stat-card">
            <div class="stat-label">Codec</div>
            <div class="stat-value" id="statCodec">—</div>
        </div>
    </div>

    <div class="log" id="logPanel"></div>

<script>
    let pc = null;
    let ws = null;
    let statsInterval = null;
    let lastBytesReceived = 0;
    let lastFramesDecoded = 0;
    let lastStatsTime = 0;

    function log(msg, level = 'info') {
        const panel = document.getElementById('logPanel');
        const time = new Date().toLocaleTimeString();
        panel.innerHTML += `<div class="${level}">[${time}] ${msg}</div>`;
        panel.scrollTop = panel.scrollHeight;
        console.log(`[${level}] ${msg}`);
    }

    function setStatus(state) {
        const dot = document.getElementById('statusDot');
        const text = document.getElementById('statusText');
        dot.className = 'status-dot ' + state;
        text.textContent = state.charAt(0).toUpperCase() + state.slice(1);
        document.getElementById('statState').textContent = state;
    }

    async function connect() {
        log('Starting connection...', 'info');
        setStatus('connecting');

        document.getElementById('connectBtn').disabled = true;
        document.getElementById('disconnectBtn').disabled = false;

        try {
            // 1. Connect WebSocket for signaling
            const wsProtocol = location.protocol === 'https:' ? 'wss:' : 'ws:';
            const wsUrl = `${wsProtocol}//${location.host}/signal`;
            log(`Connecting to signaling server: ${wsUrl}`);

            ws = new WebSocket(wsUrl);

            ws.onopen = async () => {
                log('WebSocket connected', 'success');

                // 2. Create RTCPeerConnection
                pc = new RTCPeerConnection({
                    iceServers: [] // LAN only, no STUN/TURN needed
                });

                // Add transceiver for receiving video
                pc.addTransceiver('video', { direction: 'recvonly' });

                pc.ontrack = (event) => {
                    log('Received remote video track!', 'success');
                    const video = document.getElementById('remoteVideo');
                    video.srcObject = event.streams[0];
                    document.getElementById('videoOverlay').style.display = 'none';

                    video.onloadedmetadata = () => {
                        const res = `${video.videoWidth}×${video.videoHeight}`;
                        document.getElementById('resolution').textContent = res;
                        log(`Video resolution: ${res}`, 'info');
                    };
                };

                pc.onconnectionstatechange = () => {
                    log(`Connection state: ${pc.connectionState}`);
                    setStatus(pc.connectionState);

                    if (pc.connectionState === 'connected') {
                        log('🎉 WebRTC connected! Video should be streaming.', 'success');
                        startStats();
                    } else if (pc.connectionState === 'failed' || pc.connectionState === 'disconnected') {
                        log('Connection lost', 'error');
                        stopStats();
                    }
                };

                pc.oniceconnectionstatechange = () => {
                    document.getElementById('statIce').textContent = pc.iceConnectionState;
                    log(`ICE state: ${pc.iceConnectionState}`);
                };

                pc.onicecandidate = (event) => {
                    if (event.candidate) {
                        log(`Sending ICE candidate: ${event.candidate.candidate.substring(0, 60)}...`);
                        ws.send(JSON.stringify({
                            type: 'candidate',
                            candidate: event.candidate.candidate,
                            sdpMid: event.candidate.sdpMid,
                            sdpMLineIndex: event.candidate.sdpMLineIndex
                        }));
                    }
                };

                // 3. Create and send offer
                const offer = await pc.createOffer();
                await pc.setLocalDescription(offer);

                log('Sending SDP offer...');
                ws.send(JSON.stringify({
                    type: 'offer',
                    sdp: offer.sdp
                }));
            };

            ws.onmessage = async (event) => {
                const msg = JSON.parse(event.data);

                switch (msg.type) {
                    case 'answer':
                        log('Received SDP answer');
                        await pc.setRemoteDescription({
                            type: 'answer',
                            sdp: msg.sdp
                        });
                        break;

                    case 'candidate':
                        log('Received ICE candidate');
                        if (msg.candidate) {
                            await pc.addIceCandidate({
                                candidate: msg.candidate,
                                sdpMid: msg.sdpMid,
                                sdpMLineIndex: msg.sdpMLineIndex
                            });
                        }
                        break;

                    case 'error':
                        log(`Server error: ${msg.data}`, 'error');
                        break;

                    default:
                        log(`Unknown message: ${msg.type}`, 'warn');
                }
            };

            ws.onerror = (event) => {
                log('WebSocket error', 'error');
            };

            ws.onclose = () => {
                log('WebSocket closed', 'warn');
            };

        } catch (err) {
            log(`Error: ${err.message}`, 'error');
            setStatus('failed');
            document.getElementById('connectBtn').disabled = false;
        }
    }

    function disconnect() {
        log('Disconnecting...', 'warn');
        stopStats();

        if (pc) {
            pc.close();
            pc = null;
        }
        if (ws) {
            ws.close();
            ws = null;
        }

        document.getElementById('remoteVideo').srcObject = null;
        document.getElementById('videoOverlay').style.display = 'block';
        document.getElementById('videoOverlay').textContent = 'Disconnected';
        setStatus('disconnected');

        document.getElementById('connectBtn').disabled = false;
        document.getElementById('disconnectBtn').disabled = true;

        // Reset stats
        document.getElementById('statFrames').textContent = '—';
        document.getElementById('statFps').textContent = '—';
        document.getElementById('statBitrate').textContent = '—';
        document.getElementById('statCodec').textContent = '—';
        document.getElementById('statIce').textContent = '—';
    }

    function startStats() {
        lastStatsTime = performance.now();
        lastBytesReceived = 0;
        lastFramesDecoded = 0;

        statsInterval = setInterval(async () => {
            if (!pc) return;

            const stats = await pc.getStats();
            const now = performance.now();
            const elapsed = (now - lastStatsTime) / 1000;

            stats.forEach(report => {
                if (report.type === 'inbound-rtp' && report.kind === 'video') {
                    const frames = report.framesDecoded || 0;
                    const bytes = report.bytesReceived || 0;

                    const fps = ((frames - lastFramesDecoded) / elapsed).toFixed(1);
                    const bitrate = (((bytes - lastBytesReceived) * 8) / elapsed / 1000).toFixed(0);

                    document.getElementById('statFrames').textContent = frames;
                    document.getElementById('statFps').textContent = fps;
                    document.getElementById('statBitrate').textContent = bitrate + ' kbps';

                    lastFramesDecoded = frames;
                    lastBytesReceived = bytes;
                }
                if (report.type === 'codec' && report.mimeType) {
                    document.getElementById('statCodec').textContent =
                        report.mimeType.replace('video/', '');
                }
            });

            lastStatsTime = now;
        }, 1000);
    }

    function stopStats() {
        if (statsInterval) {
            clearInterval(statsInterval);
            statsInterval = null;
        }
    }

    log('LocalDesk M0 test page loaded. Click Connect to start.', 'info');
</script>
</body>
</html>
""";
}

