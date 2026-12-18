package com.wakeuppc.app.domain

enum class LiveConnectionState {
    DISCONNECTED,
    CONNECTING,
    CONNECTED_LAN,
    CONNECTED_RELAY,
    AGENT_OFFLINE,
    AUTH_ERROR,
    ERROR
}

data class HardwareMetricsDto(
    val cpuUsagePercent: Double = 0.0,
    val memoryUsedMb: Long = 0L,
    val memoryTotalMb: Long = 0L,
    val memoryUsagePercent: Double = 0.0,
    val sampledAtUtc: String? = null
)

data class ActivitySnapshotDto(
    val deviceId: String = "",
    val hostName: String = "",
    val timestampUtc: String = "",
    val isLocked: Boolean = false,
    val isIdle: Boolean = false,
    val idleSeconds: Long = 0L,
    val mouseMoving: Boolean = false,
    val mouseClicking: Boolean = false,
    val mouseScrolling: Boolean = false,
    val keyboardTyping: Boolean = false,
    val mouseMoveRatePerSec: Int = 0,
    val mouseClickRatePerSec: Int = 0,
    val mouseWheelRatePerSec: Int = 0,
    val keyboardRatePerSec: Int = 0,
    val lastMouseActivityUtc: String? = null,
    val lastKeyboardActivityUtc: String? = null,
    val summaryStatus: String = "idle",
    val hardwareMonitoringEnabled: Boolean = true,
    val hardware: HardwareMetricsDto? = null,
    val uptimeSeconds: Long = 0L
)

data class RemoteCommandRequestDto(
    val commandId: String,
    val action: String,
    val requestedAtUtc: String
)

data class RemoteCommandResponseDto(
    val commandId: String = "",
    val action: String = "",
    val success: Boolean = false,
    val message: String = "",
    val isLocked: Boolean = false,
    val executedAtUtc: String = ""
)

data class RelayEnvelopeDto(
    val type: String = "",
    val deviceId: String? = null,
    val authToken: String? = null,
    val agentOnline: Boolean? = null,
    val errorMessage: String? = null,
    val snapshot: ActivitySnapshotDto? = null,
    val command: RemoteCommandRequestDto? = null,
    val commandResult: RemoteCommandResponseDto? = null
)

data class DiscoveryAnnouncementDto(
    val deviceId: String = "",
    val hostName: String = "",
    val macAddress: String = "",
    val lanIp: String = "",
    val broadcastIp: String = "255.255.255.255",
    val agentPort: Int = 48720,
    val protocolVersion: Int = 1
)

data class PairingPayloadDto(
    val deviceId: String? = null,
    val hostName: String? = null,
    val macAddress: String? = null,
    val lanIp: String? = null,
    val broadcastIp: String? = null,
    val agentPort: Int? = null,
    val authToken: String? = null,
    val relayUrl: String? = null
)
