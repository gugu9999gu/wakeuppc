package com.wakeuppc.app.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Computer
import androidx.compose.material.icons.filled.Delete
import androidx.compose.material.icons.filled.Edit
import androidx.compose.material.icons.filled.MonitorHeart
import androidx.compose.material.icons.filled.PowerSettingsNew
import androidx.compose.material.icons.filled.QrCodeScanner
import androidx.compose.material.icons.filled.Radar
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.ExtendedFloatingActionButton
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.wakeuppc.app.domain.DiscoveryAnnouncementDto
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.ui.theme.AccentAmber
import com.wakeuppc.app.ui.theme.AccentCoral
import com.wakeuppc.app.ui.theme.AccentEmerald
import com.wakeuppc.app.ui.theme.AccentSky
import com.wakeuppc.app.ui.theme.AccentViolet
import com.wakeuppc.app.ui.theme.BgMidnight
import com.wakeuppc.app.ui.theme.SurfaceElevated
import com.wakeuppc.app.ui.theme.TextMuted

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun PcListScreen(
    devices: List<PcDevice>,
    discovered: List<DiscoveryAnnouncementDto>,
    isScanning: Boolean,
    isActionBusy: Boolean,
    snackbarHostState: SnackbarHostState,
    onScanQr: () -> Unit,
    onScanLan: () -> Unit,
    onAddClick: () -> Unit,
    onAddFromDiscovery: (DiscoveryAnnouncementDto) -> Unit,
    onEditClick: (PcDevice) -> Unit,
    onDeleteConfirm: (PcDevice) -> Unit,
    onWakeClick: (PcDevice) -> Unit,
    onOpenMonitor: (PcDevice) -> Unit
) {
    val haptics = LocalHapticFeedback.current
    var pendingDelete by remember { mutableStateOf<PcDevice?>(null) }
    var wakingId by remember { mutableStateOf<String?>(null) }
    LaunchedEffect(isActionBusy) {
        if (!isActionBusy) wakingId = null
    }

    Scaffold(
        containerColor = BgMidnight,
        snackbarHost = { SnackbarHost(snackbarHostState) },
        topBar = {
            TopAppBar(
                colors = TopAppBarDefaults.topAppBarColors(containerColor = BgMidnight),
                title = {
                    Column {
                        Text("WakeUpPC", style = MaterialTheme.typography.titleLarge)
                        Text(
                            if (devices.isEmpty()) "내 PC를 켜고, 잠그고, 지켜보세요" else "연동된 PC ${devices.size}대",
                            style = MaterialTheme.typography.labelSmall,
                            color = TextMuted
                        )
                    }
                },
                actions = {
                    IconButton(onClick = onScanQr) {
                        Icon(Icons.Default.QrCodeScanner, contentDescription = "QR 코드로 PC 연동", tint = AccentEmerald)
                    }
                    IconButton(onClick = onScanLan, enabled = !isScanning) {
                        if (isScanning) {
                            CircularProgressIndicator(modifier = Modifier.size(20.dp), strokeWidth = 2.dp)
                        } else {
                            Icon(Icons.Default.Radar, contentDescription = "같은 Wi-Fi에서 PC 찾기", tint = AccentSky)
                        }
                    }
                }
            )
        },
        floatingActionButton = {
            if (devices.isNotEmpty()) {
                ExtendedFloatingActionButton(
                    onClick = onScanQr,
                    containerColor = AccentEmerald,
                    contentColor = Color(0xFF052E16),
                    icon = { Icon(Icons.Default.QrCodeScanner, contentDescription = null) },
                    text = { Text("QR 연동", fontWeight = FontWeight.Bold) }
                )
            }
        }
    ) { padding ->
        LazyColumn(
            modifier = Modifier.fillMaxSize().padding(padding),
            contentPadding = PaddingValues(start = 16.dp, end = 16.dp, top = 8.dp, bottom = 96.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            if (discovered.isNotEmpty()) {
                item(key = "discovered") {
                    DiscoveredCard(discovered = discovered, onAdd = onAddFromDiscovery)
                }
            }

            if (devices.isEmpty()) {
                item(key = "empty") {
                    EmptyState(isScanning = isScanning, onScanQr = onScanQr, onScanLan = onScanLan, onAddClick = onAddClick)
                }
            } else {
                items(devices, key = { it.id }) { device ->
                    PcDeviceCard(
                        device = device,
                        isBusy = isActionBusy,
                        isWaking = isActionBusy && wakingId == device.id,
                        onOpenMonitor = { onOpenMonitor(device) },
                        onWake = {
                            haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                            wakingId = device.id
                            onWakeClick(device)
                        },
                        onEdit = { onEditClick(device) },
                        onDelete = { pendingDelete = device }
                    )
                }
                item(key = "manual") {
                    TextButton(onClick = onAddClick, modifier = Modifier.fillMaxWidth()) {
                        Text("QR 없이 직접 입력해서 등록", color = TextMuted)
                    }
                }
            }
        }
    }

    pendingDelete?.let { target ->
        AlertDialog(
            onDismissRequest = { pendingDelete = null },
            icon = { Icon(Icons.Default.Delete, contentDescription = null, tint = AccentCoral) },
            title = { Text("PC를 삭제할까요?") },
            text = { Text("'${target.name}'을(를) 목록에서 삭제합니다. 다시 사용하려면 QR 코드로 새로 연동해야 합니다.") },
            confirmButton = {
                Button(
                    onClick = {
                        onDeleteConfirm(target)
                        pendingDelete = null
                    },
                    colors = ButtonDefaults.buttonColors(containerColor = AccentCoral, contentColor = Color(0xFF450A0A))
                ) { Text("삭제") }
            },
            dismissButton = {
                TextButton(onClick = { pendingDelete = null }) { Text("취소") }
            }
        )
    }
}

@Composable
private fun DiscoveredCard(discovered: List<DiscoveryAnnouncementDto>, onAdd: (DiscoveryAnnouncementDto) -> Unit) {
    AppCard(borderColor = AccentSky.copy(alpha = 0.5f)) {
        Text("같은 Wi-Fi에서 찾은 PC", style = MaterialTheme.typography.titleSmall, color = AccentSky)
        discovered.forEach { item ->
            Row(modifier = Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Column(modifier = Modifier.weight(1f)) {
                    Text(item.hostName, style = MaterialTheme.typography.titleSmall, maxLines = 1, overflow = TextOverflow.Ellipsis)
                    Text("${item.lanIp} · ${item.macAddress}", style = MaterialTheme.typography.bodySmall, color = TextMuted)
                }
                OutlinedButton(onClick = { onAdd(item) }) { Text("등록") }
            }
        }
        Text(
            "잠금과 실시간 모니터를 쓰려면 등록 화면에서 QR 코드를 스캔해 인증 토큰을 채워 주세요.",
            style = MaterialTheme.typography.bodySmall,
            color = TextMuted
        )
    }
}

@Composable
private fun EmptyState(isScanning: Boolean, onScanQr: () -> Unit, onScanLan: () -> Unit, onAddClick: () -> Unit) {
    Column(
        modifier = Modifier.fillMaxWidth().padding(top = 20.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(18.dp)
    ) {
        Box(
            modifier = Modifier.size(84.dp).background(AccentEmerald.copy(alpha = 0.12f), CircleShape),
            contentAlignment = Alignment.Center
        ) {
            Icon(Icons.Default.Computer, contentDescription = null, modifier = Modifier.size(40.dp), tint = AccentEmerald)
        }
        Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Text("PC를 연동해 보세요", style = MaterialTheme.typography.headlineSmall)
            Text(
                "QR 코드 한 번이면 몇 초 만에 끝납니다.",
                style = MaterialTheme.typography.bodyMedium,
                color = TextMuted,
                textAlign = TextAlign.Center
            )
        }

        AppCard {
            OnboardingStep(1, "PC에서 WakeUpPC 실행", "작업 표시줄 알림 영역의 아이콘을 두 번 눌러 창을 엽니다.")
            OnboardingStep(2, "'휴대폰 연동' QR 코드 확인", "PC 창 오른쪽에 QR 코드가 표시됩니다.")
            OnboardingStep(3, "아래 버튼으로 QR 코드 스캔", "PC 정보가 자동으로 채워지면 등록만 누르세요.")
        }

        Button(onClick = onScanQr, modifier = Modifier.fillMaxWidth().height(56.dp), shape = RoundedCornerShape(16.dp)) {
            Icon(Icons.Default.QrCodeScanner, contentDescription = null)
            Spacer(modifier = Modifier.width(8.dp))
            Text("QR 코드 스캔으로 PC 연동", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
        }
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
            OutlinedButton(onClick = onScanLan, enabled = !isScanning, modifier = Modifier.weight(1f)) {
                Text(if (isScanning) "찾는 중..." else "Wi-Fi 자동 탐색")
            }
            OutlinedButton(onClick = onAddClick, modifier = Modifier.weight(1f)) {
                Text("직접 등록")
            }
        }
    }
}

@Composable
private fun OnboardingStep(number: Int, title: String, body: String) {
    Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.Top) {
        Box(
            modifier = Modifier.size(28.dp).background(AccentEmerald.copy(alpha = 0.16f), CircleShape),
            contentAlignment = Alignment.Center
        ) {
            Text("$number", style = MaterialTheme.typography.labelLarge, color = AccentEmerald, fontWeight = FontWeight.Bold)
        }
        Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
            Text(title, style = MaterialTheme.typography.titleSmall)
            Text(body, style = MaterialTheme.typography.bodySmall, color = TextMuted)
        }
    }
}

@Composable
private fun PcDeviceCard(
    device: PcDevice,
    isBusy: Boolean,
    isWaking: Boolean,
    onOpenMonitor: () -> Unit,
    onWake: () -> Unit,
    onEdit: () -> Unit,
    onDelete: () -> Unit
) {
    AppCard(onClick = onOpenMonitor) {
        Row(modifier = Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
            Box(
                modifier = Modifier.size(46.dp).background(SurfaceElevated, RoundedCornerShape(14.dp)),
                contentAlignment = Alignment.Center
            ) {
                Icon(Icons.Default.Computer, contentDescription = null, tint = AccentEmerald)
            }
            Spacer(modifier = Modifier.width(12.dp))
            Column(modifier = Modifier.weight(1f)) {
                Text(device.name, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold, maxLines = 1, overflow = TextOverflow.Ellipsis)
                Text(
                    device.lanIp.ifBlank { device.macAddress },
                    style = MaterialTheme.typography.bodySmall,
                    color = TextMuted
                )
            }
            IconButton(onClick = onEdit) {
                Icon(Icons.Default.Edit, contentDescription = "${device.name} 정보 수정", tint = TextMuted)
            }
            IconButton(onClick = onDelete) {
                Icon(Icons.Default.Delete, contentDescription = "${device.name} 삭제", tint = AccentCoral.copy(alpha = 0.85f))
            }
        }

        Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
            if (device.lanIp.isNotBlank()) TintedPill("LAN", AccentSky)
            if (device.wanHost.isNotBlank()) TintedPill("WAN", AccentAmber)
            if (device.relayUrl.isNotBlank()) TintedPill("Relay", AccentViolet)
            if (device.authToken.isBlank()) TintedPill("인증 토큰 없음", AccentCoral)
        }

        Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
            Button(onClick = onWake, enabled = !isBusy, modifier = Modifier.weight(1f).height(48.dp), shape = RoundedCornerShape(14.dp)) {
                if (isWaking) {
                    CircularProgressIndicator(modifier = Modifier.size(18.dp), strokeWidth = 2.dp, color = TextMuted)
                } else {
                    Icon(Icons.Default.PowerSettingsNew, contentDescription = null, modifier = Modifier.size(18.dp))
                }
                Spacer(modifier = Modifier.width(6.dp))
                Text(if (isWaking) "켜는 중..." else "PC 켜기", fontWeight = FontWeight.Bold)
            }
            FilledTonalButton(onClick = onOpenMonitor, modifier = Modifier.weight(1f).height(48.dp), shape = RoundedCornerShape(14.dp)) {
                Icon(Icons.Default.MonitorHeart, contentDescription = null, modifier = Modifier.size(18.dp), tint = AccentSky)
                Spacer(modifier = Modifier.width(6.dp))
                Text("실시간 모니터")
            }
        }
    }
}
