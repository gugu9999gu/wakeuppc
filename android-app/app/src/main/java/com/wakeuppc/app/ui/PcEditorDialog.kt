package com.wakeuppc.app.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.FilterChip
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalClipboardManager
import androidx.compose.ui.unit.dp
import com.wakeuppc.app.domain.ConnectionMode
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.domain.PcDeviceValidator
import com.wakeuppc.app.ui.theme.AccentCoral
import com.wakeuppc.app.ui.theme.TextMuted

@Composable
fun PcEditorDialog(
    initialDevice: PcDevice,
    isEditing: Boolean,
    onParsePairingJson: (String) -> Result<PcDevice>,
    onDismiss: () -> Unit,
    onSave: (PcDevice) -> Unit
) {
    val clipboard = LocalClipboardManager.current
    var deviceId by remember(initialDevice) { mutableStateOf(initialDevice.deviceId) }
    var name by remember(initialDevice) { mutableStateOf(initialDevice.name) }
    var mac by remember(initialDevice) { mutableStateOf(initialDevice.macAddress) }
    var lanIp by remember(initialDevice) { mutableStateOf(initialDevice.lanIp) }
    var broadcastIp by remember(initialDevice) { mutableStateOf(initialDevice.broadcastIp) }
    var agentPort by remember(initialDevice) { mutableStateOf(initialDevice.agentPort.toString()) }
    var wolPort by remember(initialDevice) { mutableStateOf(initialDevice.wolPort.toString()) }
    var authToken by remember(initialDevice) { mutableStateOf(initialDevice.authToken) }
    var wanHost by remember(initialDevice) { mutableStateOf(initialDevice.wanHost) }
    var wanWolPort by remember(initialDevice) { mutableStateOf(initialDevice.wanWolPort.toString()) }
    var relayUrl by remember(initialDevice) { mutableStateOf(initialDevice.relayUrl) }
    var mode by remember(initialDevice) { mutableStateOf(initialDevice.connectionMode) }
    var errorMessage by remember { mutableStateOf<String?>(null) }

    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(if (isEditing) "PC 정보 수정" else "새 PC 등록") },
        text = {
            Column(
                modifier = Modifier
                    .fillMaxWidth()
                    .verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(10.dp)
            ) {
                OutlinedButton(
                    onClick = {
                        val pasted = clipboard.getText()?.text.orEmpty()
                        onParsePairingJson(pasted).fold(
                            onSuccess = { parsed ->
                                deviceId = parsed.deviceId
                                name = parsed.name
                                mac = parsed.macAddress
                                lanIp = parsed.lanIp
                                broadcastIp = parsed.broadcastIp
                                agentPort = parsed.agentPort.toString()
                                authToken = parsed.authToken
                                if (parsed.relayUrl.isNotBlank()) relayUrl = parsed.relayUrl
                                errorMessage = null
                            },
                            onFailure = { errorMessage = it.message }
                        )
                    },
                    modifier = Modifier.fillMaxWidth()
                ) {
                    Text("클립보드에서 PC 페어링 코드(JSON) 불러오기")
                }

                if (errorMessage != null) {
                    Text(errorMessage!!, color = AccentCoral, style = MaterialTheme.typography.bodySmall)
                }

                OutlinedTextField(
                    value = name,
                    onValueChange = { name = it },
                    label = { Text("PC 이름 (예: 거실 데스크탑)") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )
                OutlinedTextField(
                    value = mac,
                    onValueChange = { mac = it },
                    label = { Text("MAC 주소 (예: AA:BB:CC:DD:EE:FF)") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )
                OutlinedTextField(
                    value = lanIp,
                    onValueChange = { lanIp = it },
                    label = { Text("LAN IP (예: 192.168.0.15)") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedTextField(
                        value = broadcastIp,
                        onValueChange = { broadcastIp = it },
                        label = { Text("Broadcast IP") },
                        singleLine = true,
                        modifier = Modifier.weight(1.4f)
                    )
                    OutlinedTextField(
                        value = wolPort,
                        onValueChange = { wolPort = it.filter(Char::isDigit) },
                        label = { Text("WoL 포트") },
                        singleLine = true,
                        modifier = Modifier.weight(1f)
                    )
                }
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedTextField(
                        value = agentPort,
                        onValueChange = { agentPort = it.filter(Char::isDigit) },
                        label = { Text("에이전트 포트") },
                        singleLine = true,
                        modifier = Modifier.weight(1f)
                    )
                    OutlinedTextField(
                        value = deviceId,
                        onValueChange = { deviceId = it },
                        label = { Text("Device ID (선택)") },
                        singleLine = true,
                        modifier = Modifier.weight(1.2f)
                    )
                }
                OutlinedTextField(
                    value = authToken,
                    onValueChange = { authToken = it },
                    label = { Text("보안 인증 토큰 (PC 앱 표시 값)") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )

                HorizontalDivider(modifier = Modifier.padding(vertical = 4.dp))
                Text("외부망 (WAN / Relay) 선택 설정", style = MaterialTheme.typography.labelLarge, color = TextMuted)

                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedTextField(
                        value = wanHost,
                        onValueChange = { wanHost = it },
                        label = { Text("WAN DDNS/공인IP") },
                        singleLine = true,
                        modifier = Modifier.weight(1.4f)
                    )
                    OutlinedTextField(
                        value = wanWolPort,
                        onValueChange = { wanWolPort = it.filter(Char::isDigit) },
                        label = { Text("외부 포트") },
                        singleLine = true,
                        modifier = Modifier.weight(0.9f)
                    )
                }
                OutlinedTextField(
                    value = relayUrl,
                    onValueChange = { relayUrl = it },
                    label = { Text("Relay URL (예: wss://relay.example.com)") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )

                Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    ConnectionMode.entries.forEach { option ->
                        val label = when (option) {
                            ConnectionMode.AUTO -> "자동"
                            ConnectionMode.LAN_DIRECT -> "LAN 전용"
                            ConnectionMode.RELAY -> "Relay"
                        }
                        FilterChip(
                            selected = mode == option,
                            onClick = { mode = option },
                            label = { Text(label) }
                        )
                    }
                }
                Spacer(modifier = Modifier.height(4.dp))
            }
        },
        confirmButton = {
            Button(onClick = {
                val candidate = initialDevice.copy(
                    deviceId = deviceId,
                    name = name,
                    macAddress = mac,
                    lanIp = lanIp,
                    broadcastIp = broadcastIp,
                    agentPort = agentPort.toIntOrNull() ?: -1,
                    wolPort = wolPort.toIntOrNull() ?: -1,
                    wanHost = wanHost,
                    wanWolPort = wanWolPort.toIntOrNull() ?: 9,
                    relayUrl = relayUrl,
                    authToken = authToken,
                    connectionMode = mode
                )
                val validation = PcDeviceValidator.validate(candidate)
                if (!validation.isValid) {
                    errorMessage = validation.errors.values.first()
                } else {
                    onSave(candidate)
                }
            }) {
                Text(if (isEditing) "수정 저장" else "등록")
            }
        },
        dismissButton = {
            TextButton(onClick = onDismiss) { Text("취소") }
        }
    )
}
