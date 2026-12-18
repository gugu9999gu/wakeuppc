package com.wakeuppc.app.ui

import androidx.compose.foundation.clickable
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
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.filled.Computer
import androidx.compose.material.icons.filled.Delete
import androidx.compose.material.icons.filled.Edit
import androidx.compose.material.icons.filled.PowerSettingsNew
import androidx.compose.material.icons.filled.Radar
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.AssistChip
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FloatingActionButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Scaffold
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
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.wakeuppc.app.domain.DiscoveryAnnouncementDto
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.ui.theme.AccentCoral
import com.wakeuppc.app.ui.theme.AccentEmerald
import com.wakeuppc.app.ui.theme.AccentSky
import com.wakeuppc.app.ui.theme.BgMidnight
import com.wakeuppc.app.ui.theme.SurfaceCard
import com.wakeuppc.app.ui.theme.SurfaceElevated
import com.wakeuppc.app.ui.theme.TextMuted

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun PcListScreen(
    devices: List<PcDevice>,
    discovered: List<DiscoveryAnnouncementDto>,
    isScanning: Boolean,
    isActionBusy: Boolean,
    bannerMessage: String?,
    onDismissBanner: () -> Unit,
    onScanLan: () -> Unit,
    onAddClick: () -> Unit,
    onAddFromDiscovery: (DiscoveryAnnouncementDto) -> Unit,
    onEditClick: (PcDevice) -> Unit,
    onDeleteConfirm: (PcDevice) -> Unit,
    onWakeClick: (PcDevice) -> Unit,
    onOpenMonitor: (PcDevice) -> Unit
) {
    var pendingDelete by remember { mutableStateOf<PcDevice?>(null) }

    Scaffold(
        containerColor = BgMidnight,
        topBar = {
            TopAppBar(
                colors = TopAppBarDefaults.topAppBarColors(containerColor = BgMidnight),
                title = {
                    Column {
                        Text("WakeUpPC", fontWeight = FontWeight.Bold)
                        Text("원격 PC 전원 켜기 · 실시간 활동 감지", style = MaterialTheme.typography.labelSmall, color = TextMuted)
                    }
                },
                actions = {
                    IconButton(onClick = onScanLan, enabled = !isScanning) {
                        if (isScanning) {
                            CircularProgressIndicator(modifier = Modifier.size(20.dp), strokeWidth = 2.dp)
                        } else {
                            Icon(Icons.Default.Radar, contentDescription = "LAN PC 자동 탐색", tint = AccentSky)
                        }
                    }
                }
            )
        },
        floatingActionButton = {
            FloatingActionButton(
                onClick = onAddClick,
                containerColor = AccentEmerald
            ) {
                Icon(Icons.Default.Add, contentDescription = "PC 등록")
            }
        }
    ) { padding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(padding)
        ) {
            if (!bannerMessage.isNullOrBlank()) {
                Card(
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(horizontal = 16.dp, vertical = 6.dp),
                    colors = CardDefaults.cardColors(containerColor = SurfaceElevated)
                ) {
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

            if (discovered.isNotEmpty()) {
                Card(
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(horizontal = 16.dp, vertical = 6.dp),
                    colors = CardDefaults.cardColors(containerColor = SurfaceElevated)
                ) {
                    Column(modifier = Modifier.padding(14.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text("같은 Wi-Fi에서 발견된 PC", style = MaterialTheme.typography.labelLarge, color = AccentSky)
                        discovered.forEach { item ->
                            Row(
                                modifier = Modifier.fillMaxWidth(),
                                verticalAlignment = Alignment.CenterVertically,
                                horizontalArrangement = Arrangement.SpaceBetween
                            ) {
                                Column(modifier = Modifier.weight(1f)) {
                                    Text(item.hostName, fontWeight = FontWeight.SemiBold)
                                    Text("${item.lanIp}:${item.agentPort} · ${item.macAddress}", style = MaterialTheme.typography.bodySmall, color = TextMuted)
                                }
                                OutlinedButton(onClick = { onAddFromDiscovery(item) }) {
                                    Text("등록")
                                }
                            }
                        }
                    }
                }
            }

            if (devices.isEmpty()) {
                Box(modifier = Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                    Column(
                        horizontalAlignment = Alignment.CenterHorizontally,
                        modifier = Modifier.padding(32.dp)
                    ) {
                        Icon(Icons.Default.Computer, contentDescription = null, modifier = Modifier.size(56.dp), tint = TextMuted)
                        Spacer(modifier = Modifier.height(12.dp))
                        Text("등록된 PC가 없습니다", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                        Spacer(modifier = Modifier.height(6.dp))
                        Text(
                            "우측 하단 + 버튼으로 PC 앱의 페어링 코드를 붙여넣거나,\n상단 레이더 아이콘으로 같은 Wi-Fi의 PC를 탐색하세요.",
                            style = MaterialTheme.typography.bodySmall,
                            color = TextMuted
                        )
                        Spacer(modifier = Modifier.height(18.dp))
                        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                            OutlinedButton(onClick = onScanLan, enabled = !isScanning) {
                                Text("Wi-Fi 자동 탐색")
                            }
                            Button(onClick = onAddClick) {
                                Text("PC 등록하기")
                            }
                        }
                    }
                }
            } else {
                LazyColumn(
                    contentPadding = PaddingValues(16.dp),
                    verticalArrangement = Arrangement.spacedBy(12.dp)
                ) {
                    items(devices, key = { it.id }) { device ->
                        PcDeviceCard(
                            device = device,
                            isBusy = isActionBusy,
                            onOpenMonitor = { onOpenMonitor(device) },
                            onWake = { onWakeClick(device) },
                            onEdit = { onEditClick(device) },
                            onDelete = { pendingDelete = device }
                        )
                    }
                }
            }
        }
    }

    pendingDelete?.let { target ->
        AlertDialog(
            onDismissRequest = { pendingDelete = null },
            title = { Text("PC 삭제") },
            text = { Text("'${target.name}' (${target.macAddress}) 기기를 목록에서 삭제할까요?") },
            confirmButton = {
                Button(
                    onClick = {
                        onDeleteConfirm(target)
                        pendingDelete = null
                    },
                    colors = ButtonDefaults.buttonColors(containerColor = AccentCoral)
                ) { Text("삭제") }
            },
            dismissButton = {
                TextButton(onClick = { pendingDelete = null }) { Text("취소") }
            }
        )
    }
}

@Composable
private fun PcDeviceCard(
    device: PcDevice,
    isBusy: Boolean,
    onOpenMonitor: () -> Unit,
    onWake: () -> Unit,
    onEdit: () -> Unit,
    onDelete: () -> Unit
) {
    Card(
        modifier = Modifier
            .fillMaxWidth()
            .clickable(onClick = onOpenMonitor),
        shape = RoundedCornerShape(16.dp),
        colors = CardDefaults.cardColors(containerColor = SurfaceCard)
    ) {
        Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.SpaceBetween
            ) {
                Column(modifier = Modifier.weight(1f)) {
                    Text(device.name, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
                    Text(
                        "${device.macAddress}  ·  ${device.lanIp.ifBlank { "Relay 전용" }}",
                        style = MaterialTheme.typography.bodySmall,
                        color = TextMuted
                    )
                }
                Row {
                    IconButton(onClick = onEdit) {
                        Icon(Icons.Default.Edit, contentDescription = "수정", tint = TextMuted)
                    }
                    IconButton(onClick = onDelete) {
                        Icon(Icons.Default.Delete, contentDescription = "삭제", tint = AccentCoral)
                    }
                }
            }

            Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                if (device.lanIp.isNotBlank()) {
                    AssistChip(onClick = onOpenMonitor, label = { Text("LAN :${device.agentPort}") })
                }
                if (device.wanHost.isNotBlank()) {
                    AssistChip(onClick = onOpenMonitor, label = { Text("WAN WoL") })
                }
                if (device.relayUrl.isNotBlank()) {
                    AssistChip(onClick = onOpenMonitor, label = { Text("Relay") })
                }
            }

            Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
                Button(
                    onClick = onWake,
                    enabled = !isBusy,
                    modifier = Modifier.weight(1f)
                ) {
                    Icon(Icons.Default.PowerSettingsNew, contentDescription = null, modifier = Modifier.size(18.dp))
                    Spacer(modifier = Modifier.width(6.dp))
                    Text("PC 켜기 (WoL)")
                }
                OutlinedButton(
                    onClick = onOpenMonitor,
                    modifier = Modifier.weight(1f)
                ) {
                    Text("실시간 감지")
                }
            }
        }
    }
}
