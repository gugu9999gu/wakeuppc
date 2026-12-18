package com.wakeuppc.app.domain

import java.util.UUID

enum class ConnectionMode {
    AUTO,
    LAN_DIRECT,
    RELAY
}

data class PcDevice(
    val id: String = UUID.randomUUID().toString(),
    val deviceId: String = "",
    val name: String = "",
    val macAddress: String = "",
    val lanIp: String = "",
    val broadcastIp: String = "255.255.255.255",
    val agentPort: Int = 48720,
    val wolPort: Int = 9,
    val wanHost: String = "",
    val wanWolPort: Int = 9,
    val relayUrl: String = "",
    val authToken: String = "",
    val connectionMode: ConnectionMode = ConnectionMode.AUTO
)
