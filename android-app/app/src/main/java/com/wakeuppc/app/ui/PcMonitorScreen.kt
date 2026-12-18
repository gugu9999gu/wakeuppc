package com.wakeuppc.app.ui

import androidx.compose.animation.animateColorAsState
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.filled.Edit
import androidx.compose.material.icons.filled.Keyboard
import androidx.compose.material.icons.filled.Lock
import androidx.compose.material.icons.filled.Memory
import androidx.compose.material.icons.filled.Mouse
import androidx.compose.material.icons.filled.PowerSettingsNew
import androidx.compose.material.icons.filled.TouchApp
import androidx.compose.material.icons.filled.UnfoldMore
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.wakeuppc.app.domain.ActivitySnapshotDto
import com.wakeuppc.app.domain.ConnectionMode
import com.wakeuppc.app.domain.LiveConnectionState
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.network.LiveMonitorState
import com.wakeuppc.app.ui.theme.AccentAmber
import com.wakeuppc.app.ui.theme.AccentCoral
import com.wakeuppc.app.ui.theme.AccentEmerald
import com.wakeuppc.app.ui.theme.AccentSky
import com.wakeuppc.app.ui.theme.AccentViolet
import com.wakeuppc.app.ui.theme.BgMidnight
import com.wakeuppc.app.ui.theme.CardStroke
import com.wakeuppc.app.ui.theme.SurfaceElevated
import com.wakeuppc.app.ui.theme.TextMuted

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun PcMonitorScreen(
    device: PcDevice,
    monitor: LiveMonitorState,
    isActionBusy: Boolean,
    snackbarHostState: SnackbarHostState,
    onBack: () -> Unit,
    onEdit: () -> Unit,
    onWakeLanOrWan: () -> Unit,
    onWakeViaRelay: () -> Unit,
    onLockPcConfirmed: () -> Unit,
    onChangeMode: (ConnectionMode) -> Unit
) {
    val haptics = LocalHapticFeedback.current
    var showLockDialog by remember { mutableStateOf(false) }
    val snap = monitor.snapshot
    val isOnline = monitor.connectionState == LiveConnectionState.CONNECTED_LAN ||
        monitor.connectionState == LiveConnectionState.CONNECTED_RELAY

    Scaffold(
        containerColor = BgMidnight,
        snackbarHost = { SnackbarHost(snackbarHostState) },
        topBar = {
            TopAppBar(
                colors = TopAppBarDefaults.topAppBarColors(containerColor = BgMidnight),
                navigationIcon = {
                    IconButton(onClick = onBack) {
                        Icon(Icons.AutoMirrored.Filled.ArrowBack, contentDescription = "PC 목록으로 돌아가기")
                    }
                },
                title = {
                    Column {
                        Text(device.name, style = MaterialTheme.typography.titleLarge, maxLines = 1, overflow = TextOverflow.Ellipsis)
                        Text(
                            if (isOnline) "${monitor.activeTransportLabel} 연결" else device.macAddress,
                            style = MaterialTheme.typography.labelSmall,
                            color = TextMuted
                        )
                    }
                },
                actions = {
                    IconButton(onClick = onEdit) {
                        Icon(Icons.Default.Edit, contentDescription = "PC 정보 수정")
                    }
                }
            )
        }
    ) { padding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(padding)
                .verticalScroll(rememberScrollState())
                .padding(start = 16.dp, end = 16.dp, top = 8.dp, bottom = 24.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp)
        ) {
            HeroStatusCard(isOnline = isOnline, monitor = monitor, snap = snap, device = device, onChangeMode = onChangeMode)

            ControlDock(
                isOnline = isOnline,
                isActionBusy = isActionBusy,
                hasRelay = device.relayUrl.isNotBlank(),
                onWake = {
                    haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                    onWakeLanOrWan()
                },
                onWakeViaRelay = {
                    haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                    onWakeViaRelay()
                },
                onLock = { showLockDialog = true }
            )

            InputActivityCard(snap = snap, isOnline = isOnline)
            HardwareUsageCard(snap = snap, isOnline = isOnline)
        }
    }

    if (showLockDialog) {
        AlertDialog(
            onDismissRequest = { showLockDialog = false },
            icon = { Icon(Icons.Default.Lock, contentDescription = null, tint = AccentAmber, modifier = Modifier.size(32.dp)) },
            title = { Text("PC를 지금 잠글까요?") },
            text = {
                Text("'${device.name}'의 화면이 바로 잠깁니다. 실행 중인 프로그램은 그대로 유지되고, PC에서 로그인하면 다시 사용할 수 있습니다.")
            },
            confirmButton = {
                Button(
                    onClick = {
                        showLockDialog = false
                        haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                        onLockPcConfirmed()
                    },
                    colors = ButtonDefaults.buttonColors(containerColor = AccentAmber, contentColor = Color(0xFF1F1600))
                ) { Text("지금 잠금", fontWeight = FontWeight.Bold) }
            },
            dismissButton = {
                TextButton(onClick = { showLockDialog = false }) { Text("취소") }
            }
        )
    }
}

@Composable
private fun HeroStatusCard(
    isOnline: Boolean,
    monitor: LiveMonitorState,
    snap: ActivitySnapshotDto?,
    device: PcDevice,
    onChangeMode: (ConnectionMode) -> Unit
) {
    val (headline, statusColor) = when {
        !isOnline -> when (monitor.connectionState) {
            LiveConnectionState.AUTH_ERROR -> "인증 토큰이 맞지 않습니다" to AccentCoral
            LiveConnectionState.CONNECTING -> "PC에 연결하는 중..." to AccentSky
            else -> "PC 연결 안 됨" to AccentCoral
        }
        snap == null -> "연결됨" to AccentEmerald
        snap.isLocked -> "화면 잠김" to AccentAmber
        snap.summaryStatus == "mouse+keyboard" -> "마우스 · 키보드 사용 중" to AccentEmerald
        snap.summaryStatus == "typing" -> "키보드 입력 중" to AccentViolet
        snap.summaryStatus == "mouse" -> "마우스 사용 중" to AccentSky
        snap.isIdle -> "자리 비움" to TextMuted
        else -> "사용 대기 중" to AccentEmerald
    }
    val animatedColor by animateColorAsState(statusColor, label = "status")

    AppCard(borderColor = animatedColor.copy(alpha = 0.55f)) {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            PulseDot(color = animatedColor, pulsing = isOnline || monitor.connectionState == LiveConnectionState.CONNECTING)
            Text(monitor.statusDetail, style = MaterialTheme.typography.labelMedium, color = TextMuted)
        }
        Text(headline, style = MaterialTheme.typography.headlineSmall, color = animatedColor)

        if (monitor.connectionState == LiveConnectionState.AUTH_ERROR) {
            Text(
                "PC에서 토큰을 재발급했다면 PC 창의 QR 코드를 다시 스캔해 주세요.",
                style = MaterialTheme.typography.bodySmall,
                color = TextMuted
            )
        }

        if (snap != null && isOnline) {
            Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
                Metric("마지막 입력 후", formatDuration(snap.idleSeconds), Modifier.weight(1f))
                Metric("PC 앱 실행 시간", formatDuration(snap.uptimeSeconds), Modifier.weight(1f))
            }
        }

        Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Text("연결 방식", style = MaterialTheme.typography.labelSmall, color = TextMuted)
            ConnectionModeSelector(selected = device.connectionMode, onSelect = onChangeMode)
        }
    }
}

@Composable
private fun Metric(label: String, value: String, modifier: Modifier = Modifier) {
    Column(
        modifier = modifier
            .background(SurfaceElevated, RoundedCornerShape(12.dp))
            .padding(horizontal = 12.dp, vertical = 10.dp),
        verticalArrangement = Arrangement.spacedBy(2.dp)
    ) {
        Text(label, style = MaterialTheme.typography.labelSmall, color = TextMuted)
        Text(value, style = MaterialTheme.typography.titleMedium)
    }
}

@Composable
private fun ControlDock(
    isOnline: Boolean,
    isActionBusy: Boolean,
    hasRelay: Boolean,
    onWake: () -> Unit,
    onWakeViaRelay: () -> Unit,
    onLock: () -> Unit
) {
    AppCard {
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
            Button(
                onClick = onWake,
                enabled = !isActionBusy,
                modifier = Modifier.weight(1f).height(56.dp),
                shape = RoundedCornerShape(16.dp)
            ) {
                if (isActionBusy) {
                    CircularProgressIndicator(modifier = Modifier.size(18.dp), strokeWidth = 2.dp, color = TextMuted)
                } else {
                    Icon(Icons.Default.PowerSettingsNew, contentDescription = null, modifier = Modifier.size(20.dp))
                }
                Spacer(modifier = Modifier.width(6.dp))
                Text("PC 켜기 (WoL)", fontWeight = FontWeight.Bold, maxLines = 1)
            }

            Button(
                onClick = onLock,
                enabled = !isActionBusy && isOnline,
                modifier = Modifier.weight(1f).height(56.dp),
                shape = RoundedCornerShape(16.dp),
                colors = ButtonDefaults.buttonColors(containerColor = AccentAmber, contentColor = Color(0xFF1F1600))
            ) {
                Icon(Icons.Default.Lock, contentDescription = null, modifier = Modifier.size(20.dp))
                Spacer(modifier = Modifier.width(6.dp))
                Text("PC 즉시 잠금", fontWeight = FontWeight.Bold, maxLines = 1)
            }
        }

        if (hasRelay) {
            OutlinedButton(onClick = onWakeViaRelay, enabled = !isActionBusy, modifier = Modifier.fillMaxWidth()) {
                Text("Relay로 PC 켜기")
            }
        }

        if (!isOnline) {
            Text(
                "잠금은 PC가 켜져 있고 연결된 상태에서만 사용할 수 있습니다.",
                style = MaterialTheme.typography.bodySmall,
                color = TextMuted
            )
        }
    }
}

@Composable
private fun InputActivityCard(snap: ActivitySnapshotDto?, isOnline: Boolean) {
    AppCard {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Text("실시간 입력 감지", style = MaterialTheme.typography.titleMedium)
            TintedPill("입력 내용은 저장하지 않습니다", AccentEmerald)
        }

        Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
            InputTile(Icons.Default.Mouse, "마우스 이동", isOnline && snap?.mouseMoving == true, snap?.mouseMoveRatePerSec ?: 0, 60, AccentSky, Modifier.weight(1f))
            InputTile(Icons.Default.TouchApp, "마우스 클릭", isOnline && snap?.mouseClicking == true, snap?.mouseClickRatePerSec ?: 0, 8, AccentEmerald, Modifier.weight(1f))
        }
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
            InputTile(Icons.Default.UnfoldMore, "마우스 휠", isOnline && snap?.mouseScrolling == true, snap?.mouseWheelRatePerSec ?: 0, 20, AccentAmber, Modifier.weight(1f))
            InputTile(Icons.Default.Keyboard, "키보드 입력", isOnline && snap?.keyboardTyping == true, snap?.keyboardRatePerSec ?: 0, 12, AccentViolet, Modifier.weight(1f))
        }
    }
}

/** [fullScaleRate] is the per-second rate that fills the intensity bar. */
@Composable
private fun InputTile(
    icon: ImageVector,
    label: String,
    active: Boolean,
    ratePerSec: Int,
    fullScaleRate: Int,
    accent: Color,
    modifier: Modifier = Modifier
) {
    val background by animateColorAsState(if (active) accent.copy(alpha = 0.18f) else SurfaceElevated, label = "tileBg")
    val border by animateColorAsState(if (active) accent else CardStroke, label = "tileBorder")

    Surface(modifier = modifier, shape = RoundedCornerShape(16.dp), color = background, border = BorderStroke(1.dp, border)) {
        Column(modifier = Modifier.padding(14.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically, modifier = Modifier.fillMaxWidth()) {
                Icon(icon, contentDescription = null, tint = if (active) accent else TextMuted, modifier = Modifier.size(22.dp))
                Spacer(modifier = Modifier.weight(1f))
                if (active) {
                    PulseDot(color = accent, pulsing = true, size = 6.dp)
                    Spacer(modifier = Modifier.width(2.dp))
                }
                Text(
                    if (active) "감지됨" else "대기",
                    style = MaterialTheme.typography.labelSmall,
                    color = if (active) accent else TextMuted
                )
            }
            Text(label, style = MaterialTheme.typography.titleSmall)
            Text("초당 ${ratePerSec}회", style = MaterialTheme.typography.bodySmall, color = TextMuted)
            AnimatedBar(
                fraction = if (active) (ratePerSec.toFloat() / fullScaleRate).coerceAtLeast(0.08f) else 0f,
                color = accent,
                height = 4.dp,
                trackColor = BgMidnight
            )
        }
    }
}

@Composable
private fun HardwareUsageCard(snap: ActivitySnapshotDto?, isOnline: Boolean) {
    AppCard {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Icon(Icons.Default.Memory, contentDescription = null, tint = AccentSky, modifier = Modifier.size(20.dp))
            Text("PC 사용량", style = MaterialTheme.typography.titleMedium)
        }

        val hardware = snap?.hardware
        when {
            !isOnline || snap == null ->
                Text("PC가 연결되면 CPU와 메모리 사용량을 보여 드립니다.", style = MaterialTheme.typography.bodySmall, color = TextMuted)
            !snap.hardwareMonitoringEnabled ->
                Text(
                    "PC에서 사용량 측정을 꺼 두었습니다. PC의 WakeUpPC 창에서 'CPU · 메모리 사용량 측정'을 켜면 여기에 표시됩니다.",
                    style = MaterialTheme.typography.bodySmall,
                    color = TextMuted
                )
            hardware == null ->
                Text("사용량을 측정하는 중입니다...", style = MaterialTheme.typography.bodySmall, color = TextMuted)
            else -> {
                UsageRow("CPU", "${"%.1f".format(hardware.cpuUsagePercent)}%", (hardware.cpuUsagePercent / 100.0).toFloat(), AccentSky)
                UsageRow(
                    "메모리",
                    "${"%.1f".format(hardware.memoryUsedMb / 1024.0)} / ${"%.1f".format(hardware.memoryTotalMb / 1024.0)} GB (${"%.0f".format(hardware.memoryUsagePercent)}%)",
                    (hardware.memoryUsagePercent / 100.0).toFloat(),
                    AccentEmerald
                )
            }
        }
    }
}

@Composable
private fun UsageRow(label: String, value: String, fraction: Float, color: Color) {
    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
            Text(label, style = MaterialTheme.typography.bodySmall, color = TextMuted)
            Text(value, style = MaterialTheme.typography.titleSmall, color = color)
        }
        AnimatedBar(fraction = fraction, color = color)
    }
}
