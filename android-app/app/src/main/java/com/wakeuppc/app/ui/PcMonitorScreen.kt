package com.wakeuppc.app.ui

import androidx.compose.animation.animateColorAsState
import androidx.compose.foundation.BorderStroke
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
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Scaffold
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
import androidx.compose.ui.text.font.FontWeight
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
import com.wakeuppc.app.ui.theme.SurfaceCard
import com.wakeuppc.app.ui.theme.SurfaceElevated
import com.wakeuppc.app.ui.theme.TextMuted
import com.wakeuppc.app.ui.theme.TextPrimary

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun PcMonitorScreen(
    device: PcDevice,
    monitor: LiveMonitorState,
    isActionBusy: Boolean,
    bannerMessage: String?,
    onDismissBanner: () -> Unit,
    onBack: () -> Unit,
    onEdit: () -> Unit,
    onWakeLanOrWan: () -> Unit,
    onWakeViaRelay: () -> Unit,
    onLockPcConfirmed: () -> Unit,
    onChangeMode: (ConnectionMode) -> Unit
) {
    var showLockDialog by remember { mutableStateOf(false) }
    val snap = monitor.snapshot
    val isOnline = monitor.connectionState == LiveConnectionState.CONNECTED_LAN ||
        monitor.connectionState == LiveConnectionState.CONNECTED_RELAY

    Scaffold(
        containerColor = BgMidnight,
        topBar = {
            TopAppBar(
                colors = TopAppBarDefaults.topAppBarColors(containerColor = BgMidnight),
                navigationIcon = {
                    IconButton(onClick = onBack) {
                        Icon(Icons.AutoMirrored.Filled.ArrowBack, contentDescription = "뒤로")
                    }
                },
                title = {
                    Column {
                        Text(device.name, fontWeight = FontWeight.Bold)
                        Text("${monitor.activeTransportLabel} · ${device.macAddress}", style = MaterialTheme.typography.labelSmall, color = TextMuted)
                    }
                },
                actions = {
                    IconButton(onClick = onEdit) {
                        Icon(Icons.Default.Edit, contentDescription = "PC 설정 수정")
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
                .padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp)
        ) {
            if (!bannerMessage.isNullOrBlank()) {
                Card(colors = CardDefaults.cardColors(containerColor = SurfaceElevated)) {
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .padding(horizontal = 14.dp, vertical = 10.dp),
                        verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.SpaceBetween
                    ) {
                        Text(bannerMessage, style = MaterialTheme.typography.bodySmall, modifier = Modifier.weight(1f))
                        TextButton(onClick = onDismissBanner) { Text("확인") }
                    }
                }
            }

            HeroStatusCard(isOnline = isOnline, monitor = monitor, snap = snap, device = device, onChangeMode = onChangeMode)

            // Remote Power & Instant Lock Action Row
            Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
                Button(
                    onClick = onWakeLanOrWan,
                    enabled = !isActionBusy,
                    modifier = Modifier.weight(1f).height(52.dp),
                    shape = RoundedCornerShape(14.dp)
                ) {
                    Icon(Icons.Default.PowerSettingsNew, contentDescription = null)
                    Spacer(modifier = Modifier.width(6.dp))
                    Text("PC 켜기 (WoL)", fontWeight = FontWeight.SemiBold)
                }

                Button(
                    onClick = { showLockDialog = true },
                    enabled = !isActionBusy && isOnline,
                    modifier = Modifier.weight(1f).height(52.dp),
                    shape = RoundedCornerShape(14.dp),
                    colors = ButtonDefaults.buttonColors(
                        containerColor = AccentAmber,
                        contentColor = Color(0xFF1F1600)
                    )
                ) {
                    Icon(Icons.Default.Lock, contentDescription = null)
                    Spacer(modifier = Modifier.width(6.dp))
                    Text("PC 즉시 잠금", fontWeight = FontWeight.Bold)
                }
            }

            if (device.relayUrl.isNotBlank()) {
                OutlinedButton(
                    onClick = onWakeViaRelay,
                    enabled = !isActionBusy,
                    modifier = Modifier.fillMaxWidth()
                ) {
                    Text("외부 Relay 브리지로 WoL 보내기")
                }
            }

            // Real-time Mouse & Keyboard Detection Grid
            ActivityTelemetryCard(snap = snap, isOnline = isOnline)

            // Ultra-lightweight Hardware Usage Card
            HardwareUsageCard(snap = snap, isOnline = isOnline)
        }
    }

    if (showLockDialog) {
        AlertDialog(
            onDismissRequest = { showLockDialog = false },
            title = { Text("PC 화면 즉시 잠금") },
            text = { Text("'${device.name}'의 Windows 화면을 지금 즉시 잠금 상태로 전환할까요?") },
            confirmButton = {
                Button(
                    onClick = {
                        showLockDialog = false
                        onLockPcConfirmed()
                    },
                    colors = ButtonDefaults.buttonColors(containerColor = AccentAmber, contentColor = Color(0xFF1F1600))
                ) { Text("지금 잠금") }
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
    val (headline, badgeColor) = when {
        !isOnline -> when (monitor.connectionState) {
            LiveConnectionState.AUTH_ERROR -> "인증 토큰 불일치" to AccentCoral
            LiveConnectionState.CONNECTING -> "PC 연결 확인 중..." to AccentSky
            else -> "PC 꺼짐 또는 오프라인" to AccentCoral
        }
        snap == null -> "실시간 연결됨" to AccentEmerald
        snap.isLocked -> "화면 잠금됨 (Locked)" to AccentAmber
        snap.summaryStatus == "mouse+keyboard" -> "마우스 + 키보드 조작 중" to AccentEmerald
        snap.summaryStatus == "typing" -> "키보드 입력 중" to AccentViolet
        snap.summaryStatus == "mouse" -> "마우스 조작 중" to AccentSky
        snap.isIdle -> "유휴 상태 (${formatDuration(snap.idleSeconds)})" to TextMuted
        else -> "PC 활성 대기 중" to AccentEmerald
    }

    val animatedBorder by animateColorAsState(badgeColor.copy(alpha = 0.6f), label = "statusBorder")

    Card(
        modifier = Modifier.fillMaxWidth(),
        shape = RoundedCornerShape(18.dp),
        colors = CardDefaults.cardColors(containerColor = SurfaceCard),
        border = BorderStroke(1.5.dp, animatedBorder)
    ) {
        Column(modifier = Modifier.padding(18.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Surface(color = badgeColor, shape = RoundedCornerShape(50), modifier = Modifier.size(10.dp)) {}
                Text(monitor.statusDetail, style = MaterialTheme.typography.labelMedium, color = TextMuted)
            }
            Text(headline, style = MaterialTheme.typography.headlineSmall, fontWeight = FontWeight.Bold, color = badgeColor)

            if (snap != null && isOnline) {
                Text(
                    "유휴 시간: ${formatDuration(snap.idleSeconds)}   ·   에이전트 가동: ${formatDuration(snap.uptimeSeconds)}",
                    style = MaterialTheme.typography.bodySmall,
                    color = TextMuted
                )
            }

            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                ConnectionMode.entries.forEach { mode ->
                    val label = when (mode) {
                        ConnectionMode.AUTO -> "자동"
                        ConnectionMode.LAN_DIRECT -> "LAN 직접"
                        ConnectionMode.RELAY -> "WAN Relay"
                    }
                    FilterChip(
                        selected = device.connectionMode == mode,
                        onClick = { onChangeMode(mode) },
                        label = { Text(label) }
                    )
                }
            }
        }
    }
}

@Composable
private fun ActivityTelemetryCard(snap: ActivitySnapshotDto?, isOnline: Boolean) {
    Card(
        modifier = Modifier.fillMaxWidth(),
        shape = RoundedCornerShape(18.dp),
        colors = CardDefaults.cardColors(containerColor = SurfaceCard)
    ) {
        Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Text("실시간 마우스 · 키보드 감지", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                Text("키 내용 미수집", style = MaterialTheme.typography.labelSmall, color = AccentEmerald)
            }

            Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
                InputIndicatorTile(
                    icon = Icons.Default.Mouse,
                    label = "마우스 이동",
                    active = isOnline && snap?.mouseMoving == true,
                    rate = "${snap?.mouseMoveRatePerSec ?: 0} /초",
                    accent = AccentSky,
                    modifier = Modifier.weight(1f)
                )
                InputIndicatorTile(
                    icon = Icons.Default.TouchApp,
                    label = "마우스 클릭",
                    active = isOnline && snap?.mouseClicking == true,
                    rate = "${snap?.mouseClickRatePerSec ?: 0} /초",
                    accent = AccentEmerald,
                    modifier = Modifier.weight(1f)
                )
            }

            Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
                InputIndicatorTile(
                    icon = Icons.Default.UnfoldMore,
                    label = "마우스 휠",
                    active = isOnline && snap?.mouseScrolling == true,
                    rate = "${snap?.mouseWheelRatePerSec ?: 0} /초",
                    accent = AccentAmber,
                    modifier = Modifier.weight(1f)
                )
                InputIndicatorTile(
                    icon = Icons.Default.Keyboard,
                    label = "키보드 입력",
                    active = isOnline && snap?.keyboardTyping == true,
                    rate = "${snap?.keyboardRatePerSec ?: 0} /초",
                    accent = AccentViolet,
                    modifier = Modifier.weight(1f)
                )
            }
        }
    }
}

@Composable
private fun InputIndicatorTile(
    icon: ImageVector,
    label: String,
    active: Boolean,
    rate: String,
    accent: Color,
    modifier: Modifier = Modifier
) {
    val bgColor by animateColorAsState(
        if (active) accent.copy(alpha = 0.22f) else SurfaceElevated,
        label = "tileBg"
    )
    val borderColor by animateColorAsState(
        if (active) accent else Color.Transparent,
        label = "tileBorder"
    )

    Card(
        modifier = modifier,
        shape = RoundedCornerShape(14.dp),
        colors = CardDefaults.cardColors(containerColor = bgColor),
        border = BorderStroke(1.2.dp, borderColor)
    ) {
        Column(modifier = Modifier.padding(14.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.SpaceBetween, modifier = Modifier.fillMaxWidth()) {
                Icon(icon, contentDescription = null, tint = if (active) accent else TextMuted, modifier = Modifier.size(20.dp))
                Text(
                    if (active) "감지됨" else "대기",
                    style = MaterialTheme.typography.labelSmall,
                    fontWeight = FontWeight.Bold,
                    color = if (active) accent else TextMuted
                )
            }
            Text(label, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold, color = TextPrimary)
            Text(rate, style = MaterialTheme.typography.labelSmall, color = TextMuted)
        }
    }
}

@Composable
private fun HardwareUsageCard(snap: ActivitySnapshotDto?, isOnline: Boolean) {
    Card(
        modifier = Modifier.fillMaxWidth(),
        shape = RoundedCornerShape(18.dp),
        colors = CardDefaults.cardColors(containerColor = SurfaceCard)
    ) {
        Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Icon(Icons.Default.Memory, contentDescription = null, tint = AccentSky, modifier = Modifier.size(20.dp))
                Text("초경량 하드웨어 사용률", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
            }

            if (!isOnline || snap == null) {
                Text("PC가 온라인일 때만 측정값을 표시합니다.", style = MaterialTheme.typography.bodySmall, color = TextMuted)
            } else if (!snap.hardwareMonitoringEnabled) {
                Text("PC 에이전트에서 하드웨어 측정이 꺼져 있습니다 (리소스 0%).", style = MaterialTheme.typography.bodySmall, color = TextMuted)
            } else if (snap.hardware == null) {
                Text("첫 번째 초경량 샘플을 수집하는 중입니다...", style = MaterialTheme.typography.bodySmall, color = TextMuted)
            } else {
                val hw = snap.hardware
                val cpuFraction = (hw.cpuUsagePercent / 100.0).toFloat().coerceIn(0f, 1f)
                val ramFraction = (hw.memoryUsagePercent / 100.0).toFloat().coerceIn(0f, 1f)

                Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                    Text("CPU 사용률", style = MaterialTheme.typography.bodySmall, color = TextMuted)
                    Text("${"%.1f".format(hw.cpuUsagePercent)}%", fontWeight = FontWeight.Bold, color = AccentSky)
                }
                LinearProgressIndicator(
                    progress = { cpuFraction },
                    modifier = Modifier.fillMaxWidth().height(8.dp),
                    color = AccentSky,
                    trackColor = SurfaceElevated
                )

                Spacer(modifier = Modifier.height(2.dp))

                Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                    Text("메모리(RAM)", style = MaterialTheme.typography.bodySmall, color = TextMuted)
                    val usedGb = hw.memoryUsedMb / 1024.0
                    val totalGb = hw.memoryTotalMb / 1024.0
                    Text(
                        "${"%.1f".format(usedGb)} / ${"%.1f".format(totalGb)} GB (${"%.1f".format(hw.memoryUsagePercent)}%)",
                        fontWeight = FontWeight.Bold,
                        color = AccentEmerald
                    )
                }
                LinearProgressIndicator(
                    progress = { ramFraction },
                    modifier = Modifier.fillMaxWidth().height(8.dp),
                    color = AccentEmerald,
                    trackColor = SurfaceElevated
                )
            }
        }
    }
}

private fun formatDuration(totalSeconds: Long): String {
    val sec = totalSeconds.coerceAtLeast(0L)
    val h = sec / 3600
    val m = (sec % 3600) / 60
    val s = sec % 60
    return when {
        h > 0 -> "${h}시간 ${m}분 ${s}초"
        m > 0 -> "${m}분 ${s}초"
        else -> "${s}초"
    }
}
