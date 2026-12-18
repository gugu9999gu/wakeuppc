package com.wakeuppc.app.data

import com.google.gson.Gson
import com.wakeuppc.app.domain.ConnectionMode
import com.wakeuppc.app.domain.PairingPayloadDto
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.domain.WolPacketFactory

object PairingCodeParser {
    private val gson = Gson()

    fun parse(rawInput: String): Result<PcDevice> {
        val trimmed = rawInput.trim()
        if (trimmed.isEmpty()) {
            return Result.failure(IllegalArgumentException("페어링 JSON 코드가 비어 있습니다."))
        }

        return runCatching {
            val payload = gson.fromJson(trimmed, PairingPayloadDto::class.java)
                ?: throw IllegalArgumentException("JSON 형식을 해석할 수 없습니다.")

            val normalizedMac = WolPacketFactory.normalizeMac(payload.macAddress)
                ?: throw IllegalArgumentException("페어링 코드에 유효한 MAC 주소가 없습니다.")

            PcDevice(
                deviceId = payload.deviceId?.trim().orEmpty(),
                name = payload.hostName?.trim()?.ifEmpty { "내 Windows PC" } ?: "내 Windows PC",
                macAddress = normalizedMac,
                lanIp = payload.lanIp?.trim().orEmpty(),
                broadcastIp = payload.broadcastIp?.trim()?.ifEmpty { "255.255.255.255" } ?: "255.255.255.255",
                agentPort = payload.agentPort?.takeIf { it in 1..65535 } ?: 48720,
                authToken = payload.authToken?.trim().orEmpty(),
                relayUrl = payload.relayUrl?.trim().orEmpty(),
                connectionMode = ConnectionMode.AUTO
            )
        }
    }
}
