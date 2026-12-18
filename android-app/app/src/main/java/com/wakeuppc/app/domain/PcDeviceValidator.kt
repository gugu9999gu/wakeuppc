package com.wakeuppc.app.domain

data class PcDeviceValidationResult(
    val isValid: Boolean,
    val errors: Map<String, String> = emptyMap()
)

object PcDeviceValidator {
    fun validate(device: PcDevice): PcDeviceValidationResult {
        val errors = linkedMapOf<String, String>()

        if (device.name.trim().isEmpty()) {
            errors["name"] = "PC 이름을 입력해 주세요."
        }

        if (WolPacketFactory.parseMacBytes(device.macAddress) == null) {
            errors["macAddress"] = "MAC 주소 형식(예: AA:BB:CC:DD:EE:FF)이 올바르지 않습니다."
        }

        val hasLan = device.lanIp.trim().isNotEmpty()
        val hasRelay = device.relayUrl.trim().isNotEmpty()
        if (!hasLan && !hasRelay) {
            errors["lanIp"] = "LAN IP 또는 외부 Relay URL 중 최소 하나는 입력해야 합니다."
        }

        if (device.agentPort !in 1..65535) {
            errors["agentPort"] = "에이전트 포트는 1~65535 범위여야 합니다."
        }

        if (device.wolPort !in 1..65535) {
            errors["wolPort"] = "WoL 포트는 1~65535 범위여야 합니다."
        }

        if (device.wanHost.isNotBlank() && device.wanWolPort !in 1..65535) {
            errors["wanWolPort"] = "외부 WoL 포트는 1~65535 범위여야 합니다."
        }

        if (hasRelay) {
            val lower = device.relayUrl.trim().lowercase()
            val validScheme = lower.startsWith("ws://") ||
                lower.startsWith("wss://") ||
                lower.startsWith("http://") ||
                lower.startsWith("https://")
            if (!validScheme) {
                errors["relayUrl"] = "Relay URL은 wss://, ws://, https:// 또는 http://로 시작해야 합니다."
            }
        }

        return PcDeviceValidationResult(isValid = errors.isEmpty(), errors = errors)
    }

    fun normalize(device: PcDevice): PcDevice {
        val normalizedMac = WolPacketFactory.normalizeMac(device.macAddress) ?: device.macAddress.trim()
        return device.copy(
            deviceId = device.deviceId.trim(),
            name = device.name.trim(),
            macAddress = normalizedMac,
            lanIp = device.lanIp.trim(),
            broadcastIp = device.broadcastIp.trim().ifEmpty { "255.255.255.255" },
            wanHost = device.wanHost.trim(),
            relayUrl = device.relayUrl.trim(),
            authToken = device.authToken.trim()
        )
    }
}
