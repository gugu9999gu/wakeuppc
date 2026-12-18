using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
using WakeUpPc.Agent.Config;
using WakeUpPc.Agent.Monitoring;
using WakeUpPc.Agent.Server;
using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Tray;

public sealed class StatusForm : Form
{
    private readonly Func<AgentSettings> _getSettings;
    private readonly Action<AgentSettings> _saveSettings;
    private readonly ActivityBroadcaster _broadcaster;
    private readonly ActivityStateTracker _tracker;
    private readonly RelayBridgeClient _relayClient;

    private readonly Label _summaryLabel = new();
    private readonly Label _inputDetailLabel = new();
    private readonly Label _hardwareLabel = new();
    private readonly Label _clientsLabel = new();
    private readonly Label _networkLabel = new();
    private readonly Label _relayStateLabel = new();
    private readonly TextBox _tokenBox = new();
    private readonly TextBox _relayUrlBox = new();
    private readonly CheckBox _hardwareToggle = new();
    private readonly CheckBox _startupToggle = new();

    private bool _tokenVisible;
    private bool _isRegisteredObserver;

    public StatusForm(
        Func<AgentSettings> getSettings,
        Action<AgentSettings> saveSettings,
        ActivityBroadcaster broadcaster,
        ActivityStateTracker tracker,
        RelayBridgeClient relayClient)
    {
        _getSettings = getSettings;
        _saveSettings = saveSettings;
        _broadcaster = broadcaster;
        _tracker = tracker;
        _relayClient = relayClient;

        Text = "WakeUpPC Agent — 상태 및 페어링";
        ClientSize = new Size(560, 560);
        MinimumSize = new Size(540, 540);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(18, 22, 31);
        ForeColor = Color.FromArgb(236, 240, 248);
        Font = new Font("Segoe UI", 9.5f);

        BuildLayout();
        LoadCurrentSettings();

        _broadcaster.SnapshotPublished += OnSnapshotPublished;
        _relayClient.ConnectionStateChanged += OnRelayStateChanged;

        VisibleChanged += (_, _) => SyncObserverRegistration();
        FormClosing += OnFormClosing;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 5,
            AutoSize = false
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(BuildLiveStatusGroup(), 0, 0);
        root.Controls.Add(BuildNetworkGroup(), 0, 1);
        root.Controls.Add(BuildSecurityGroup(), 0, 2);
        root.Controls.Add(BuildOptionsGroup(), 0, 3);
        root.Controls.Add(BuildFooterNote(), 0, 4);

        Controls.Add(root);
    }

    private GroupBox BuildLiveStatusGroup()
    {
        var box = CreateCard("실시간 활동 감지 (키 원문 미수집)");
        _summaryLabel.SetBounds(14, 24, 500, 26);
        _summaryLabel.Font = new Font("Segoe UI", 11.5f, FontStyle.Bold);
        _summaryLabel.ForeColor = Color.FromArgb(52, 211, 153);

        _inputDetailLabel.SetBounds(14, 52, 500, 22);
        _hardwareLabel.SetBounds(14, 76, 500, 20);
        _hardwareLabel.ForeColor = Color.FromArgb(148, 163, 184);

        _clientsLabel.SetBounds(14, 98, 500, 20);
        _clientsLabel.ForeColor = Color.FromArgb(148, 163, 184);

        box.Controls.AddRange([_summaryLabel, _inputDetailLabel, _hardwareLabel, _clientsLabel]);
        return box;
    }

    private GroupBox BuildNetworkGroup()
    {
        var box = CreateCard("네트워크 & Wake-on-LAN 페어링 정보");
        _networkLabel.SetBounds(14, 24, 500, 44);

        var copyPairingBtn = CreateButton("Android 페어링 코드 복사 (JSON)", 14, 72, 250, Color.FromArgb(37, 99, 235));
        copyPairingBtn.Click += (_, _) => CopyPairingPayload();

        var refreshNetBtn = CreateButton("네트워크 새로고침", 274, 72, 140, Color.FromArgb(51, 65, 85));
        refreshNetBtn.Click += (_, _) => RefreshNetworkInfo();

        box.Controls.AddRange([_networkLabel, copyPairingBtn, refreshNetBtn]);
        return box;
    }

    private GroupBox BuildSecurityGroup()
    {
        var box = CreateCard("보안 페어링 토큰 (원격 잠금·실시간 조회 인증)");
        _tokenBox.SetBounds(14, 28, 300, 26);
        _tokenBox.ReadOnly = true;
        _tokenBox.UseSystemPasswordChar = true;
        _tokenBox.BackColor = Color.FromArgb(30, 36, 48);
        _tokenBox.ForeColor = Color.White;
        _tokenBox.BorderStyle = BorderStyle.FixedSingle;

        var toggleBtn = CreateButton("보기", 322, 26, 62, Color.FromArgb(51, 65, 85));
        toggleBtn.Click += (_, _) =>
        {
            _tokenVisible = !_tokenVisible;
            _tokenBox.UseSystemPasswordChar = !_tokenVisible;
            toggleBtn.Text = _tokenVisible ? "숨김" : "보기";
        };

        var copyTokenBtn = CreateButton("복사", 390, 26, 58, Color.FromArgb(51, 65, 85));
        copyTokenBtn.Click += (_, _) =>
        {
            Clipboard.SetText(_getSettings().AuthToken);
            MessageBox.Show(this, "인증 토큰을 클립보드에 복사했습니다.", "WakeUpPC", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };

        var regenBtn = CreateButton("재발급", 454, 26, 62, Color.FromArgb(180, 83, 9));
        regenBtn.Click += (_, _) => RegenerateToken();

        var relayLabel = new Label { Text = "외부망 Relay URL (선택):", Location = new Point(14, 66), Size = new Size(165, 22) };
        _relayUrlBox.SetBounds(180, 62, 250, 26);
        _relayUrlBox.PlaceholderText = "예: wss://relay.example.com";
        _relayUrlBox.BackColor = Color.FromArgb(30, 36, 48);
        _relayUrlBox.ForeColor = Color.White;
        _relayUrlBox.BorderStyle = BorderStyle.FixedSingle;

        var saveRelayBtn = CreateButton("저장", 438, 60, 78, Color.FromArgb(16, 185, 129));
        saveRelayBtn.Click += (_, _) => SaveRelayUrl();

        _relayStateLabel.SetBounds(14, 90, 500, 20);
        _relayStateLabel.ForeColor = Color.FromArgb(148, 163, 184);

        box.Controls.AddRange([_tokenBox, toggleBtn, copyTokenBtn, regenBtn, relayLabel, _relayUrlBox, saveRelayBtn, _relayStateLabel]);
        return box;
    }

    private GroupBox BuildOptionsGroup()
    {
        var box = CreateCard("리소스 최적화 및 시작 옵션");
        _hardwareToggle.Text = "초경량 하드웨어 사용률(CPU/RAM) 측정 사용 (구독자 연결 시 2.5초 간격)";
        _hardwareToggle.SetBounds(14, 28, 500, 24);
        _hardwareToggle.CheckedChanged += (_, _) => ApplyHardwareToggle();

        _startupToggle.Text = "Windows 로그인 시 트레이로 자동 실행";
        _startupToggle.SetBounds(14, 58, 500, 24);
        _startupToggle.CheckedChanged += (_, _) => ApplyStartupToggle();

        box.Controls.AddRange([_hardwareToggle, _startupToggle]);
        return box;
    }

    private Label BuildFooterNote() => new()
    {
        Dock = DockStyle.Fill,
        ForeColor = Color.FromArgb(148, 163, 184),
        Font = new Font("Segoe UI", 8.5f),
        Text = "※ 꺼진 PC 원격 켜기(WoL)를 위해 BIOS 'Wake on PCI-E/LAN' 활성화, Windows 장치 관리자 NIC '매직 패킷' 허용, 빠른 시작 끄기를 권장합니다."
    };

    private static GroupBox CreateCard(string title) => new()
    {
        Text = title,
        Dock = DockStyle.Fill,
        ForeColor = Color.FromArgb(203, 213, 225),
        BackColor = Color.FromArgb(24, 30, 42),
        Padding = new Padding(8)
    };

    private static Button CreateButton(string text, int x, int y, int width, Color backColor) => new()
    {
        Text = text,
        Location = new Point(x, y),
        Size = new Size(width, 30),
        FlatStyle = FlatStyle.Flat,
        BackColor = backColor,
        ForeColor = Color.White,
        Cursor = Cursors.Hand
    };

    private void LoadCurrentSettings()
    {
        var settings = _getSettings();
        _tokenBox.Text = settings.AuthToken;
        _relayUrlBox.Text = settings.RelayUrl ?? string.Empty;
        _hardwareToggle.Checked = settings.HardwareMonitoringEnabled;
        _startupToggle.Checked = WindowsStartupManager.IsEnabled();
        _relayStateLabel.Text = $"Relay 상태: {_relayClient.ConnectionStateText}";
        RefreshNetworkInfo();
        RenderSnapshot(_broadcaster.CaptureCurrentSnapshot(sampleHardwareIfDue: false));
    }

    private void RefreshNetworkInfo()
    {
        var settings = _getSettings();
        var net = NetworkInterfaceInspector.DetectPrimaryNetwork();
        _networkLabel.Text =
            $"PC 이름: {settings.EffectiveHostName}  |  MAC: {net.MacAddress}\n" +
            $"LAN IP: {net.LanIp}:{settings.Port}  |  Broadcast: {net.BroadcastIp}  ({net.InterfaceName})";
    }

    private void CopyPairingPayload()
    {
        var settings = _getSettings();
        var net = NetworkInterfaceInspector.DetectPrimaryNetwork();
        var pairing = new PairingInfo(
            DeviceId: settings.DeviceId,
            HostName: settings.EffectiveHostName,
            MacAddress: net.MacAddress,
            LanIp: net.LanIp,
            BroadcastIp: net.BroadcastIp,
            AgentPort: settings.Port,
            AuthToken: settings.AuthToken,
            RelayUrl: settings.RelayUrl);

        var json = JsonSerializer.Serialize(pairing, ProtocolJson.Options);
        Clipboard.SetText(json);
        MessageBox.Show(
            this,
            "Android 앱의 '페어링 코드 붙여넣기'에서 사용할 수 있는 JSON을 복사했습니다.\n(보안 토큰이 포함되므로 신뢰할 수 있는 본인 기기에만 사용하세요.)",
            "WakeUpPC 페어링",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void RegenerateToken()
    {
        var confirm = MessageBox.Show(
            this,
            "토큰을 재발급하면 기존 휴대폰 앱의 토큰도 새로 입력해야 합니다. 계속할까요?",
            "토큰 재발급",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (confirm != DialogResult.Yes)
        {
            return;
        }

        var settings = _getSettings();
        settings.AuthToken = TokenAuthenticator.GenerateSecureToken();
        _saveSettings(settings);
        _tokenBox.Text = settings.AuthToken;
        _relayClient.Reconfigure();
    }

    private void SaveRelayUrl()
    {
        var settings = _getSettings();
        settings.RelayUrl = string.IsNullOrWhiteSpace(_relayUrlBox.Text) ? null : _relayUrlBox.Text.Trim();
        _saveSettings(settings);
        _relayClient.Reconfigure();
        MessageBox.Show(this, "Relay 설정을 저장했습니다.", "WakeUpPC", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ApplyHardwareToggle()
    {
        var settings = _getSettings();
        if (settings.HardwareMonitoringEnabled == _hardwareToggle.Checked)
        {
            return;
        }

        settings.HardwareMonitoringEnabled = _hardwareToggle.Checked;
        _saveSettings(settings);
        _tracker.SetHardwareMonitoringEnabled(settings.HardwareMonitoringEnabled);
    }

    private void ApplyStartupToggle()
    {
        var settings = _getSettings();
        settings.StartWithWindows = _startupToggle.Checked;
        _saveSettings(settings);
        WindowsStartupManager.SetEnabled(_startupToggle.Checked);
    }

    private void OnSnapshotPublished(ActivitySnapshot snapshot)
    {
        if (!IsHandleCreated || !Visible)
        {
            return;
        }

        try
        {
            BeginInvoke(() => RenderSnapshot(snapshot));
        }
        catch
        {
        }
    }

    private void OnRelayStateChanged(string state)
    {
        if (!IsHandleCreated || !Visible)
        {
            return;
        }

        try
        {
            BeginInvoke(() => _relayStateLabel.Text = $"Relay 상태: {state}");
        }
        catch
        {
        }
    }

    private void RenderSnapshot(ActivitySnapshot s)
    {
        var statusKo = s.SummaryStatus switch
        {
            "locked" => "화면 잠금됨",
            "mouse+keyboard" => "마우스 + 키보드 동시 조작 중",
            "typing" => "키보드 입력 중",
            "mouse" => "마우스 조작 중",
            "idle" => $"유휴 상태 ({s.IdleSeconds}초)",
            _ => "활성 대기 중"
        };

        _summaryLabel.Text = $"상태: {statusKo}";
        _summaryLabel.ForeColor = s.SummaryStatus switch
        {
            "locked" => Color.FromArgb(251, 191, 36),
            "idle" => Color.FromArgb(148, 163, 184),
            _ => Color.FromArgb(52, 211, 153)
        };

        _inputDetailLabel.Text =
            $"마우스 이동:{(s.MouseMoving ? "ON" : "-")}({s.MouseMoveRatePerSec}/s)  " +
            $"클릭:{(s.MouseClicking ? "ON" : "-")}({s.MouseClickRatePerSec}/s)  " +
            $"휠:{(s.MouseScrolling ? "ON" : "-")}  " +
            $"키보드:{(s.KeyboardTyping ? "ON" : "-")}({s.KeyboardRatePerSec}/s)";

        _hardwareLabel.Text = s.HardwareMonitoringEnabled
            ? (s.Hardware is { } hw
                ? $"하드웨어(초경량): CPU {hw.CpuUsagePercent:0.0}%  |  RAM {hw.MemoryUsedMb / 1024.0:0.1} / {hw.MemoryTotalMb / 1024.0:0.1} GB ({hw.MemoryUsagePercent:0.0}%)"
                : "하드웨어(초경량): 기준값 측정 중...")
            : "하드웨어(초경량): 측정 꺼짐 (0% 리소스)";

        _clientsLabel.Text = $"연결된 LAN 모바일: {_broadcaster.ConnectedLanClients}대  |  유휴: {s.IdleSeconds}초";
    }

    private void SyncObserverRegistration()
    {
        if (Visible && !_isRegisteredObserver)
        {
            _isRegisteredObserver = true;
            _broadcaster.RegisterLocalUiObserver();
            LoadCurrentSettings();
        }
        else if (!Visible && _isRegisteredObserver)
        {
            _isRegisteredObserver = false;
            _broadcaster.UnregisterLocalUiObserver();
        }
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        if (_isRegisteredObserver)
        {
            _isRegisteredObserver = false;
            _broadcaster.UnregisterLocalUiObserver();
        }

        _broadcaster.SnapshotPublished -= OnSnapshotPublished;
        _relayClient.ConnectionStateChanged -= OnRelayStateChanged;
    }
}
