package com.wakeuppc.app.ui

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.filled.ContentPaste
import androidx.compose.material.icons.filled.QrCodeScanner
import androidx.compose.material.icons.filled.Visibility
import androidx.compose.material.icons.filled.VisibilityOff
import androidx.compose.material3.Button
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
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
import androidx.compose.ui.Modifier
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalClipboardManager
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.unit.dp
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.domain.PcDeviceValidator
import com.wakeuppc.app.ui.theme.AccentCoral
import com.wakeuppc.app.ui.theme.AccentEmerald
import com.wakeuppc.app.ui.theme.BgMidnight
import com.wakeuppc.app.ui.theme.TextMuted

/**
 * Full-screen editor for one PC, shown in place of the current screen (a Dialog window would be laid out
 * under the status bar on edge-to-edge devices). The quick-fill bar fills the pairing fields from the PC app's QR code
 * or from a copied pairing code; with [startWithScanner] the camera opens first.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun PcEditorDialog(
    initialDevice: PcDevice,
    isEditing: Boolean,
    startWithScanner: Boolean,
    onParsePairingCode: (String) -> Result<PcDevice>,
    onDismiss: () -> Unit,
    onSave: (PcDevice) -> Unit
) {
    val clipboard = LocalClipboardManager.current
    val haptics = LocalHapticFeedback.current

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

    var errors by remember { mutableStateOf<Map<String, String>>(emptyMap()) }
    var quickFillMessage by remember { mutableStateOf<String?>(null) }
    var quickFillFailed by remember { mutableStateOf(false) }
    var showScanner by remember { mutableStateOf(startWithScanner) }
    var tokenVisible by remember { mutableStateOf(false) }
    // True once the form holds something worth showing after the scanner closes.
    var formTouched by remember { mutableStateOf(!startWithScanner) }

    fun applyPairing(parsed: PcDevice, source: String) {
        deviceId = parsed.deviceId
        // Keep a name the user already chose for a saved PC.
        if (!isEditing || name.isBlank()) name = parsed.name
        mac = parsed.macAddress
        lanIp = parsed.lanIp
        broadcastIp = parsed.broadcastIp
        agentPort = parsed.agentPort.toString()
        authToken = parsed.authToken
        if (parsed.relayUrl.isNotBlank()) relayUrl = parsed.relayUrl
        errors = emptyMap()
        quickFillFailed = false
        quickFillMessage = "$source PC 정보를 채웠습니다. 확인한 뒤 ${if (isEditing) "저장" else "등록"}을 눌러 주세요."
        formTouched = true
    }

    fun pasteFromClipboard() {
        formTouched = true
        val pasted = clipboard.getText()?.text.orEmpty()
        if (pasted.isBlank()) {
            quickFillFailed = true
            quickFillMessage = "클립보드가 비어 있습니다. PC 앱에서 '페어링 코드 복사'를 누른 뒤 휴대폰으로 보내 붙여넣어 주세요."
            return
        }
        onParsePairingCode(pasted).fold(
            onSuccess = {
                haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                applyPairing(it, "클립보드에서")
            },
            onFailure = {
                quickFillFailed = true
                quickFillMessage = it.message ?: "페어링 코드를 읽을 수 없습니다."
            }
        )
    }

    fun closeScanner() {
        if (formTouched) showScanner = false else onDismiss()
    }

    fun save() {
        val candidate = initialDevice.copy(
            deviceId = deviceId,
            name = name,
            macAddress = mac,
            lanIp = lanIp,
            broadcastIp = broadcastIp,
            agentPort = agentPort.toIntOrNull() ?: -1,
            wolPort = wolPort.toIntOrNull() ?: -1,
            wanHost = wanHost,
            wanWolPort = wanWolPort.toIntOrNull() ?: if (wanHost.isBlank()) 9 else -1,
            relayUrl = relayUrl,
            authToken = authToken,
            connectionMode = mode
        )
        val validation = PcDeviceValidator.validate(candidate)
        errors = validation.errors
        if (validation.isValid) {
            onSave(candidate)
        } else {
            quickFillFailed = true
            quickFillMessage = "빨간색으로 표시된 항목을 확인해 주세요."
        }
    }

    BackHandler { if (showScanner) closeScanner() else onDismiss() }

    if (showScanner) {
        QrScannerScreen(
            onScanned = { parsed ->
                applyPairing(parsed, "QR 코드에서")
                showScanner = false
            },
            onPasteFromClipboard = {
                showScanner = false
                pasteFromClipboard()
            },
            onClose = ::closeScanner
        )
        return
    }

    Scaffold(
        modifier = Modifier.fillMaxSize().imePadding(),
        containerColor = BgMidnight,
        topBar = {
            TopAppBar(
                colors = TopAppBarDefaults.topAppBarColors(containerColor = BgMidnight),
                navigationIcon = {
                    IconButton(onClick = onDismiss) {
                        Icon(Icons.Default.Close, contentDescription = "저장하지 않고 닫기")
                    }
                },
                title = { Text(if (isEditing) "PC 정보 수정" else "새 PC 등록", style = MaterialTheme.typography.titleLarge) },
                actions = {
                    TextButton(onClick = ::save) {
                        Text(if (isEditing) "저장" else "등록", fontWeight = FontWeight.Bold)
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
                .padding(start = 16.dp, end = 16.dp, top = 4.dp, bottom = 24.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp)
        ) {
            AppCard(borderColor = AccentEmerald.copy(alpha = 0.45f)) {
                Text("빠르게 채우기", style = MaterialTheme.typography.titleSmall)
                Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
                    Button(
                        onClick = { showScanner = true },
                        modifier = Modifier.weight(1f).height(48.dp),
                        shape = RoundedCornerShape(14.dp)
                    ) {
                        Icon(Icons.Default.QrCodeScanner, contentDescription = null, modifier = Modifier.size(18.dp))
                        Spacer(modifier = Modifier.width(6.dp))
                        Text("QR 스캔", fontWeight = FontWeight.Bold)
                    }
                    OutlinedButton(
                        onClick = ::pasteFromClipboard,
                        modifier = Modifier.weight(1.3f).height(48.dp),
                        shape = RoundedCornerShape(14.dp),
                        contentPadding = PaddingValues(horizontal = 10.dp)
                    ) {
                        Icon(Icons.Default.ContentPaste, contentDescription = null, modifier = Modifier.size(18.dp))
                        Spacer(modifier = Modifier.width(6.dp))
                        Text("클립보드 붙여넣기", maxLines = 1)
                    }
                }
                Text(
                    quickFillMessage ?: "PC의 WakeUpPC 창에 있는 QR 코드나 '페어링 코드 복사'를 이용하면 아래 항목이 자동으로 채워집니다.",
                    style = MaterialTheme.typography.bodySmall,
                    color = when {
                        quickFillMessage == null -> TextMuted
                        quickFillFailed -> AccentCoral
                        else -> AccentEmerald
                    }
                )
            }

            AppCard {
                Text("기본 정보", style = MaterialTheme.typography.titleSmall)
                Field(name, { name = it; errors = errors - "name" }, "PC 이름", errors["name"], placeholder = "예: 거실 데스크탑")
                Field(mac, { mac = it; errors = errors - "macAddress" }, "MAC 주소", errors["macAddress"], placeholder = "AA:BB:CC:DD:EE:FF")
            }

            AppCard {
                Text("같은 Wi-Fi에서 연결", style = MaterialTheme.typography.titleSmall)
                Field(lanIp, { lanIp = it; errors = errors - "lanIp" }, "LAN IP", errors["lanIp"], placeholder = "예: 192.168.0.15", keyboardType = KeyboardType.Uri)
                Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                    Field(broadcastIp, { broadcastIp = it }, "브로드캐스트 IP", null, Modifier.weight(1.5f), keyboardType = KeyboardType.Uri)
                    Field(wolPort, { wolPort = it.filter(Char::isDigit); errors = errors - "wolPort" }, "WoL 포트", errors["wolPort"], Modifier.weight(1f), keyboardType = KeyboardType.Number)
                }
                Field(agentPort, { agentPort = it.filter(Char::isDigit); errors = errors - "agentPort" }, "PC 앱 포트", errors["agentPort"], keyboardType = KeyboardType.Number)
                Field(
                    value = authToken,
                    onValueChange = { authToken = it },
                    label = "인증 토큰",
                    error = null,
                    supporting = "잠금과 실시간 모니터에 필요합니다. PC 창의 '네트워크 · 보안'에서 확인할 수 있습니다.",
                    keyboardType = KeyboardType.Password,
                    visualTransformation = if (tokenVisible) VisualTransformation.None else PasswordVisualTransformation(),
                    trailing = {
                        IconButton(onClick = { tokenVisible = !tokenVisible }) {
                            Icon(
                                if (tokenVisible) Icons.Default.VisibilityOff else Icons.Default.Visibility,
                                contentDescription = if (tokenVisible) "인증 토큰 숨기기" else "인증 토큰 보기"
                            )
                        }
                    }
                )
            }

            AppCard {
                Text("집 밖에서 연결 (선택)", style = MaterialTheme.typography.titleSmall)
                Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                    Field(wanHost, { wanHost = it }, "공인 IP 또는 DDNS 주소", null, Modifier.weight(1.5f), keyboardType = KeyboardType.Uri)
                    Field(wanWolPort, { wanWolPort = it.filter(Char::isDigit); errors = errors - "wanWolPort" }, "외부 포트", errors["wanWolPort"], Modifier.weight(1f), keyboardType = KeyboardType.Number)
                }
                Field(relayUrl, { relayUrl = it; errors = errors - "relayUrl" - "lanIp" }, "Relay 주소", errors["relayUrl"], placeholder = "wss://relay.example.com", keyboardType = KeyboardType.Uri)
                Field(deviceId, { deviceId = it }, "기기 ID", null, supporting = "Relay 연결에 쓰입니다. QR 코드로 연동하면 자동으로 채워집니다.")
            }

            AppCard {
                Text("연결 방식", style = MaterialTheme.typography.titleSmall)
                ConnectionModeSelector(selected = mode, onSelect = { mode = it })
                Text(
                    "'자동'은 같은 Wi-Fi에서는 직접 연결하고, 밖에서는 Relay로 연결합니다.",
                    style = MaterialTheme.typography.bodySmall,
                    color = TextMuted
                )
            }

            Button(onClick = ::save, modifier = Modifier.fillMaxWidth().height(54.dp), shape = RoundedCornerShape(16.dp)) {
                Text(if (isEditing) "변경 내용 저장" else "PC 등록", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
            }
        }
    }
}

@Composable
private fun Field(
    value: String,
    onValueChange: (String) -> Unit,
    label: String,
    error: String?,
    modifier: Modifier = Modifier,
    placeholder: String? = null,
    supporting: String? = null,
    keyboardType: KeyboardType = KeyboardType.Text,
    visualTransformation: VisualTransformation = VisualTransformation.None,
    trailing: @Composable (() -> Unit)? = null
) {
    val message = error ?: supporting
    OutlinedTextField(
        value = value,
        onValueChange = onValueChange,
        label = { Text(label) },
        placeholder = placeholder?.let { { Text(it, color = TextMuted) } },
        isError = error != null,
        supportingText = message?.let { { Text(it) } },
        singleLine = true,
        keyboardOptions = KeyboardOptions(keyboardType = keyboardType),
        visualTransformation = visualTransformation,
        trailingIcon = trailing,
        shape = RoundedCornerShape(12.dp),
        modifier = modifier.fillMaxWidth()
    )
}
