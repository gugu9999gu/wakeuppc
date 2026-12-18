package com.wakeuppc.app.data

import com.google.gson.Gson
import com.wakeuppc.app.domain.ConnectionMode
import com.wakeuppc.app.domain.PairingPayloadDto
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.domain.WolPacketFactory
import java.net.URLDecoder

/** Accepts the PC app's QR link (wakeuppc://pair?...) and the older JSON pairing code. */
object PairingCodeParser {
    private const val URI_PREFIX = "wakeuppc://pair?"
    private val gson = Gson()

    fun parse(rawInput: String): Result<PcDevice> {
        val trimmed = rawInput.trim()
        if (trimmed.isEmpty()) {
            return Result.failure(IllegalArgumentException("페어링 코드가 비어 있습니다."))
        }

        return runCatching {
            val payload = if (trimmed.startsWith(URI_PREFIX, ignoreCase = true)) {
                parseUri(trimmed.substring(URI_PREFIX.length))
            } else {
                runCatching { gson.fromJson(trimmed, PairingPayloadDto::class.java) }.getOrNull()
                    ?: throw IllegalArgumentException("WakeUpPC 페어링 코드가 아닙니다. PC 앱의 QR 코드나 페어링 코드를 사용해 주세요.")
            }

            val normalizedMac = WolPacketFactory.normalizeMac(payload.macAddress)
                ?: throw IllegalArgumentException("페어링 코드에 올바른 MAC 주소가 없습니다.")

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

    private fun parseUri(query: String): PairingPayloadDto {
        val params = query.split('&').mapNotNull { part ->
            val eq = part.indexOf('=')
            if (eq <= 0) null else part.substring(0, eq) to decodeComponent(part.substring(eq + 1))
        }.toMap()

        if (params["v"] != "1") {
            throw IllegalArgumentException("이 QR 코드는 앱을 최신 버전으로 업데이트한 뒤 사용할 수 있습니다.")
        }

        return PairingPayloadDto(
            deviceId = params["d"],
            hostName = params["h"],
            macAddress = params["m"],
            lanIp = params["i"],
            broadcastIp = params["b"],
            agentPort = params["p"]?.toIntOrNull(),
            authToken = params["t"],
            relayUrl = params["r"]
        )
    }

    // URLDecoder treats '+' as a space; the PC app percent-encodes everything, so a literal '+' must survive.
    private fun decodeComponent(value: String): String =
        URLDecoder.decode(value.replace("+", "%2B"), "UTF-8")
}
