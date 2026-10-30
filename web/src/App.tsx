import { useState, useRef, useEffect, useCallback } from 'react';

interface StatsState {
  fps: string;
  bitrate: string;
  resolution: string;
  iceState: string;
  connectionState: string;
  framesDecoded: number;
}

type ControlMode = 'touch' | 'trackpad';

export default function App() {
  const [isConnected, setIsConnected] = useState(false);
  const [isConnecting, setIsConnecting] = useState(false);
  const [controlMode, setControlMode] = useState<ControlMode>('touch');
  const [showToolbar, setShowToolbar] = useState(true);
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
  const containerRef = useRef<HTMLDivElement>(null);
  const pcRef = useRef<RTCPeerConnection | null>(null);
  const wsRef = useRef<WebSocket | null>(null);
  const dcRef = useRef<RTCDataChannel | null>(null);
  const statsTimerRef = useRef<number | null>(null);
  const lastStatsRef = useRef({ frames: 0, bytes: 0, time: 0 });

  // Virtual pointer tracking for trackpad mode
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

  const disconnect = useCallback(() => {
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
    setIsConnected(false);
    setIsConnecting(false);
    setStats((s) => ({
      ...s,
      fps: '0',
      bitrate: '0 kbps',
      connectionState: 'disconnected',
      iceState: 'disconnected',
    }));
  }, [addLog]);

  const connect = useCallback(() => {
    disconnect();
    setIsConnecting(true);
    addLog('Initiating connection...');

    const protocol = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
    const host = window.location.host || 'localhost:5443';
    const wsUrl = `${protocol}//${host}/signal`;
    addLog(`Connecting signaling WebSocket: ${wsUrl}`);

    const ws = new WebSocket(wsUrl);
    wsRef.current = ws;

    ws.onopen = async () => {
      addLog('Signaling connected. Creating RTCPeerConnection...');
      const pc = new RTCPeerConnection({ iceServers: [] });
      pcRef.current = pc;

      // Create DataChannel for remote control
      const dc = pc.createDataChannel('input', { ordered: true });
      dcRef.current = dc;

      dc.onopen = () => addLog('WebRTC DataChannel connected (low-latency input active)');
      dc.onclose = () => addLog('WebRTC DataChannel closed');

      pc.addTransceiver('video', { direction: 'recvonly' });

      pc.ontrack = (event) => {
        addLog('Remote desktop video stream active');
        if (videoRef.current && event.streams[0]) {
          videoRef.current.srcObject = event.streams[0];
          videoRef.current.play().catch((err) => addLog(`Video playback notice: ${err.message}`));
        }
      };

      pc.onconnectionstatechange = () => {
        const state = pc.connectionState;
        addLog(`Connection state: ${state}`);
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
        ws.send(JSON.stringify({ type: 'offer', sdp: offer.sdp }));
      } catch (err: unknown) {
        addLog(`Failed to negotiate WebRTC: ${err instanceof Error ? err.message : String(err)}`);
        disconnect();
      }
    };

    ws.onmessage = async (event) => {
      try {
        const msg = JSON.parse(event.data);
        if (msg.type === 'answer' && pcRef.current) {
          await pcRef.current.setRemoteDescription({ type: 'answer', sdp: msg.sdp });
        } else if (msg.type === 'candidate' && pcRef.current && msg.candidate) {
          await pcRef.current.addIceCandidate({
            candidate: msg.candidate,
            sdpMid: msg.sdpMid,
            sdpMLineIndex: msg.sdpMLineIndex,
          });
        }
      } catch (err: unknown) {
        addLog(`Signal error: ${err instanceof Error ? err.message : String(err)}`);
      }
    };

    ws.onerror = () => setIsConnecting(false);
    ws.onclose = () => setIsConnecting(false);
  }, [addLog, disconnect]);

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
        // Ignore
      }
    }, 1000);

    statsTimerRef.current = interval;
    return () => clearInterval(interval);
  }, [isConnected, stats.resolution]);

  // Keyboard listener
  useEffect(() => {
    if (!isConnected) return;

    const handleKeyDown = (e: KeyboardEvent) => {
      // Allow F12 or reload shortcuts for debugging
      if (e.key === 'F12' || (e.ctrlKey && e.key === 'r')) return;
      e.preventDefault();
      sendInput({ type: 'keyboard.key', code: e.code, state: 'down' });
    };

    const handleKeyUp = (e: KeyboardEvent) => {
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

  // Compute normalized coordinates inside video
  const getNormalizedCoords = (clientX: number, clientY: number): { x: number; y: number } | null => {
    const video = videoRef.current;
    if (!video) return null;

    const rect = video.getBoundingClientRect();
    if (rect.width === 0 || rect.height === 0) return null;

    const normX = Math.max(0, Math.min(1, (clientX - rect.left) / rect.width));
    const normY = Math.max(0, Math.min(1, (clientY - rect.top) / rect.height));

    return { x: normX, y: normY };
  };

  // Pointer / Mouse events
  const handlePointerMove = (e: React.PointerEvent) => {
    if (e.pointerType === 'touch') return; // Handled in touch events
    const coords = getNormalizedCoords(e.clientX, e.clientY);
    if (coords) {
      sendInput({ type: 'pointer.move', x: coords.x, y: coords.y });
    }
  };

  const handlePointerDown = (e: React.PointerEvent) => {
    if (e.pointerType === 'touch') return;
    const buttonName = e.button === 2 ? 'right' : e.button === 1 ? 'middle' : 'left';
    sendInput({ type: 'pointer.button', button: buttonName, state: 'down' });
  };

  const handlePointerUp = (e: React.PointerEvent) => {
    if (e.pointerType === 'touch') return;
    const buttonName = e.button === 2 ? 'right' : e.button === 1 ? 'middle' : 'left';
    sendInput({ type: 'pointer.button', button: buttonName, state: 'up' });
  };

  const handleWheel = (e: React.WheelEvent) => {
    e.preventDefault();
    sendInput({ type: 'pointer.scroll', deltaX: e.deltaX / 100, deltaY: e.deltaY / 100 });
  };

  // Touch event handlers for iPad
  const handleTouchStart = (e: React.TouchEvent) => {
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

    if (touches.length === 1 && controlMode === 'touch') {
      const coords = getNormalizedCoords(t0.clientX, t0.clientY);
      if (coords) {
        sendInput({ type: 'pointer.move', x: coords.x, y: coords.y });

        // Long press for right click (500ms)
        touchStateRef.current.longPressTimer = window.setTimeout(() => {
          sendInput({ type: 'pointer.button', button: 'right', state: 'down' });
          window.setTimeout(() => {
            sendInput({ type: 'pointer.button', button: 'right', state: 'up' });
          }, 50);
          touchStateRef.current.longPressTimer = null;
        }, 500);
      }
    }
  };

  const handleTouchMove = (e: React.TouchEvent) => {
    const touches = e.touches;
    const ts = touchStateRef.current;

    // If moved more than 8px, cancel long press
    if (ts.longPressTimer) {
      const dist = Math.hypot(touches[0].clientX - ts.startX, touches[0].clientY - ts.startY);
      if (dist > 8) {
        clearTimeout(ts.longPressTimer);
        ts.longPressTimer = null;
      }
    }

    if (touches.length === 1) {
      const t0 = touches[0];
      if (controlMode === 'touch') {
        const coords = getNormalizedCoords(t0.clientX, t0.clientY);
        if (coords) {
          sendInput({ type: 'pointer.move', x: coords.x, y: coords.y });
          if (!ts.isDrag) {
            ts.isDrag = true;
            sendInput({ type: 'pointer.button', button: 'left', state: 'down' });
          }
        }
      } else {
        // Trackpad mode: delta movement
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
      // Two-finger scroll
      const dy = (touches[0].clientY - ts.lastY) / 10;
      sendInput({ type: 'pointer.scroll', deltaX: 0, deltaY: -dy });
      ts.lastY = touches[0].clientY;
    }
  };

  const handleTouchEnd = () => {
    const ts = touchStateRef.current;
    if (ts.longPressTimer) {
      clearTimeout(ts.longPressTimer);
      ts.longPressTimer = null;
    }

    const duration = performance.now() - ts.startTime;

    if (controlMode === 'touch') {
      if (ts.isDrag) {
        sendInput({ type: 'pointer.button', button: 'left', state: 'up' });
      } else if (duration < 300 && ts.numTouches === 1) {
        // Tap = Click
        sendInput({ type: 'pointer.button', button: 'left', state: 'down' });
        setTimeout(() => sendInput({ type: 'pointer.button', button: 'left', state: 'up' }), 30);
      }
    } else {
      // Trackpad mode tap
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

  return (
    <div className="flex flex-col h-screen w-screen bg-slate-950 text-slate-100 font-sans select-none overflow-hidden touch-none">
      {/* Top Header Bar */}
      <header className="flex items-center justify-between px-3 py-1.5 bg-slate-900 border-b border-slate-800 z-20">
        <div className="flex items-center gap-2">
          <div className="w-2.5 h-2.5 rounded-full bg-blue-500 animate-pulse" />
          <span className="text-xs font-semibold tracking-wider uppercase text-slate-200">LocalDesk</span>
          <span className="text-[10px] px-1.5 py-0.5 rounded bg-slate-800 text-slate-400 border border-slate-700">M2 Input</span>
        </div>

        {/* Stats */}
        <div className="flex items-center gap-3 text-[11px] font-mono text-slate-400">
          <span className="hidden sm:inline">State: <strong className={stats.connectionState === 'connected' ? 'text-emerald-400' : 'text-amber-400'}>{stats.connectionState}</strong></span>
          <span>FPS: <strong className="text-slate-200">{stats.fps}</strong></span>
          <span className="hidden md:inline">Bitrate: <strong className="text-slate-200">{stats.bitrate}</strong></span>
          <span className="hidden lg:inline">Res: <strong className="text-slate-200">{stats.resolution}</strong></span>
        </div>

        {/* Mode & Connect buttons */}
        <div className="flex items-center gap-1.5">
          {isConnected && (
            <button
              onClick={() => setControlMode((m) => (m === 'touch' ? 'trackpad' : 'touch'))}
              className="px-2 py-1 text-[11px] font-medium rounded bg-slate-800 hover:bg-slate-700 border border-slate-700 text-slate-200 transition"
            >
              {controlMode === 'touch' ? '👆 Touch' : '🖱️ Trackpad'}
            </button>
          )}

          {isConnected ? (
            <button
              onClick={disconnect}
              className="px-2.5 py-1 text-[11px] font-medium rounded bg-rose-600 hover:bg-rose-500 text-white transition"
            >
              Disconnect
            </button>
          ) : (
            <button
              onClick={connect}
              disabled={isConnecting}
              className="px-3 py-1 text-[11px] font-medium rounded bg-emerald-600 hover:bg-emerald-500 text-white transition disabled:opacity-50"
            >
              {isConnecting ? 'Connecting...' : 'Connect'}
            </button>
          )}
        </div>
      </header>

      {/* Main Remote Display Area */}
      <main
        ref={containerRef}
        onContextMenu={(e) => e.preventDefault()}
        onPointerMove={handlePointerMove}
        onPointerDown={handlePointerDown}
        onPointerUp={handlePointerUp}
        onWheel={handleWheel}
        onTouchStart={handleTouchStart}
        onTouchMove={handleTouchMove}
        onTouchEnd={handleTouchEnd}
        className="flex-1 relative flex items-center justify-center bg-black overflow-hidden cursor-crosshair"
      >
        <video
          ref={videoRef}
          autoPlay
          playsInline
          muted
          className="w-full h-full object-contain pointer-events-none"
        />

        {!isConnected && (
          <div className="absolute inset-0 flex flex-col items-center justify-center bg-slate-950/85 backdrop-blur-xs p-6 text-center cursor-default">
            <div className="max-w-md p-6 rounded-xl border border-slate-800 bg-slate-900/95 shadow-2xl">
              <h2 className="text-lg font-semibold text-slate-100 mb-2">Remote Desktop Session</h2>
              <p className="text-xs text-slate-400 mb-5">
                Low-latency video stream and direct touch / trackpad control over WebRTC.
              </p>
              <button
                onClick={connect}
                disabled={isConnecting}
                className="w-full py-2 px-4 text-sm font-medium rounded-lg bg-blue-600 hover:bg-blue-500 text-white shadow transition disabled:opacity-50"
              >
                {isConnecting ? 'Connecting WebRTC...' : 'Start Session'}
              </button>
            </div>
          </div>
        )}
      </main>

      {/* On-screen modifier key toolbar (ideal for iPad) */}
      {isConnected && (
        <div className="bg-slate-900 border-t border-slate-800 p-1 flex items-center justify-between text-xs overflow-x-auto z-20">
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

          <button
            onClick={() => setShowToolbar((v) => !v)}
            className="px-2 py-1 text-[11px] text-slate-400 hover:text-slate-200"
          >
            {showToolbar ? 'Hide Log ▼' : 'Show Log ▲'}
          </button>
        </div>
      )}

      {/* Diagnostics Drawer */}
      {showToolbar && (
        <footer className="h-24 bg-slate-950 border-t border-slate-850 flex flex-col text-[11px] font-mono">
          <div className="flex-1 p-1.5 overflow-y-auto space-y-0.5 text-slate-400">
            {logs.length === 0 ? (
              <div className="text-slate-600 italic">No events logged yet. Press Connect to test.</div>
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
