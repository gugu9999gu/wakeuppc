using System.Drawing;
using System.Windows.Forms;
using WakeUpPc.Agent.Config;
using WakeUpPc.Agent.Monitoring;
using WakeUpPc.Agent.Server;
using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Tray;

/// <summary>
/// Dark dashboard: live status, input signals and hardware on the left; QR pairing and settings on the right.
/// Layout coordinates are 96-DPI units; AutoScaleMode.Dpi scales them, and the custom controls scale their own drawing.
/// </summary>
public sealed class StatusForm : Form
{
    private readonly Func<AgentSettings> _getSettings;
    private readonly Action<AgentSettings> _saveSettings;
    private readonly ActivityBroadcaster _broadcaster;
    private readonly ActivityStateTracker _tracker;
    private readonly RelayBridgeClient _relayClient;

    // Hero
    private readonly StatusDot _statusDot = new();
    private readonly Label _statusLabel = new();
    private readonly Label _statusDetailLabel = new();
    private readonly Pill _clientsPill = new() { AnchorRightEdge = true };

    // Input signals
    private readonly SignalTile _moveTile = new() { Caption = "마우스 이동", Accent = Ui.Sky };
    private readonly SignalTile _clickTile = new() { Caption = "마우스 클릭", Accent = Ui.Emerald };
    private readonly SignalTile _wheelTile = new() { Caption = "마우스 휠", Accent = Ui.Amber };
    private readonly SignalTile _keyboardTile = new() { Caption = "키보드 입력", Accent = Ui.Violet };

    // Hardware
    private readonly ToggleSwitch _hardwareToggle = new() { Text = "CPU · 메모리 사용량 측정" };
    private readonly Label _cpuValueLabel = new();
    private readonly Label _ramValueLabel = new();
    private readonly MeterBar _cpuBar = new() { Accent = Ui.Sky };
    private readonly MeterBar _ramBar = new() { Accent = Ui.Emerald };

    // Pairing
    private readonly QrView _qrView = new();
    private readonly RoundButton _qrToggleButton = new() { Text = "QR 숨기기" };

    // Network & security
    private readonly Label _networkLabel = new();
    private readonly TextBox _tokenBox = new();
    private readonly RoundButton _tokenToggleButton = new() { Text = "보기" };
    private readonly TextBox _relayUrlBox = new();
    private readonly Pill _relayPill = new();
    private readonly ToggleSwitch _startupToggle = new() { Text = "Windows 시작 시 자동 실행" };

    private readonly Pill _toast = new() { Visible = false, Accent = Ui.Emerald, BackColor = Ui.Card };
    private readonly System.Windows.Forms.Timer _toastTimer = new() { Interval = 2200 };

    private bool _isRegisteredObserver;
    private bool _loadingSettings;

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

        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "WakeUpPC";
        ClientSize = new Size(860, 644);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Ui.Canvas;
        ForeColor = Ui.Text;
        Font = Ui.Font(9.5f);

        BuildLayout();
        LoadCurrentSettings();

        _broadcaster.SnapshotPublished += OnSnapshotPublished;
        _relayClient.ConnectionStateChanged += OnRelayStateChanged;
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            _toast.Visible = false;
        };

        VisibleChanged += (_, _) => SyncObserverRegistration();
        FormClosing += OnFormClosing;
    }

    /// <summary>The link encoded in the pairing QR and copied as the pairing code.</summary>
    internal static string BuildPairingUri(AgentSettings settings)
    {
        var net = NetworkInterfaceInspector.DetectPrimaryNetwork();
        return PairingUriCodec.Build(new PairingInfo(
            DeviceId: settings.DeviceId,
            HostName: settings.EffectiveHostName,
            MacAddress: net.MacAddress,
            LanIp: net.LanIp,
            BroadcastIp: net.BroadcastIp,
            AgentPort: settings.Port,
            AuthToken: settings.AuthToken,
            RelayUrl: settings.RelayUrl));
    }

    // ---- Layout ----

    private void BuildLayout()
    {
        SuspendLayout();
        Controls.Add(_toast); // added first so it stays on top of the cards
        _toast.SetBounds(0, 600, 10, 28);

        Controls.Add(BuildHeroCard(new Rectangle(16, 16, 448, 128)));
        Controls.Add(BuildInputCard(new Rectangle(16, 156, 448, 238)));
        Controls.Add(BuildHardwareCard(new Rectangle(16, 406, 448, 222)));
        Controls.Add(BuildPairingCard(new Rectangle(476, 16, 368, 350)));
        Controls.Add(BuildSettingsCard(new Rectangle(476, 378, 368, 250)));
        ResumeLayout(false);
    }

    private Card BuildHeroCard(Rectangle bounds)
    {
        var card = new Card { Bounds = bounds, Title = "현재 상태" };

        _statusDot.SetBounds(17, 44, 16, 16);
        _statusLabel.SetBounds(40, 34, 392, 34);
        _statusLabel.Font = Ui.Font(15f, FontStyle.Bold);
        _statusLabel.UseMnemonic = false;

        _statusDetailLabel.SetBounds(16, 74, 416, 20);
        _statusDetailLabel.ForeColor = Ui.Text;

        var hint = MutedLabel("창을 닫아도 알림 영역(트레이)에서 계속 실행됩니다.", 16, 97, 416, 18);

        _clientsPill.SetBounds(332, 10, 100, 22);

        card.Controls.AddRange([_clientsPill, _statusDot, _statusLabel, _statusDetailLabel, hint]);
        return card;
    }

    private Card BuildInputCard(Rectangle bounds)
    {
        var card = new Card { Bounds = bounds, Title = "실시간 입력 감지" };

        var privacy = new Pill { AnchorRightEdge = true, Accent = Ui.Emerald };
        privacy.SetBounds(332, 10, 100, 22);
        privacy.Text = "입력 내용은 저장하지 않습니다";

        _moveTile.SetBounds(16, 46, 204, 84);
        _clickTile.SetBounds(228, 46, 204, 84);
        _wheelTile.SetBounds(16, 138, 204, 84);
        _keyboardTile.SetBounds(228, 138, 204, 84);

        card.Controls.AddRange([privacy, _moveTile, _clickTile, _wheelTile, _keyboardTile]);
        return card;
    }

    private Card BuildHardwareCard(Rectangle bounds)
    {
        var card = new Card { Bounds = bounds, Title = "PC 사용량" };

        _hardwareToggle.SetBounds(16, 40, 300, 26);
        _hardwareToggle.CheckedChanged += (_, _) => ApplyHardwareToggle();

        var cpuCaption = MutedLabel("CPU", 16, 78, 120, 18);
        _cpuValueLabel.SetBounds(136, 78, 296, 18);
        _cpuValueLabel.TextAlign = ContentAlignment.MiddleRight;
        _cpuValueLabel.ForeColor = Ui.Sky;
        _cpuBar.SetBounds(16, 101, 416, 10);

        var ramCaption = MutedLabel("메모리", 16, 124, 120, 18);
        _ramValueLabel.SetBounds(136, 124, 296, 18);
        _ramValueLabel.TextAlign = ContentAlignment.MiddleRight;
        _ramValueLabel.ForeColor = Ui.Emerald;
        _ramBar.SetBounds(16, 147, 416, 10);

        var note = MutedLabel(
            "휴대폰이 연결돼 있을 때만 가볍게 측정합니다. 끄면 사용량 측정에 PC 자원을 전혀 쓰지 않습니다.",
            16, 170, 416, 38);

        card.Controls.AddRange([_hardwareToggle, cpuCaption, _cpuValueLabel, _cpuBar, ramCaption, _ramValueLabel, _ramBar, note]);
        return card;
    }

    private Card BuildPairingCard(Rectangle bounds)
    {
        var card = new Card { Bounds = bounds, Title = "휴대폰 연동" };

        _qrView.SetBounds(70, 40, 228, 228);
        _qrView.AccessibleName = "휴대폰 연동용 QR 코드";

        var hint = MutedLabel("휴대폰 앱에서 'QR 연동'을 눌러 이 코드를 비추세요.", 16, 274, 336, 20);
        hint.TextAlign = ContentAlignment.MiddleCenter;

        _qrToggleButton.SetBounds(16, 304, 92, 32);
        _qrToggleButton.Click += (_, _) =>
        {
            _qrView.Concealed = !_qrView.Concealed;
            _qrToggleButton.Text = _qrView.Concealed ? "QR 보기" : "QR 숨기기";
        };

        var enlarge = new RoundButton { Text = "QR 크게 보기" };
        enlarge.SetBounds(114, 304, 104, 32);
        enlarge.Click += (_, _) => ShowLargeQr();

        var copy = new RoundButton { Text = "페어링 코드 복사", BackColor = Ui.Emerald, ForeColor = Ui.Canvas };
        copy.SetBounds(224, 304, 128, 32);
        copy.Click += (_, _) =>
        {
            Clipboard.SetText(BuildPairingUri(_getSettings()));
            ShowToast("페어링 코드를 복사했습니다. 본인 휴대폰에만 붙여넣으세요.");
        };

        card.Controls.AddRange([_qrView, hint, _qrToggleButton, enlarge, copy]);
        return card;
    }

    private Card BuildSettingsCard(Rectangle bounds)
    {
        var card = new Card { Bounds = bounds, Title = "네트워크 · 보안" };

        var refresh = new RoundButton { Text = "새로고침", Font = Ui.Font(8.5f, FontStyle.Bold) };
        refresh.SetBounds(282, 8, 70, 24);
        refresh.Click += (_, _) => RefreshNetworkInfo();

        _networkLabel.SetBounds(16, 38, 336, 38);
        _networkLabel.UseMnemonic = false;

        var tokenCaption = MutedLabel("인증 토큰", 16, 86, 66, 20);
        StyleTextBox(_tokenBox, 84, 83, 118);
        _tokenBox.ReadOnly = true;
        _tokenBox.UseSystemPasswordChar = true;
        _tokenBox.AccessibleName = "인증 토큰";

        _tokenToggleButton.SetBounds(206, 82, 44, 26);
        _tokenToggleButton.Click += (_, _) =>
        {
            _tokenBox.UseSystemPasswordChar = !_tokenBox.UseSystemPasswordChar;
            _tokenToggleButton.Text = _tokenBox.UseSystemPasswordChar ? "보기" : "숨김";
        };

        var copyToken = new RoundButton { Text = "복사" };
        copyToken.SetBounds(254, 82, 44, 26);
        copyToken.Click += (_, _) =>
        {
            Clipboard.SetText(_getSettings().AuthToken);
            ShowToast("인증 토큰을 복사했습니다.");
        };

        var regenerate = new RoundButton { Text = "재발급", BackColor = Color.FromArgb(0x92, 0x40, 0x0E) };
        regenerate.SetBounds(302, 82, 50, 26);
        regenerate.Click += (_, _) => RegenerateToken();

        var relayCaption = MutedLabel("Relay 주소", 16, 120, 66, 20);
        StyleTextBox(_relayUrlBox, 84, 117, 214);
        _relayUrlBox.PlaceholderText = "선택: wss://relay.example.com";
        _relayUrlBox.AccessibleName = "외부 접속용 Relay 주소";

        var saveRelay = new RoundButton { Text = "저장", BackColor = Ui.Emerald, ForeColor = Ui.Canvas };
        saveRelay.SetBounds(302, 116, 50, 26);
        saveRelay.Click += (_, _) => SaveRelayUrl();

        _relayPill.SetBounds(84, 148, 100, 22);

        _startupToggle.SetBounds(16, 178, 336, 26);
        _startupToggle.CheckedChanged += (_, _) => ApplyStartupToggle();

        var tip = MutedLabel(
            "꺼진 PC를 켜려면 BIOS의 Wake on LAN과 네트워크 어댑터의 '매직 패킷으로 깨우기'를 켜 두세요.",
            16, 208, 336, 34);
        tip.Font = Ui.Font(8.5f);

        card.Controls.AddRange([
            refresh, _networkLabel, tokenCaption, _tokenBox, _tokenToggleButton, copyToken, regenerate,
            relayCaption, _relayUrlBox, saveRelay, _relayPill, _startupToggle, tip
        ]);
        return card;
    }

    private static Label MutedLabel(string text, int x, int y, int width, int height) => new()
    {
        Text = text,
        Bounds = new Rectangle(x, y, width, height),
        ForeColor = Ui.Muted,
        UseMnemonic = false
    };

    private static void StyleTextBox(TextBox box, int x, int y, int width)
    {
        box.SetBounds(x, y, width, 24);
        box.BackColor = Ui.Elevated;
        box.ForeColor = Ui.Text;
        box.BorderStyle = BorderStyle.FixedSingle;
    }

    // ---- Settings & pairing ----

    private void LoadCurrentSettings()
    {
        var settings = _getSettings();
        _loadingSettings = true;
        _tokenBox.Text = settings.AuthToken;
        _relayUrlBox.Text = settings.RelayUrl ?? string.Empty;
        _hardwareToggle.Checked = settings.HardwareMonitoringEnabled;
        _startupToggle.Checked = WindowsStartupManager.IsEnabled();
        _loadingSettings = false;

        RenderRelayState(_relayClient.ConnectionStateText);
        RefreshNetworkInfo();
        RenderSnapshot(_broadcaster.CaptureCurrentSnapshot(sampleHardwareIfDue: false));
    }

    private void RefreshNetworkInfo()
    {
        var settings = _getSettings();
        var net = NetworkInterfaceInspector.DetectPrimaryNetwork();
        _networkLabel.Text =
            $"{settings.EffectiveHostName}  ·  MAC {net.MacAddress}\n" +
            $"LAN {net.LanIp}:{settings.Port}  ·  브로드캐스트 {net.BroadcastIp}";
        RefreshQr();
    }

    private void RefreshQr()
    {
        try
        {
            _qrView.Modules = QrCodeEncoder.Encode(BuildPairingUri(_getSettings()));
        }
        catch (ArgumentException)
        {
            _qrView.Modules = null; // e.g. an extremely long Relay address; copying the code still works
        }
    }

    private void ShowLargeQr()
    {
        using var popup = new Form
        {
            Text = "WakeUpPC 휴대폰 연동 QR",
            AutoScaleDimensions = new SizeF(96f, 96f),
            AutoScaleMode = AutoScaleMode.Dpi,
            ClientSize = new Size(560, 610),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = Ui.Canvas,
            Font = Font,
            KeyPreview = true
        };

        var qr = new QrView { Bounds = new Rectangle(24, 24, 512, 512), Modules = _qrView.Modules };
        var caption = MutedLabel("휴대폰 앱에서 'QR 연동'을 눌러 이 코드를 비추세요. Esc 키로 닫습니다.", 24, 552, 512, 40);
        caption.TextAlign = ContentAlignment.MiddleCenter;
        popup.Controls.AddRange([qr, caption]);
        popup.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                popup.Close();
            }
        };
        popup.ShowDialog(this);
    }

    private void RegenerateToken()
    {
        var confirm = MessageBox.Show(
            this,
            "토큰을 재발급하면 이미 연동한 휴대폰에서 QR 코드를 다시 스캔해야 합니다. 계속할까요?",
            "인증 토큰 재발급",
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
        RefreshQr();
        ShowToast("새 토큰을 발급했습니다. 휴대폰에서 QR 코드를 다시 스캔하세요.");
    }

    private void SaveRelayUrl()
    {
        var settings = _getSettings();
        settings.RelayUrl = string.IsNullOrWhiteSpace(_relayUrlBox.Text) ? null : _relayUrlBox.Text.Trim();
        _saveSettings(settings);
        _relayClient.Reconfigure();
        RefreshQr();
        ShowToast("Relay 주소를 저장했습니다.");
    }

    private void ApplyHardwareToggle()
    {
        var settings = _getSettings();
        if (_loadingSettings || settings.HardwareMonitoringEnabled == _hardwareToggle.Checked)
        {
            return;
        }

        settings.HardwareMonitoringEnabled = _hardwareToggle.Checked;
        _saveSettings(settings);
        _tracker.SetHardwareMonitoringEnabled(settings.HardwareMonitoringEnabled);
        RenderSnapshot(_broadcaster.CaptureCurrentSnapshot(sampleHardwareIfDue: false));
    }

    private void ApplyStartupToggle()
    {
        if (_loadingSettings)
        {
            return;
        }

        var settings = _getSettings();
        settings.StartWithWindows = _startupToggle.Checked;
        _saveSettings(settings);
        WindowsStartupManager.SetEnabled(_startupToggle.Checked);
    }

    private void ShowToast(string message)
    {
        _toast.Text = message;
        _toast.Left = (ClientSize.Width - _toast.Width) / 2;
        _toast.Visible = true;
        _toast.BringToFront();
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    // ---- Live rendering ----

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
            BeginInvoke(() => RenderRelayState(state));
        }
        catch
        {
        }
    }

    private void RenderRelayState(string state)
    {
        var configured = !string.IsNullOrWhiteSpace(_getSettings().RelayUrl);
        _relayPill.Accent = configured ? Ui.Sky : Ui.Muted;
        _relayPill.Text = configured ? $"외부 접속: {state}" : "외부 접속: 사용 안 함";
    }

    private void RenderSnapshot(ActivitySnapshot s)
    {
        var (status, accent) = s.SummaryStatus switch
        {
            "locked" => ("화면 잠김", Ui.Amber),
            "mouse+keyboard" => ("마우스 · 키보드 사용 중", Ui.Emerald),
            "typing" => ("키보드 입력 중", Ui.Violet),
            "mouse" => ("마우스 사용 중", Ui.Sky),
            "idle" => ("자리 비움", Ui.Muted),
            _ => ("사용 대기 중", Ui.Emerald)
        };

        _statusLabel.Text = status;
        _statusLabel.ForeColor = accent;
        _statusDot.Accent = accent;
        _statusDetailLabel.Text = $"마지막 입력 후 {FormatDuration(s.IdleSeconds)}  ·  실행 시간 {FormatDuration(s.UptimeSeconds)}";

        var clients = _broadcaster.ConnectedLanClients;
        _clientsPill.Accent = clients > 0 ? Ui.Emerald : Ui.Muted;
        _clientsPill.Text = clients > 0 ? $"연결된 휴대폰 {clients}대" : "연결된 휴대폰 없음";

        _moveTile.SetSignal(s.MouseMoving, s.MouseMoveRatePerSec);
        _clickTile.SetSignal(s.MouseClicking, s.MouseClickRatePerSec);
        _wheelTile.SetSignal(s.MouseScrolling, s.MouseWheelRatePerSec);
        _keyboardTile.SetSignal(s.KeyboardTyping, s.KeyboardRatePerSec);

        if (!s.HardwareMonitoringEnabled)
        {
            SetHardware("측정 꺼짐", 0, "측정 꺼짐", 0);
        }
        else if (s.Hardware is { } hw)
        {
            SetHardware(
                $"{hw.CpuUsagePercent:0.0}%", hw.CpuUsagePercent / 100.0,
                $"{hw.MemoryUsedMb / 1024.0:0.0} / {hw.MemoryTotalMb / 1024.0:0.0} GB ({hw.MemoryUsagePercent:0}%)", hw.MemoryUsagePercent / 100.0);
        }
        else
        {
            SetHardware("측정 중...", 0, "측정 중...", 0);
        }
    }

    private void SetHardware(string cpuText, double cpu, string ramText, double ram)
    {
        _cpuValueLabel.Text = cpuText;
        _cpuBar.Value = cpu;
        _ramValueLabel.Text = ramText;
        _ramBar.Value = ram;
    }

    private static string FormatDuration(long totalSeconds)
    {
        var sec = Math.Max(0, totalSeconds);
        long h = sec / 3600, m = sec % 3600 / 60;
        return h > 0 ? $"{h}시간 {m}분" : m > 0 ? $"{m}분 {sec % 60}초" : $"{sec}초";
    }

    // ---- Observer lifetime: no UI work at all while the window is hidden ----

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
            _toastTimer.Stop();
            _toast.Visible = false;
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

        _toastTimer.Dispose();
        _broadcaster.SnapshotPublished -= OnSnapshotPublished;
        _relayClient.ConnectionStateChanged -= OnRelayStateChanged;
    }
}
