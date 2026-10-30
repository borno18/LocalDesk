using System.Drawing;
using System.Windows.Forms;
using LocalDesk.Host.Input;
using LocalDesk.Host.Security;
using LocalDesk.Host.Streaming;

namespace LocalDesk.Host.Tray;

/// <summary>
/// Lightweight Windows system tray utility for managing LocalDesk Host state,
/// displaying pairing codes, active sessions, and audio toggle.
/// </summary>
public class TrayApplication : IDisposable
{
    private readonly PairingService _pairingService;
    private readonly SessionManager _sessionManager;
    private readonly WebRtcManager _webRtcManager;
    private readonly string _lanIp;
    private readonly int _port;

    private Thread? _trayThread;
    private NotifyIcon? _notifyIcon;
    private ContextMenuStrip? _contextMenu;
    private ToolStripMenuItem? _codeItem;
    private ToolStripMenuItem? _sessionsItem;
    private ToolStripMenuItem? _audioMuteItem;
    private readonly CancellationTokenSource _cts = new();

    public TrayApplication(
        PairingService pairingService,
        SessionManager sessionManager,
        WebRtcManager webRtcManager,
        string lanIp,
        int port)
    {
        _pairingService = pairingService;
        _sessionManager = sessionManager;
        _webRtcManager = webRtcManager;
        _lanIp = lanIp;
        _port = port;
    }

    public void Start()
    {
        _trayThread = new Thread(RunTrayMessageLoop)
        {
            IsBackground = true,
            Name = "LocalDesk.TrayThread"
        };
        _trayThread.SetApartmentState(ApartmentState.STA);
        _trayThread.Start();
    }

    private void RunTrayMessageLoop()
    {
        try
        {
            _contextMenu = new ContextMenuStrip();

            var titleItem = new ToolStripMenuItem("LocalDesk Host") { Enabled = false, Font = new Font(Control.DefaultFont, FontStyle.Bold) };
            _contextMenu.Items.Add(titleItem);

            _codeItem = new ToolStripMenuItem($"Pairing Code: {_pairingService.CurrentCode} (Click to copy)", null, (s, e) =>
            {
                ClipboardService.SetText(_pairingService.CurrentCode);
                ShowBalloon("Pairing Code Copied", $"Code {_pairingService.CurrentCode} copied to clipboard.");
            });
            _contextMenu.Items.Add(_codeItem);

            var urlItem = new ToolStripMenuItem($"URL: https://{_lanIp}:{_port} (Click to copy)", null, (s, e) =>
            {
                ClipboardService.SetText($"https://{_lanIp}:{_port}");
                ShowBalloon("URL Copied", $"URL https://{_lanIp}:{_port} copied to clipboard.");
            });
            _contextMenu.Items.Add(urlItem);

            _contextMenu.Items.Add(new ToolStripSeparator());

            _sessionsItem = new ToolStripMenuItem($"Active Sessions: {_sessionManager.ActiveSessionCount}") { Enabled = false };
            _contextMenu.Items.Add(_sessionsItem);

            _audioMuteItem = new ToolStripMenuItem("Mute Audio Stream", null, (s, e) =>
            {
                _webRtcManager.Audio.IsMuted = !_webRtcManager.Audio.IsMuted;
                if (_audioMuteItem != null)
                {
                    _audioMuteItem.Checked = _webRtcManager.Audio.IsMuted;
                }
            })
            {
                Checked = _webRtcManager.Audio.IsMuted
            };
            _contextMenu.Items.Add(_audioMuteItem);

            var regenItem = new ToolStripMenuItem("Regenerate Pairing Code", null, (s, e) =>
            {
                var newCode = _pairingService.GenerateNewCode();
                UpdateMenuText();
                ShowBalloon("New Pairing Code", $"Generated: {newCode}");
            });
            _contextMenu.Items.Add(regenItem);

            _contextMenu.Items.Add(new ToolStripSeparator());

            var exitItem = new ToolStripMenuItem("Exit LocalDesk", null, (s, e) =>
            {
                _notifyIcon?.Dispose();
                Environment.Exit(0);
            });
            _contextMenu.Items.Add(exitItem);

            _notifyIcon = new NotifyIcon
            {
                Icon = SystemIcons.Application,
                Text = $"LocalDesk Host ({_lanIp}:{_port})",
                ContextMenuStrip = _contextMenu,
                Visible = true
            };

            _notifyIcon.DoubleClick += (s, e) =>
            {
                ShowBalloon("LocalDesk Host", $"Running on https://{_lanIp}:{_port}\nPairing Code: {_pairingService.CurrentCode}");
            };

            // Periodic status update timer
            var timer = new System.Windows.Forms.Timer { Interval = 2000 };
            timer.Tick += (s, e) => UpdateMenuText();
            timer.Start();

            Application.Run();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  [Tray] System tray initialization notice: {ex.Message}");
        }
    }

    private void UpdateMenuText()
    {
        if (_codeItem != null && !_codeItem.IsDisposed)
        {
            _codeItem.Text = $"Pairing Code: {_pairingService.CurrentCode} (Click to copy)";
        }

        if (_sessionsItem != null && !_sessionsItem.IsDisposed)
        {
            _sessionsItem.Text = $"Active Sessions: {_sessionManager.ActiveSessionCount}";
        }

        if (_audioMuteItem != null && !_audioMuteItem.IsDisposed)
        {
            _audioMuteItem.Checked = _webRtcManager.Audio.IsMuted;
        }
    }

    private void ShowBalloon(string title, string text)
    {
        try
        {
            _notifyIcon?.ShowBalloonTip(3000, title, text, ToolTipIcon.Info);
        }
        catch { }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _notifyIcon?.Dispose();
        _contextMenu?.Dispose();
        _cts.Dispose();
    }
}
