import { useState, useRef, useEffect, useCallback } from 'react';
import { NativeTouchController, videoCoordinates } from './remoteInput';

interface StatsState {
  fps: string;
  bitrate: string;
  resolution: string;
  iceState: string;
  connectionState: string;
  framesDecoded: number;
}

type ControlMode = 'touch' | 'mouse' | 'trackpad';
interface DisplayInfo { index: number; name: string; width: number; height: number; isPrimary: boolean; isVirtual: boolean; description: string }

export default function App() {
  const [deviceToken, setDeviceToken] = useState<string | null>(() => localStorage.getItem('localdesk_token'));
  const [quality, setQuality] = useState('balanced');
  const [displays, setDisplays] = useState<DisplayInfo[]>([]);
  const [selectedDisplay, setSelectedDisplay] = useState(0);
  const [displayMode, setDisplayMode] = useState<'mirror' | 'extend'>('mirror');
  const [displayBusy, setDisplayBusy] = useState(false);
  const [displayError, setDisplayError] = useState<string | null>(null);
  const [showInstallHelp, setShowInstallHelp] = useState(false);
  const [immersive, setImmersive] = useState(false);
  const [showKeyboard, setShowKeyboard] = useState(false);
  const [isFullscreen, setIsFullscreen] = useState(false);
  const appRef = useRef<HTMLDivElement>(null);
  const keyboardRef = useRef<HTMLTextAreaElement>(null);

  // Fetch available displays from host
  useEffect(() => {
    fetch('/api/displays')
      .then((r) => r.json())
      .then((d) => setDisplays(d))
      .catch(() => {});
  }, []);

  const changeQuality = async (newQuality: string) => {
    try {
      const response = await fetch('/api/settings/profile', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${deviceToken}` },
        body: JSON.stringify({ profile: newQuality }),
      });
      if (!response.ok) throw new Error('Host rejected the quality setting. Reconnect and try again.');
      setQuality(newQuality);
      addLog(`Quality profile switched to: ${newQuality}`);
    } catch (err) {
      addLog(`Failed to change profile: ${err}`);
    }
  };

  const changeDisplay = async (index: number) => {
    nativeTouchRef.current?.release();
    try {
      const response = await fetch('/api/settings/display', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${deviceToken}` },
        body: JSON.stringify({ displayIndex: index }),
      });
      if (!response.ok) throw new Error('Display is unavailable. Refresh the monitor list and try again.');
      setSelectedDisplay(index);
      setDisplayError(null);
      addLog(`Display switched to index: ${index}`);
    } catch (err) {
      setDisplayError(String(err));
      addLog(`Failed to switch display: ${err}`);
    }
  };
  const [pairingCode, setPairingCode] = useState('');
  const [deviceName, setDeviceName] = useState(() => localStorage.getItem('localdesk_device_name') || 'iPad Air');
  const [pairingError, setPairingError] = useState<string | null>(null);

  const [isConnected, setIsConnected] = useState(false);
  const [isConnecting, setIsConnecting] = useState(false);
  const [controlMode, setControlMode] = useState<ControlMode>('touch');
  const [showToolbar, setShowToolbar] = useState(false);
  const [showModifiers, setShowModifiers] = useState(true);
  const [isAudioMuted, setIsAudioMuted] = useState(false);
  const [clipboardNotice, setClipboardNotice] = useState<string | null>(null);

  const [stats, setStats] = useState<StatsState>({
    fps: '0',
    bitrate: '0 kbps',
    resolution: '—',
    iceState: 'new',
    connectionState: 'disconnected',
    framesDecoded: 0,
  });
  const [logs, setLogs] = useState<string[]>([]);

  const videoRef = useRef<HTMLVideoElement>(null);
  const audioRef = useRef<HTMLAudioElement>(null);
  const pcRef = useRef<RTCPeerConnection | null>(null);
  const wsRef = useRef<WebSocket | null>(null);
  const dcRef = useRef<RTCDataChannel | null>(null);
  const statsTimerRef = useRef<number | null>(null);
  const lastStatsRef = useRef({ frames: 0, bytes: 0, time: 0 });

  const virtualCursorRef = useRef({ x: 0.5, y: 0.5 });
  const touchStateRef = useRef<{
    startX: number;
    startY: number;
    lastX: number;
    lastY: number;
    startTime: number;
    numTouches: number;
    longPressTimer: number | null;
    isDrag: boolean;
  }>({
    startX: 0,
    startY: 0,
    lastX: 0,
    lastY: 0,
    startTime: 0,
    numTouches: 0,
    longPressTimer: null,
    isDrag: false,
  });

  const addLog = useCallback((msg: string) => {
    const time = new Date().toLocaleTimeString();
    setLogs((prev) => [...prev.slice(-39), `[${time}] ${msg}`]);
  }, []);

  const sendInput = useCallback((msg: object) => {
    if (dcRef.current && dcRef.current.readyState === 'open') {
      dcRef.current.send(JSON.stringify(msg));
    }
  }, []);

  const nativeTouchRef = useRef<NativeTouchController | null>(null);
  if (!nativeTouchRef.current) nativeTouchRef.current = new NativeTouchController(sendInput);

  const disconnect = useCallback(() => {
    nativeTouchRef.current?.release();
    setImmersive(false);
    setShowKeyboard(false);
    addLog('Disconnecting session...');
    if (statsTimerRef.current) {
      clearInterval(statsTimerRef.current);
      statsTimerRef.current = null;
    }
    if (dcRef.current) {
      dcRef.current.close();
      dcRef.current = null;
    }
    if (pcRef.current) {
      pcRef.current.close();
      pcRef.current = null;
    }
    if (wsRef.current) {
      wsRef.current.close();
      wsRef.current = null;
    }
    if (videoRef.current) {
      videoRef.current.srcObject = null;
    }
    if (audioRef.current) {
      audioRef.current.srcObject = null;
    }
    setIsConnected(false);
    setIsConnecting(false);
    setDisplayMode('mirror');
    setStats((s) => ({
      ...s,
      fps: '0',
      bitrate: '0 kbps',
      connectionState: 'disconnected',
      iceState: 'disconnected',
    }));
  }, [addLog]);

  const startWebRtcNegotiation = useCallback(async (ws: WebSocket) => {
    addLog('Creating RTCPeerConnection...');
    const pc = new RTCPeerConnection({ iceServers: [] });
    pcRef.current = pc;

    // Create low-latency DataChannel
    const dc = pc.createDataChannel('input', { ordered: true });
    dcRef.current = dc;

    dc.onopen = () => addLog('DataChannel active (touch, keyboard & clipboard sync enabled)');
    dc.onclose = () => addLog('DataChannel closed');

    dc.onmessage = (event) => {
      try {
        const msg = JSON.parse(event.data);
        if (msg.type === 'input.error') {
          nativeTouchRef.current?.release();
          setDisplayError(msg.message || 'Windows rejected the input. Try trackpad mode.');
        }
        if (msg.type === 'clipboard.data') {
          if (msg.text) {
            navigator.clipboard?.writeText(msg.text).catch(() => {});
            setClipboardNotice('Copied remote clipboard');
            setTimeout(() => setClipboardNotice(null), 3000);
            addLog(`Remote clipboard received: ${msg.text.length > 25 ? msg.text.substring(0, 25) + '...' : msg.text}`);
          } else {
            setClipboardNotice('Remote clipboard is empty');
            setTimeout(() => setClipboardNotice(null), 3000);
          }
        }
      } catch {}
    };

    pc.addTransceiver('video', { direction: 'recvonly' });
    pc.addTransceiver('audio', { direction: 'recvonly' });

    pc.ontrack = (event) => {
      addLog(`Track received: ${event.track.kind} (${event.track.id})`);
      const stream = (event.streams && event.streams[0]) ? event.streams[0] : new MediaStream([event.track]);

      if (event.track.kind === 'video') {
        if (videoRef.current) {
          videoRef.current.srcObject = stream;
          videoRef.current.muted = true;
          videoRef.current.playsInline = true;
          videoRef.current.play().catch((err) => addLog(`Video play: ${err.message}`));
        }
      } else if (event.track.kind === 'audio') {
        if (audioRef.current) {
          audioRef.current.srcObject = stream;
          audioRef.current.play().catch((err) => addLog(`Audio play: ${err.message}`));
        }
      }
    };

    pc.onconnectionstatechange = () => {
      if (pcRef.current !== pc) return;
      const state = pc.connectionState;
      addLog(`WebRTC state: ${state}`);
      setStats((s) => ({ ...s, connectionState: state }));
      if (state === 'connected') {
        setIsConnected(true);
        setIsConnecting(false);
      } else if (state === 'failed' || state === 'disconnected' || state === 'closed') {
        setIsConnected(false);
        setIsConnecting(false);
      }
    };

    pc.oniceconnectionstatechange = () => {
      setStats((s) => ({ ...s, iceState: pc.iceConnectionState }));
    };

    pc.onicecandidate = (event) => {
      if (event.candidate && ws.readyState === WebSocket.OPEN) {
        ws.send(
          JSON.stringify({
            type: 'candidate',
            candidate: event.candidate.candidate,
            sdpMid: event.candidate.sdpMid,
            sdpMLineIndex: event.candidate.sdpMLineIndex,
          }),
        );
      }
    };

    try {
      const offer = await pc.createOffer();
      await pc.setLocalDescription(offer);
      addLog('Sending SDP offer to host...');
      ws.send(JSON.stringify({ type: 'offer', sdp: offer.sdp }));
    } catch (err: unknown) {
      addLog(`Negotiation error: ${err instanceof Error ? err.message : String(err)}`);
      disconnect();
    }
  }, [addLog, disconnect]);

  const connect = useCallback((tokenToUse?: string, pairRequest?: { code: string; deviceName: string }) => {
    disconnect();
    setIsConnecting(true);
    setPairingError(null);

    const activeToken = tokenToUse || deviceToken;
    const protocol = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
    const host = window.location.host || 'localhost:5443';
    const wsUrl = `${protocol}//${host}/signal`;

    addLog(`Connecting to host: ${wsUrl}`);
    const ws = new WebSocket(wsUrl);
    wsRef.current = ws;

    ws.onopen = () => {
      addLog('Signaling channel established.');
      if (pairRequest) {
        addLog('Submitting pairing request...');
        ws.send(JSON.stringify({ type: 'pair', ...pairRequest }));
      } else if (activeToken) {
        // Authenticate with existing token
        addLog('Authenticating with stored device token...');
        ws.send(JSON.stringify({ type: 'auth', token: activeToken }));
      } else {
        addLog('Device not paired. Pairing code required.');
        setIsConnecting(false);
      }
    };

    ws.onmessage = async (event) => {
      try {
        const msg = JSON.parse(event.data);

        switch (msg.type) {
          case 'paired': {
            addLog('Pairing approved by host!');
            const token = msg.token;
            setDeviceToken(token);
            localStorage.setItem('localdesk_token', token);
            localStorage.setItem('localdesk_device_name', deviceName);
            setPairingError(null);
            // Now proceed with WebRTC
            startWebRtcNegotiation(ws);
            break;
          }

          case 'pair_error': {
            addLog(`Pairing failed: ${msg.data}`);
            setPairingError(msg.data || 'Failed to pair with host');
            setIsConnecting(false);
            break;
          }

          case 'auth_success': {
            addLog('Device authenticated successfully.');
            startWebRtcNegotiation(ws);
            break;
          }

          case 'auth_error': {
            addLog('Device token rejected or expired.');
            setDeviceToken(null);
            localStorage.removeItem('localdesk_token');
            setPairingError('Session authorization expired. Please enter pairing code.');
            setIsConnecting(false);
            break;
          }

          case 'answer': {
            if (pcRef.current) {
              addLog('SDP answer accepted.');
              await pcRef.current.setRemoteDescription({ type: 'answer', sdp: msg.sdp });
            }
            break;
          }

          case 'candidate': {
            if (pcRef.current && msg.candidate) {
              await pcRef.current.addIceCandidate({
                candidate: msg.candidate,
                sdpMid: msg.sdpMid,
                sdpMLineIndex: msg.sdpMLineIndex,
              });
            }
            break;
          }
        }
      } catch (err: unknown) {
        addLog(`Protocol error: ${err instanceof Error ? err.message : String(err)}`);
      }
    };

    ws.onerror = () => {
      addLog('WebSocket connection failed.');
      setIsConnecting(false);
    };

    ws.onclose = () => {
      if (wsRef.current === ws) disconnect();
    };
  }, [addLog, deviceName, deviceToken, disconnect, startWebRtcNegotiation]);

  const handlePairSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!pairingCode.trim()) return;
    connect(undefined, { code: pairingCode.trim(), deviceName: deviceName.trim() });
  };

  const forgetDevice = () => {
    if (deviceToken) {
      fetch('/api/pairing/revoke', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${deviceToken}` },
        body: JSON.stringify({ token: deviceToken }),
      }).catch(() => {});
    }
    disconnect();
    setDeviceToken(null);
    localStorage.removeItem('localdesk_token');
    addLog('Device token removed and revoked on host.');
  };

  // Video stats polling
  useEffect(() => {
    if (!isConnected) return;

    lastStatsRef.current = { frames: 0, bytes: 0, time: performance.now() };

    const interval = window.setInterval(async () => {
      if (!pcRef.current) return;
      try {
        const reportList = await pcRef.current.getStats();
        const now = performance.now();
        const elapsedSec = (now - lastStatsRef.current.time) / 1000;

        reportList.forEach((report) => {
          if (report.type === 'inbound-rtp' && report.kind === 'video') {
            const frames = report.framesDecoded || 0;
            const bytes = report.bytesReceived || 0;

            const fpsVal = elapsedSec > 0 ? Math.round((frames - lastStatsRef.current.frames) / elapsedSec) : 0;
            const kbpsVal = elapsedSec > 0 ? Math.round(((bytes - lastStatsRef.current.bytes) * 8) / elapsedSec / 1000) : 0;

            let res = stats.resolution;
            if (videoRef.current && videoRef.current.videoWidth > 0) {
              res = `${videoRef.current.videoWidth}×${videoRef.current.videoHeight}`;
            }

            setStats((s) => ({
              ...s,
              fps: `${fpsVal}`,
              bitrate: `${kbpsVal} kbps`,
              resolution: res,
              framesDecoded: frames,
            }));

            lastStatsRef.current = { frames, bytes, time: now };
          }
        });
      } catch {
        // Ignore stats errors
      }
    }, 1000);

    statsTimerRef.current = interval;
    return () => clearInterval(interval);
  }, [isConnected, stats.resolution]);

  // Keyboard handler
  useEffect(() => {
    if (!isConnected) return;

    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'F12' || (e.ctrlKey && e.key === 'r')) return;
      if (e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement || e.target instanceof HTMLSelectElement) return;
      e.preventDefault();
      sendInput({ type: 'keyboard.key', code: e.code, state: 'down' });
    };

    const handleKeyUp = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement || e.target instanceof HTMLSelectElement) return;
      e.preventDefault();
      sendInput({ type: 'keyboard.key', code: e.code, state: 'up' });
    };

    window.addEventListener('keydown', handleKeyDown);
    window.addEventListener('keyup', handleKeyUp);

    return () => {
      window.removeEventListener('keydown', handleKeyDown);
      window.removeEventListener('keyup', handleKeyUp);
    };
  }, [isConnected, sendInput]);

  // Touch and pointer tracking
  const getNormalizedCoords = (clientX: number, clientY: number) => {
    const video = videoRef.current;
    return video ? videoCoordinates(video.getBoundingClientRect(), video.videoWidth, video.videoHeight, clientX, clientY) : null;
  };

  const handlePointerMove = (e: React.PointerEvent) => {
    if (!isConnected) return;
    const coords = getNormalizedCoords(e.clientX, e.clientY);
    if (!coords) return;
    if (e.pointerType === 'touch' || e.pointerType === 'pen') {
      if (controlMode === 'touch') nativeTouchRef.current?.move(e.pointerId, coords);
      return;
    }
    sendInput({ type: 'pointer.move', ...coords });
  };

  const handlePointerDown = (e: React.PointerEvent) => {
    if (!isConnected) return;
    const coords = getNormalizedCoords(e.clientX, e.clientY);
    if (!coords) return;
    if (e.pointerType === 'touch' || e.pointerType === 'pen') {
      if (controlMode === 'touch' && nativeTouchRef.current?.down(e.pointerId, coords)) {
        e.preventDefault();
        e.currentTarget.setPointerCapture(e.pointerId);
      }
      return;
    }
    e.currentTarget.setPointerCapture(e.pointerId);
    sendInput({ type: 'pointer.move', ...coords });
    const buttonName = e.button === 2 ? 'right' : e.button === 1 ? 'middle' : 'left';
    sendInput({ type: 'pointer.button', button: buttonName, state: 'down' });
  };

  const handlePointerUp = (e: React.PointerEvent) => {
    if (e.pointerType === 'touch' || e.pointerType === 'pen') {
      if (controlMode === 'touch') nativeTouchRef.current?.up(e.pointerId, e.type === 'pointercancel');
      return;
    }
    const buttonName = e.button === 2 ? 'right' : e.button === 1 ? 'middle' : 'left';
    sendInput({ type: 'pointer.button', button: buttonName, state: 'up' });
  };

  const handleWheel = (e: React.WheelEvent) => {
    e.preventDefault();
    sendInput({ type: 'pointer.scroll', deltaX: e.deltaX / 100, deltaY: e.deltaY / 100 });
  };

  const handleTouchStart = (e: React.TouchEvent) => {
    if (!isConnected || controlMode === 'touch') return;
    if (touchStateRef.current.longPressTimer) clearTimeout(touchStateRef.current.longPressTimer);
    if (touchStateRef.current.isDrag) sendInput({ type: 'pointer.button', button: 'left', state: 'up' });
    const touches = e.touches;
    const t0 = touches[0];

    touchStateRef.current = {
      startX: t0.clientX,
      startY: t0.clientY,
      lastX: t0.clientX,
      lastY: t0.clientY,
      startTime: performance.now(),
      numTouches: touches.length,
      longPressTimer: null,
      isDrag: false,
    };

    if (touches.length === 1 && controlMode === 'mouse') {
      const coords = getNormalizedCoords(t0.clientX, t0.clientY);
      if (coords) {
        sendInput({ type: 'pointer.move', x: coords.x, y: coords.y });
        touchStateRef.current.longPressTimer = window.setTimeout(() => {
          sendInput({ type: 'pointer.button', button: 'right', state: 'down' });
          window.setTimeout(() => sendInput({ type: 'pointer.button', button: 'right', state: 'up' }), 50);
          touchStateRef.current.longPressTimer = null;
          touchStateRef.current.startTime = -Infinity;
        }, 500);
      }
    }
  };

  const handleTouchMove = (e: React.TouchEvent) => {
    if (!isConnected || controlMode === 'touch') return;
    const touches = e.touches;
    const ts = touchStateRef.current;

    if (ts.longPressTimer) {
      const dist = Math.hypot(touches[0].clientX - ts.startX, touches[0].clientY - ts.startY);
      if (dist > 8) {
        clearTimeout(ts.longPressTimer);
        ts.longPressTimer = null;
      }
    }

    if (touches.length === 1) {
      const t0 = touches[0];
      if (controlMode === 'mouse') {
        const coords = getNormalizedCoords(t0.clientX, t0.clientY);
        if (coords) {
          sendInput({ type: 'pointer.move', x: coords.x, y: coords.y });
          if (!ts.isDrag && Math.hypot(t0.clientX - ts.startX, t0.clientY - ts.startY) > 8 && ts.startTime !== -Infinity) {
            ts.isDrag = true;
            sendInput({ type: 'pointer.button', button: 'left', state: 'down' });
          }
        }
      } else {
        const deltaX = (t0.clientX - ts.lastX) / window.innerWidth;
        const deltaY = (t0.clientY - ts.lastY) / window.innerHeight;
        const cur = virtualCursorRef.current;
        cur.x = Math.max(0, Math.min(1, cur.x + deltaX * 1.5));
        cur.y = Math.max(0, Math.min(1, cur.y + deltaY * 1.5));
        sendInput({ type: 'pointer.move', x: cur.x, y: cur.y });
      }
      ts.lastX = t0.clientX;
      ts.lastY = t0.clientY;
    } else if (touches.length === 2) {
      const dy = (touches[0].clientY - ts.lastY) / 10;
      sendInput({ type: 'pointer.scroll', deltaX: 0, deltaY: -dy });
      ts.lastY = touches[0].clientY;
    }
  };

  const handleTouchEnd = () => {
    if (controlMode === 'touch') return;
    const ts = touchStateRef.current;
    if (ts.longPressTimer) {
      clearTimeout(ts.longPressTimer);
      ts.longPressTimer = null;
    }
    const duration = performance.now() - ts.startTime;

    if (controlMode === 'mouse') {
      if (ts.isDrag) {
        sendInput({ type: 'pointer.button', button: 'left', state: 'up' });
      } else if (duration < 300 && ts.numTouches === 1) {
        sendInput({ type: 'pointer.button', button: 'left', state: 'down' });
        setTimeout(() => sendInput({ type: 'pointer.button', button: 'left', state: 'up' }), 30);
      }
    } else {
      if (duration < 250) {
        if (ts.numTouches === 1) {
          sendInput({ type: 'pointer.button', button: 'left', state: 'down' });
          setTimeout(() => sendInput({ type: 'pointer.button', button: 'left', state: 'up' }), 30);
        } else if (ts.numTouches === 2) {
          sendInput({ type: 'pointer.button', button: 'right', state: 'down' });
          setTimeout(() => sendInput({ type: 'pointer.button', button: 'right', state: 'up' }), 30);
        }
      }
    }
  };

  const sendKeyCombo = (code: string) => {
    sendInput({ type: 'keyboard.key', code, state: 'down' });
    setTimeout(() => sendInput({ type: 'keyboard.key', code, state: 'up' }), 60);
  };

  const sendShortcut = (modifier: string, key: string) => {
    sendInput({ type: 'keyboard.key', code: modifier, state: 'down' });
    setTimeout(() => {
      sendInput({ type: 'keyboard.key', code: key, state: 'down' });
      setTimeout(() => {
        sendInput({ type: 'keyboard.key', code: key, state: 'up' });
        sendInput({ type: 'keyboard.key', code: modifier, state: 'up' });
      }, 50);
    }, 30);
  };

  const toggleAudioMute = () => {
    setIsAudioMuted((prev) => {
      const next = !prev;
      if (audioRef.current) {
        audioRef.current.muted = next;
      }
      return next;
    });
  };

  const copyFromRemote = () => {
    if (dcRef.current?.readyState === 'open') {
      dcRef.current.send(JSON.stringify({ type: 'clipboard.get' }));
      addLog('Requested remote clipboard...');
    }
  };

  const sendClipboardToRemote = async () => {
    try {
      const text = await navigator.clipboard?.readText();
      if (text && dcRef.current?.readyState === 'open') {
        dcRef.current.send(JSON.stringify({ type: 'clipboard.set', text }));
        setClipboardNotice('Sent clipboard to host');
        setTimeout(() => setClipboardNotice(null), 2500);
        addLog(`Sent ${text.length} chars to remote clipboard`);
      }
    } catch {
      addLog('Could not read local clipboard (permission denied)');
    }
  };

  const refreshDisplays = useCallback(async () => {
    const response = await fetch('/api/displays');
    if (!response.ok) throw new Error('Could not refresh displays');
    setDisplays(await response.json());
  }, []);

  useEffect(() => {
    if (!isConnected) return;
    refreshDisplays().catch(err => setDisplayError(String(err)));
    fetch('/api/display-mode').then(r => r.json()).then(data => setDisplayMode(data.mode)).catch(() => {});
  }, [isConnected, refreshDisplays]);

  useEffect(() => {
    const release = () => {
      nativeTouchRef.current?.release();
      if (touchStateRef.current.longPressTimer) clearTimeout(touchStateRef.current.longPressTimer);
      touchStateRef.current.longPressTimer = null;
      touchStateRef.current.isDrag = false;
    };
    const visibility = () => { if (document.hidden) release(); };
    const fullscreen = () => setIsFullscreen(Boolean(document.fullscreenElement ||
      (document as Document & { webkitFullscreenElement?: Element }).webkitFullscreenElement));
    const resize = () => appRef.current?.style.setProperty('--app-height', `${window.visualViewport?.height ?? window.innerHeight}px`);
    resize();
    window.visualViewport?.addEventListener('resize', resize);
    window.addEventListener('blur', release);
    window.addEventListener('pagehide', release);
    document.addEventListener('visibilitychange', visibility);
    document.addEventListener('fullscreenchange', fullscreen);
    document.addEventListener('webkitfullscreenchange', fullscreen);
    const heartbeat = window.setInterval(() => {
      if (nativeTouchRef.current?.active) sendInput({ type: 'touch.keepalive' });
    }, 100);
    return () => {
      release();
      clearInterval(heartbeat);
      window.visualViewport?.removeEventListener('resize', resize);
      window.removeEventListener('blur', release);
      window.removeEventListener('pagehide', release);
      document.removeEventListener('visibilitychange', visibility);
      document.removeEventListener('fullscreenchange', fullscreen);
      document.removeEventListener('webkitfullscreenchange', fullscreen);
    };
  }, [controlMode, sendInput]);

  const changeDisplayMode = async (mode: 'mirror' | 'extend') => {
    nativeTouchRef.current?.release();
    setDisplayBusy(true);
    setDisplayError(null);
    try {
      const response = await fetch('/api/settings/display-mode', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${deviceToken}` },
        body: JSON.stringify({ mode }),
      });
      const data = await response.json();
      if (!response.ok) throw new Error(data.error || 'Could not change display mode. Reconnect and try again.');
      setDisplayMode(data.mode);
      setDisplays(data.displays);
      setSelectedDisplay(data.display.index);
      if (mode === 'extend') setControlMode('touch');
    } catch (err) { setDisplayError(err instanceof Error ? err.message : String(err)); }
    finally { setDisplayBusy(false); }
  };

  const toggleFullscreen = async () => {
    try {
      if (isFullscreen) {
        if (document.exitFullscreen) await document.exitFullscreen();
        else await (document as Document & { webkitExitFullscreen?: () => Promise<void> }).webkitExitFullscreen?.();
        setImmersive(false);
        return;
      }
      const root = appRef.current as (HTMLDivElement & { webkitRequestFullscreen?: () => Promise<void> }) | null;
      if (root?.requestFullscreen) await root.requestFullscreen();
      else if (root?.webkitRequestFullscreen) await root.webkitRequestFullscreen();
      else if (!window.matchMedia('(display-mode: standalone)').matches &&
        !(navigator as Navigator & { standalone?: boolean }).standalone) {
        setShowInstallHelp(true);
        return;
      }
      setImmersive(true);
      setShowModifiers(false);
      setShowToolbar(false);
    } catch {
      setShowInstallHelp(true);
    }
  };

  const openKeyboard = () => {
    setShowKeyboard(true);
    // Focus in the tap handler so iPadOS permits the software keyboard.
    keyboardRef.current?.focus();
  };

  return (
    <div ref={appRef} className="localdesk-app flex flex-col w-screen bg-slate-950 text-slate-100 font-sans select-none overflow-hidden">
      {/* Floating Header / Toolbar */}
      {!immersive && <header className="app-header flex flex-wrap items-center justify-between px-3 py-1.5 bg-slate-900 border-b border-slate-800 z-30 shadow-md">
        <div className="flex items-center gap-2">
          <div className={`w-2.5 h-2.5 rounded-full ${isConnected ? 'bg-emerald-500' : isConnecting ? 'bg-amber-500 animate-pulse' : 'bg-slate-600'}`} />
          <span className="text-xs font-semibold tracking-wider uppercase text-slate-200">LocalDesk</span>
          <button onClick={() => setShowInstallHelp(v => !v)} className="text-xs text-slate-300 px-2">iPad setup</button>
        </div>

        {/* Stats */}
        <div className="flex items-center gap-3 text-[11px] font-mono text-slate-400">
          <span className="hidden sm:inline">State: <strong className={stats.connectionState === 'connected' ? 'text-emerald-400' : 'text-amber-400'}>{stats.connectionState}</strong></span>
          <span>FPS: <strong className="text-emerald-400 font-bold">{stats.fps}</strong></span>
          <span className="hidden md:inline">Bitrate: <strong className="text-slate-200">{stats.bitrate}</strong></span>
          <span className="hidden lg:inline">Res: <strong className="text-slate-200">{stats.resolution}</strong></span>
        </div>

        <div className="flex items-center gap-1.5">
          {isConnected && (
            <>
              <select aria-label="Desktop mode" value={displayMode} disabled={displayBusy}
                onChange={e => changeDisplayMode(e.target.value as 'mirror' | 'extend')}
                className="bg-slate-800 border border-slate-700 text-xs rounded px-2 disabled:opacity-50">
                <option value="mirror">View main screen</option>
                <option value="extend">Extend to iPad</option>
              </select>
              {displayBusy && <span role="status" className="text-xs">Updating displays…</span>}
              <button onClick={toggleFullscreen} className="px-2 text-xs bg-slate-800 rounded">{isFullscreen ? 'Exit fullscreen' : 'Fullscreen'}</button>
              <button onClick={openKeyboard} className="px-2 text-xs bg-slate-800 rounded">Keyboard</button>
              <button onClick={() => setShowModifiers(v => !v)} className="px-2 text-xs bg-slate-800 rounded">{showModifiers ? 'Hide keys' : 'Show keys'}</button>
              <button onClick={() => { setImmersive(true); setShowToolbar(false); }} className="px-2 text-xs bg-slate-800 rounded">Hide controls</button>
              {/* Quality Preset Selector */}
              <select
                aria-label="Stream quality"
                value={quality}
                onChange={(e) => changeQuality(e.target.value)}
                className="bg-slate-800 hover:bg-slate-700 border border-slate-700 text-slate-300 text-[11px] rounded px-1.5 py-1 focus:outline-hidden"
              >
                <option value="ipad">iPad (1728×1200)</option>
                <option value="smooth">⚡ Smooth (720p60)</option>
                <option value="balanced">⚖️ Balanced (1080p60)</option>
                <option value="quality">✨ Quality (1440p30)</option>
              </select>

              {/* Display Selector */}
              {displays.length > 1 && (
                <select
                  aria-label="Captured monitor"
                  value={selectedDisplay}
                  onChange={(e) => changeDisplay(Number(e.target.value))}
                  className="bg-slate-800 hover:bg-slate-700 border border-slate-700 text-slate-300 text-[11px] rounded px-1.5 py-1 focus:outline-hidden"
                >
                  {displays.map((d) => (
                    <option key={d.index} value={d.index}>
                      🖥️ {d.name} ({d.width}×{d.height})
                    </option>
                  ))}
                </select>
              )}

              <button onClick={() => refreshDisplays().catch(err => setDisplayError(String(err)))} className="px-2 text-xs bg-slate-800 rounded">Refresh monitors</button>
              {/* Audio Mute Toggle */}
              <button
                onClick={toggleAudioMute}
                className={`px-2 py-1 text-[11px] font-medium rounded border transition ${
                  isAudioMuted
                    ? 'bg-rose-950/60 border-rose-800/80 text-rose-300 hover:bg-rose-900/60'
                    : 'bg-slate-800 border-slate-700 text-emerald-400 hover:bg-slate-700'
                }`}
                title="Toggle Host Audio Stream"
              >
                {isAudioMuted ? '🔇 Muted' : '🔊 Audio'}
              </button>

              <select aria-label="Input mode" value={controlMode}
                onChange={e => setControlMode(e.target.value as ControlMode)}
                className="px-2 text-xs rounded bg-slate-800 border border-slate-700 text-slate-200">
                <option value="touch">Native touch</option>
                <option value="mouse">Touch as mouse</option>
                <option value="trackpad">Trackpad</option>
              </select>
            </>
          )}

          {isConnected ? (
            <button
              onClick={disconnect}
              className="px-2.5 py-1 text-[11px] font-medium rounded bg-rose-600 hover:bg-rose-500 text-white transition active:scale-95"
            >
              Disconnect
            </button>
          ) : (
            deviceToken && (
              <button
                onClick={() => connect()}
                disabled={isConnecting}
                className="px-3 py-1 text-[11px] font-medium rounded bg-emerald-600 hover:bg-emerald-500 text-white transition disabled:opacity-50 active:scale-95"
              >
                {isConnecting ? 'Connecting...' : 'Connect'}
              </button>
            )
          )}
        </div>
      </header>}

      {/* Main Remote View or Pairing Dialog */}
      <main
        onContextMenu={(e) => e.preventDefault()}
        className="flex-1 relative flex items-center justify-center bg-black overflow-hidden cursor-crosshair"
      >
        <div className="absolute inset-0 touch-none" aria-label="Remote Windows touch surface"
        onPointerMove={handlePointerMove}
        onPointerDown={handlePointerDown}
        onPointerUp={handlePointerUp}
        onWheel={handleWheel}
        onTouchStart={handleTouchStart}
        onTouchMove={handleTouchMove}
        onTouchEnd={handleTouchEnd}
          onPointerCancel={handlePointerUp}
          onLostPointerCapture={e => nativeTouchRef.current?.up(e.pointerId, true)}
          onTouchCancel={() => { nativeTouchRef.current?.release(); handleTouchEnd(); }}>
        <video
          ref={videoRef}
          autoPlay
          playsInline
          muted
          onLoadedMetadata={() => addLog(`Video metadata: ${videoRef.current?.videoWidth}×${videoRef.current?.videoHeight}`)}
          onPlaying={() => addLog('Video rendering active')}
          className="w-full h-full object-contain pointer-events-none"
        />
        <audio
          ref={audioRef}
          autoPlay
          playsInline
          muted={isAudioMuted}
          className="hidden"
        />

        </div>
        {immersive && <button onClick={() => setImmersive(false)} className="controls-handle absolute z-30 bg-slate-900 border border-slate-600 rounded-lg px-4 text-sm text-white">Controls</button>}
        {displayError && <div role="alert" className="absolute top-4 inset-x-4 z-40 bg-slate-900 border border-rose-500 rounded-lg p-4 text-sm max-w-xl mx-auto">
          <p>{displayError}</p>
          <div className="flex gap-3 mt-2"><button onClick={() => setShowInstallHelp(true)} className="text-blue-300">Setup instructions</button>
          <button onClick={() => setDisplayError(null)} className="text-slate-200">Dismiss</button></div>
        </div>}
        {showInstallHelp && <section aria-label="iPad display setup" className="setup-panel absolute inset-3 z-50 bg-slate-900 border border-slate-700 rounded-xl p-5 overflow-y-auto max-w-xl mx-auto text-sm text-slate-200">
          <div className="flex justify-between gap-4 items-center"><h2 className="text-lg font-semibold">Use iPad as a touch monitor</h2><button onClick={() => setShowInstallHelp(false)} className="px-3 bg-slate-800 rounded">Close</button></div>
          <h3 className="font-semibold mt-5">Fullscreen on iPad</h3>
          <p className="mt-2 leading-relaxed">In Safari, tap Share → Add to Home Screen. Keep Open as Web App enabled if offered, then open LocalDesk from that icon. Pair again if asked. Use Fullscreen or Hide controls during your session.</p>
          <h3 className="font-semibold mt-5">Extend the Windows desktop</h3>
          <p className="mt-2 leading-relaxed">On the PC, run scripts/setup-virtual-display.ps1 from the LocalDesk folder, or install Virtual Display Driver using its official installer. In Virtual Driver Control, enable one virtual monitor. Reconnect here and choose Extend to iPad. Arrange its position in Windows Display Settings.</p>
          <a href="https://github.com/VirtualDrivers/Virtual-Display-Driver/releases" target="_blank" rel="noreferrer" className="inline-flex items-center text-blue-300 underline mt-2">Virtual Display Driver downloads</a>
          <h3 className="font-semibold mt-5">Touch and typing</h3>
          <p className="mt-2 leading-relaxed">Choose Native touch for tap, drag, press-and-hold, scrolling and multi-finger gestures in Windows apps that support them. Keyboard opens the iPad keyboard. Touch as mouse and Trackpad are available for apps that work better with a mouse.</p>
          <p className="mt-4 leading-relaxed text-slate-300">iPad system gestures and secure Windows screens remain controlled by their operating systems. Apple Pencil currently acts as a finger; pressure and tilt are not sent.</p>
        </section>}
        {/* Clipboard Notification Toast */}
        {clipboardNotice && (
          <div className="absolute top-4 px-3 py-1.5 rounded-full bg-blue-600/90 text-white text-xs shadow-lg backdrop-blur-xs z-40 pointer-events-none">
            📋 {clipboardNotice}
          </div>
        )}

        {/* Pairing Screen when disconnected & not paired */}
        {!isConnected && !deviceToken && (
          <div className="absolute inset-0 flex flex-col items-center justify-center bg-slate-950/90 backdrop-blur-md p-6 text-center cursor-default z-20">
            <div className="max-w-sm w-full p-6 rounded-2xl border border-slate-800 bg-slate-900/95 shadow-2xl">
              <div className="w-12 h-12 rounded-xl bg-blue-600/20 border border-blue-500/30 flex items-center justify-center mx-auto mb-3 text-2xl">
                🖥️
              </div>
              <h2 className="text-base font-semibold text-slate-100 mb-1">Pair With Windows Host</h2>
              <p className="text-xs text-slate-400 mb-5">
                Enter the 8-character code displayed on the Windows host console.
              </p>

              <form onSubmit={handlePairSubmit} className="space-y-3">
                <div>
                  <input
                    type="text"
                    value={pairingCode}
                    onChange={(e) => setPairingCode(e.target.value.toUpperCase())}
                    placeholder="ABCD-1234"
                    maxLength={9}
                    autoFocus
                    className="w-full text-center text-xl font-mono tracking-widest px-3 py-2.5 rounded-lg bg-slate-950 border border-slate-700 text-white focus:outline-hidden focus:border-blue-500 uppercase placeholder:text-slate-600"
                  />
                </div>

                <div>
                  <input
                    type="text"
                    value={deviceName}
                    onChange={(e) => setDeviceName(e.target.value)}
                    placeholder="Device name (e.g. iPad Air)"
                    className="w-full text-xs text-center px-3 py-1.5 rounded-lg bg-slate-950 border border-slate-800 text-slate-300 focus:outline-hidden focus:border-slate-700 placeholder:text-slate-600"
                  />
                </div>

                {pairingError && (
                  <div className="p-2 rounded bg-rose-950/60 border border-rose-800/60 text-rose-300 text-[11px] leading-tight">
                    {pairingError}
                  </div>
                )}

                <button
                  type="submit"
                  disabled={isConnecting || !pairingCode.trim()}
                  className="w-full py-2.5 px-4 text-xs font-semibold rounded-lg bg-blue-600 hover:bg-blue-500 text-white shadow-lg shadow-blue-900/20 transition disabled:opacity-50 active:scale-98"
                >
                  {isConnecting ? 'Authenticating...' : 'Pair & Connect'}
                </button>
              </form>
            </div>
          </div>
        )}

        {/* Reconnect prompt if already paired */}
        {!isConnected && deviceToken && (
          <div className="absolute inset-0 flex flex-col items-center justify-center bg-slate-950/85 backdrop-blur-xs p-6 text-center cursor-default z-20">
            <div className="max-w-sm w-full p-6 rounded-2xl border border-slate-800 bg-slate-900/95 shadow-2xl">
              <div className="w-10 h-10 rounded-full bg-emerald-500/10 border border-emerald-500/20 flex items-center justify-center mx-auto mb-2 text-xl text-emerald-400">
                ✓
              </div>
              <h2 className="text-base font-semibold text-slate-100 mb-1">Paired Device</h2>
              <p className="text-xs text-slate-400 mb-5">
                Ready to resume session with Windows 11 host.
              </p>

              <div className="space-y-2">
                <button
                  onClick={() => connect()}
                  disabled={isConnecting}
                  className="w-full py-2.5 px-4 text-xs font-semibold rounded-lg bg-emerald-600 hover:bg-emerald-500 text-white shadow transition disabled:opacity-50 active:scale-98"
                >
                  {isConnecting ? 'Connecting WebRTC...' : 'Start Session'}
                </button>

                <button
                  onClick={forgetDevice}
                  className="w-full py-1.5 px-4 text-[11px] text-slate-400 hover:text-rose-400 transition"
                >
                  Unpair / Forget Device
                </button>
              </div>
            </div>
          </div>
        )}
      </main>

      {/* On-Screen Modifier Keys Bar */}
      {isConnected && showModifiers && !immersive && (
        <div className="bg-slate-900 border-t border-slate-800 px-2 py-1 flex items-center justify-between text-xs overflow-x-auto z-20">
          <div className="flex items-center gap-1">
            <button onClick={() => sendKeyCombo('Escape')} className="px-2 py-1 bg-slate-800 hover:bg-slate-700 active:bg-blue-600 rounded text-slate-300 font-mono text-[11px]">Esc</button>
            <button onClick={() => sendKeyCombo('Tab')} className="px-2 py-1 bg-slate-800 hover:bg-slate-700 active:bg-blue-600 rounded text-slate-300 font-mono text-[11px]">Tab</button>
            <button onClick={() => sendKeyCombo('MetaLeft')} className="px-2 py-1 bg-slate-800 hover:bg-slate-700 active:bg-blue-600 rounded text-slate-300 font-mono text-[11px]">Win</button>
            <button onClick={() => sendKeyCombo('Enter')} className="px-2 py-1 bg-slate-800 hover:bg-slate-700 active:bg-blue-600 rounded text-slate-300 font-mono text-[11px]">↵ Enter</button>
            <button onClick={() => sendKeyCombo('Backspace')} className="px-2 py-1 bg-slate-800 hover:bg-slate-700 active:bg-blue-600 rounded text-slate-300 font-mono text-[11px]">⌫ Del</button>
          </div>

          <div className="flex items-center gap-1 border-l border-slate-800 pl-2">
            <button onClick={() => sendShortcut('ControlLeft', 'KeyC')} className="px-2 py-1 bg-slate-800 hover:bg-slate-700 active:bg-blue-600 rounded text-slate-300 font-mono text-[11px]">Ctrl+C</button>
            <button onClick={() => sendShortcut('ControlLeft', 'KeyV')} className="px-2 py-1 bg-slate-800 hover:bg-slate-700 active:bg-blue-600 rounded text-slate-300 font-mono text-[11px]">Ctrl+V</button>
            <button onClick={() => sendShortcut('ControlLeft', 'KeyZ')} className="px-2 py-1 bg-slate-800 hover:bg-slate-700 active:bg-blue-600 rounded text-slate-300 font-mono text-[11px]">Ctrl+Z</button>
            <button onClick={() => sendShortcut('ControlLeft', 'KeyA')} className="px-2 py-1 bg-slate-800 hover:bg-slate-700 active:bg-blue-600 rounded text-slate-300 font-mono text-[11px]">Ctrl+A</button>
          </div>

          <div className="flex items-center gap-1 border-l border-slate-800 pl-2">
            <button
              onClick={sendClipboardToRemote}
              className="px-2 py-1 bg-slate-800 hover:bg-slate-700 active:bg-blue-600 rounded text-slate-300 font-sans text-[11px]"
              title="Read iPad clipboard and paste onto Windows desktop"
            >
              📋 Paste to PC
            </button>
            <button
              onClick={copyFromRemote}
              className="px-2 py-1 bg-slate-800 hover:bg-slate-700 active:bg-blue-600 rounded text-slate-300 font-sans text-[11px]"
              title="Copy Windows clipboard to iPad"
            >
              📥 Copy from PC
            </button>
          </div>

          <div className="flex items-center gap-2 pl-2">
            <button
              onClick={() => setShowToolbar((v) => !v)}
              className="px-2 py-1 text-[11px] text-slate-400 hover:text-slate-200"
            >
              {showToolbar ? 'Hide Log' : 'Logs'}
            </button>
          </div>
        </div>
      )}

      <div className={showKeyboard ? 'keyboard-bar flex items-center gap-2 bg-slate-900 p-2 z-40' : 'keyboard-parked'}>
        <textarea ref={keyboardRef} aria-label="Type on Windows" rows={1} autoCapitalize="off" autoCorrect="off" spellCheck={false}
          placeholder="Type on Windows…" className="flex-1 bg-slate-800 rounded px-3 py-2 text-base resize-none"
          defaultValue="​"
          onChange={e => {
            const event = e.nativeEvent as InputEvent;
            if (event.isComposing) return;
            const value = e.currentTarget.value.replaceAll('​', '');
            if (event.inputType?.startsWith('delete')) sendKeyCombo('Backspace');
            if (value) sendInput({ type: 'keyboard.text', text: value });
            e.currentTarget.value = '​';
          }}
          onCompositionEnd={e => { const value = e.currentTarget.value.replaceAll('​', ''); if (value) sendInput({ type: 'keyboard.text', text: value }); e.currentTarget.value = '​'; }}
          onKeyDown={e => {
            if (e.key === 'Backspace' || e.key === 'Enter') { e.preventDefault(); sendKeyCombo(e.key === 'Enter' ? 'Enter' : 'Backspace'); }
          }} />
        <button onClick={() => { setShowKeyboard(false); keyboardRef.current?.blur(); }} className="px-3">Done</button>
      </div>
      {/* Diagnostics Drawer */}
      {showToolbar && (
        <footer className="h-24 bg-slate-950 border-t border-slate-850 flex flex-col text-[11px] font-mono z-20">
          <div className="flex-1 p-1.5 overflow-y-auto space-y-0.5 text-slate-400">
            {logs.length === 0 ? (
              <div className="text-slate-600 italic">No events logged yet.</div>
            ) : (
              logs.map((log, i) => (
                <div key={i} className="leading-tight hover:text-slate-200">
                  {log}
                </div>
              ))
            )}
          </div>
        </footer>
      )}
    </div>
  );
}
