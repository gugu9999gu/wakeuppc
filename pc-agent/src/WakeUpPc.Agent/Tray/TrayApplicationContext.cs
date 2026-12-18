using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
using WakeUpPc.Agent.Config;
using WakeUpPc.Agent.Monitoring;
using WakeUpPc.Agent.Server;
using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Tray;

public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly AgentSettingsStore _settingsStore;
    private readonly ActivityStateTracker _tracker;
    private readonly RawInputMessageWindow _rawInputWindow;
    private readonly SessionLockWatcher _lockWatcher;
    private readonly ActivityBroadcaster _broadcaster;
    private readonly AgentWebHost _webHost;
    private readonly LanDiscoveryResponder _discoveryResponder;
    private readonly RelayBridgeClient _relayClient;

    private readonly NotifyIcon _notifyIcon;
    private readonly SynchronizationContext? _uiSyncContext;
    private readonly ToolStripMenuItem _hardwareMenuItem;
    private readonly Icon _activeIcon;
    private readonly Icon _idleIcon;
    private readonly Icon _lockedIcon;

    private AgentSettings _settings;
    private StatusForm? _statusForm;
    private bool _exiting;

    public TrayApplicationContext(AgentSettingsStore settingsStore, bool startMinimized)
    {
        _settingsStore = settingsStore;
        _uiSyncContext = SynchronizationContext.Current;
        _settings = _settingsStore.LoadOrCreate();

        _tracker = new ActivityStateTracker(
            deviceId: _settings.DeviceId,
            hostName: _settings.EffectiveHostName,
            idleThresholdSeconds: _settings.IdleThresholdSeconds,
            hardwareMonitoringEnabled: _settings.HardwareMonitoringEnabled,
            osIdleProvider: RawInputNative.GetSystemIdleDuration);

        _rawInputWindow = new RawInputMessageWindow(_tracker);
        _lockWatcher = new SessionLockWatcher(_tracker);

        var hardwareSampler = new LightweightHardwareSampler();
        _broadcaster = new ActivityBroadcaster(_tracker, hardwareSampler);
        var commandExecutor = new RemoteCommandExecutor(_lockWatcher, _tracker);

        _webHost = new AgentWebHost(() => _settings, _broadcaster, commandExecutor);
        _discoveryResponder = new LanDiscoveryResponder(() => _settings);
        _relayClient = new RelayBridgeClient(() => _settings, _broadcaster, commandExecutor);

        _activeIcon = TrayIconFactory.CreateStatusIcon(Color.FromArgb(52, 211, 153));
        _idleIcon = TrayIconFactory.CreateStatusIcon(Color.FromArgb(148, 163, 184));
        _lockedIcon = TrayIconFactory.CreateStatusIcon(Color.FromArgb(251, 191, 36));

        _hardwareMenuItem = new ToolStripMenuItem("초경량 하드웨어 사용률 측정")
        {
            Checked = _settings.HardwareMonitoringEnabled,
            CheckOnClick = true
        };
        _hardwareMenuItem.CheckedChanged += (_, _) =>
        {
            _settings.HardwareMonitoringEnabled = _hardwareMenuItem.Checked;
            _settingsStore.Save(_settings);
            _tracker.SetHardwareMonitoringEnabled(_settings.HardwareMonitoringEnabled);
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("상태 및 페어링 창 열기", null, (_, _) => ShowStatusWindow());
        menu.Items.Add("Android 페어링 코드 복사", null, (_, _) => CopyPairingCodeQuick());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_hardwareMenuItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("종료", null, (_, _) => ShutdownAndExit());

        _notifyIcon = new NotifyIcon
        {
            Icon = _activeIcon,
            Text = $"WakeUpPC Agent (:{_settings.Port})",
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => ShowStatusWindow();

        _broadcaster.SnapshotPublished += UpdateTrayIcon;

        StartServicesAsync();

        if (!startMinimized)
        {
            ShowStatusWindow();
        }
    }

    private async void StartServicesAsync()
    {
        try
        {
            await _webHost.StartAsync();
            _broadcaster.Start();
            _discoveryResponder.Start();
            _relayClient.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"WakeUpPC 에이전트 포트({_settings.Port})를 시작할 수 없습니다.\n{ex.Message}",
                "WakeUpPC 시작 오류",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void ShowStatusWindow()
    {
        if (_statusForm is null || _statusForm.IsDisposed)
        {
            _statusForm = new StatusForm(
                getSettings: () => _settings,
                saveSettings: updated =>
                {
                    _settings = updated;
                    _settingsStore.Save(updated);
                    _hardwareMenuItem.Checked = updated.HardwareMonitoringEnabled;
                    _tracker.UpdateIdentity(updated.DeviceId, updated.EffectiveHostName, updated.IdleThresholdSeconds);
                },
                broadcaster: _broadcaster,
                tracker: _tracker,
                relayClient: _relayClient);
        }

        _statusForm.Show();
        _statusForm.WindowState = FormWindowState.Normal;
        _statusForm.Activate();
    }

    private void CopyPairingCodeQuick()
    {
        var net = NetworkInterfaceInspector.DetectPrimaryNetwork();
        var pairing = new PairingInfo(
            DeviceId: _settings.DeviceId,
            HostName: _settings.EffectiveHostName,
            MacAddress: net.MacAddress,
            LanIp: net.LanIp,
            BroadcastIp: net.BroadcastIp,
            AgentPort: _settings.Port,
            AuthToken: _settings.AuthToken,
            RelayUrl: _settings.RelayUrl);

        Clipboard.SetText(JsonSerializer.Serialize(pairing, ProtocolJson.Options));
        _notifyIcon.ShowBalloonTip(2500, "WakeUpPC", "Android 페어링 코드를 클립보드에 복사했습니다.", ToolTipIcon.Info);
    }

    private void UpdateTrayIcon(ActivitySnapshot snapshot)
    {
        if (_exiting)
        {
            return;
        }

        var nextIcon = snapshot.SummaryStatus switch
        {
            "locked" => _lockedIcon,
            "idle" => _idleIcon,
            _ => _activeIcon
        };

        void Apply()
        {
            if (!_exiting && _notifyIcon.Icon != nextIcon)
            {
                _notifyIcon.Icon = nextIcon;
            }
        }

        if (_uiSyncContext is not null)
        {
            _uiSyncContext.Post(_ => Apply(), null);
        }
        else
        {
            Apply();
        }
    }

    private async void ShutdownAndExit()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        _notifyIcon.Visible = false;

        try
        {
            _statusForm?.Dispose();
            await _relayClient.DisposeAsync();
            await _discoveryResponder.DisposeAsync();
            await _webHost.DisposeAsync();
            await _broadcaster.DisposeAsync();
            _lockWatcher.Dispose();
            _rawInputWindow.Dispose();
            _activeIcon.Dispose();
            _idleIcon.Dispose();
            _lockedIcon.Dispose();
            _notifyIcon.Dispose();
        }
        finally
        {
            ExitThread();
        }
    }
}
