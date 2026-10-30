import { useState, useRef, useEffect, useCallback } from 'react';

interface StatsState {
  fps: string;
  bitrate: string;
  resolution: string;
  iceState: string;
  connectionState: string;
  framesDecoded: number;
}

export default function App() {
  const [isConnected, setIsConnected] = useState(false);
  const [isConnecting, setIsConnecting] = useState(false);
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
  const pcRef = useRef<RTCPeerConnection | null>(null);
  const wsRef = useRef<WebSocket | null>(null);
  const statsTimerRef = useRef<number | null>(null);
  const lastStatsRef = useRef({ frames: 0, bytes: 0, time: 0 });

  const addLog = useCallback((msg: string) => {
    const time = new Date().toLocaleTimeString();
    setLogs((prev) => [...prev.slice(-49), `[${time}] ${msg}`]);
  }, []);

  const disconnect = useCallback(() => {
    addLog('Disconnecting session...');
    if (statsTimerRef.current) {
      clearInterval(statsTimerRef.current);
      statsTimerRef.current = null;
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

      pc.addTransceiver('video', { direction: 'recvonly' });

      pc.ontrack = (event) => {
        addLog('Remote video track received');
        if (videoRef.current && event.streams[0]) {
          videoRef.current.srcObject = event.streams[0];
          videoRef.current.play().catch((err) => addLog(`Video play warning: ${err.message}`));
        }
      };

      pc.onconnectionstatechange = () => {
        const state = pc.connectionState;
        addLog(`PeerConnection state: ${state}`);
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
        addLog(`ICE state: ${pc.iceConnectionState}`);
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
        addLog('Sending SDP offer...');
        ws.send(JSON.stringify({ type: 'offer', sdp: offer.sdp }));
      } catch (err: unknown) {
        addLog(`Failed to create/send offer: ${err instanceof Error ? err.message : String(err)}`);
        disconnect();
      }
    };

    ws.onmessage = async (event) => {
      try {
        const msg = JSON.parse(event.data);
        if (msg.type === 'answer' && pcRef.current) {
          addLog('Received SDP answer. Applying remote description...');
          await pcRef.current.setRemoteDescription({ type: 'answer', sdp: msg.sdp });
        } else if (msg.type === 'candidate' && pcRef.current && msg.candidate) {
          await pcRef.current.addIceCandidate({
            candidate: msg.candidate,
            sdpMid: msg.sdpMid,
            sdpMLineIndex: msg.sdpMLineIndex,
          });
        }
      } catch (err: unknown) {
        addLog(`Error parsing signal message: ${err instanceof Error ? err.message : String(err)}`);
      }
    };

    ws.onerror = () => {
      addLog('WebSocket error');
      setIsConnecting(false);
    };

    ws.onclose = () => {
      addLog('WebSocket closed');
      setIsConnecting(false);
    };
  }, [addLog, disconnect]);

  // Periodic stats poll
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
        // Ignore stats polling errors
      }
    }, 1000);

    statsTimerRef.current = interval;
    return () => clearInterval(interval);
  }, [isConnected, stats.resolution]);

  useEffect(() => {
    return () => {
      disconnect();
    };
  }, [disconnect]);

  return (
    <div className="flex flex-col h-screen w-screen bg-slate-950 text-slate-100 font-sans">
      {/* Header bar */}
      <header className="flex items-center justify-between px-4 py-2 bg-slate-900 border-b border-slate-800 select-none">
        <div className="flex items-center gap-3">
          <div className="w-3 h-3 rounded-full bg-blue-500 animate-pulse" />
          <h1 className="text-sm font-semibold tracking-wide uppercase text-slate-200">LocalDesk</h1>
          <span className="text-xs px-2 py-0.5 rounded bg-slate-800 text-slate-400 border border-slate-700">M0 PoC</span>
        </div>

        {/* Stats indicators */}
        <div className="hidden sm:flex items-center gap-4 text-xs font-mono text-slate-400">
          <span>State: <strong className={stats.connectionState === 'connected' ? 'text-emerald-400' : 'text-amber-400'}>{stats.connectionState}</strong></span>
          <span>FPS: <strong className="text-slate-200">{stats.fps}</strong></span>
          <span>Bitrate: <strong className="text-slate-200">{stats.bitrate}</strong></span>
          <span>Res: <strong className="text-slate-200">{stats.resolution}</strong></span>
        </div>

        {/* Action button */}
        <div>
          {isConnected ? (
            <button
              onClick={disconnect}
              className="px-3 py-1 text-xs font-medium rounded bg-rose-600 hover:bg-rose-500 text-white transition active:scale-95"
            >
              Disconnect
            </button>
          ) : (
            <button
              onClick={connect}
              disabled={isConnecting}
              className="px-3 py-1 text-xs font-medium rounded bg-emerald-600 hover:bg-emerald-500 text-white transition disabled:opacity-50 active:scale-95"
            >
              {isConnecting ? 'Connecting...' : 'Connect'}
            </button>
          )}
        </div>
      </header>

      {/* Main video canvas area */}
      <main className="flex-1 relative flex items-center justify-center bg-black overflow-hidden">
        <video
          ref={videoRef}
          autoPlay
          playsInline
          muted
          className="w-full h-full object-contain"
        />

        {!isConnected && (
          <div className="absolute inset-0 flex flex-col items-center justify-center bg-slate-950/80 backdrop-blur-xs p-6 text-center">
            <div className="max-w-md p-6 rounded-xl border border-slate-800 bg-slate-900/90 shadow-2xl">
              <h2 className="text-lg font-semibold text-slate-100 mb-2">Remote Display Feed</h2>
              <p className="text-xs text-slate-400 mb-6">
                Connect to stream low-latency desktop frames from the Windows host over WebRTC.
              </p>
              <button
                onClick={connect}
                disabled={isConnecting}
                className="w-full py-2.5 px-4 text-sm font-medium rounded-lg bg-blue-600 hover:bg-blue-500 text-white shadow transition disabled:opacity-50 active:scale-98"
              >
                {isConnecting ? 'Establishing WebRTC Link...' : 'Start Session'}
              </button>
            </div>
          </div>
        )}
      </main>

      {/* Diagnostic log drawer */}
      <footer className="h-28 bg-slate-900/90 border-t border-slate-800 flex flex-col text-xs font-mono">
        <div className="px-3 py-1 bg-slate-900 border-b border-slate-800/60 text-[10px] text-slate-400 uppercase tracking-wider font-semibold">
          Diagnostics & Event Log
        </div>
        <div className="flex-1 p-2 overflow-y-auto space-y-0.5 text-slate-400">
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
    </div>
  );
}

