package com.wakeuppc.app.network

import com.google.gson.Gson
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.domain.WolPacketFactory
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.withContext
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.NetworkInterface
import java.util.concurrent.TimeUnit

data class WolDispatchResult(
    val success: Boolean,
    val message: String,
    val targets: List<String> = emptyList()
)

class WolSender(
    private val httpClient: OkHttpClient = OkHttpClient.Builder()
        .connectTimeout(4, TimeUnit.SECONDS)
        .readTimeout(5, TimeUnit.SECONDS)
        .build(),
    private val gson: Gson = Gson()
) {
    suspend fun wakePc(device: PcDevice, preferRelayWol: Boolean = false): WolDispatchResult =
        withContext(Dispatchers.IO) {
            val packetBytes = runCatching { WolPacketFactory.buildMagicPacket(device.macAddress) }
                .getOrElse { return@withContext WolDispatchResult(false, it.message ?: "MAC 주소 오류") }

            if (preferRelayWol && device.relayUrl.isNotBlank()) {
                return@withContext sendViaRelayBridge(device)
            }

            val sentTargets = mutableListOf<String>()
            val errors = mutableListOf<String>()

            // 1. Direct LAN UDP broadcast targets (subnet + global + active interface broadcast)
            val lanTargets = linkedSetOf<String>()
            if (device.broadcastIp.isNotBlank()) {
                lanTargets.add(device.broadcastIp.trim())
            }
            lanTargets.add("255.255.255.255")
            lanTargets.addAll(discoverActiveInterfaceBroadcasts())

            for (host in lanTargets) {
                runCatching {
                    sendUdpBurst(host, device.wolPort, packetBytes)
                    sentTargets.add("LAN $host:${device.wolPort}")
                }.onFailure { errors.add("$host: ${it.message}") }
            }

            // 2. Direct WAN DDNS / Public IP UDP target (if configured for router port forwarding)
            if (device.wanHost.isNotBlank()) {
                runCatching {
                    sendUdpBurst(device.wanHost.trim(), device.wanWolPort, packetBytes)
                    sentTargets.add("WAN ${device.wanHost.trim()}:${device.wanWolPort}")
                }.onFailure { errors.add("WAN ${device.wanHost}: ${it.message}") }
            }

            // 3. Optional Relay LAN-bridge fallback if nothing else succeeded
            if (sentTargets.isEmpty() && device.relayUrl.isNotBlank()) {
                return@withContext sendViaRelayBridge(device)
            }

            if (sentTargets.isNotEmpty()) {
                WolDispatchResult(
                    success = true,
                    message = "PC 켜기 신호를 보냈습니다. 부팅까지 잠시 기다려 주세요.",
                    targets = sentTargets
                )
            } else {
                WolDispatchResult(
                    success = false,
                    message = "PC 켜기 신호를 보내지 못했습니다. Wi-Fi 연결과 PC 주소를 확인해 주세요."
                )
            }
        }

    private suspend fun sendUdpBurst(host: String, port: Int, payload: ByteArray) {
        val address = InetAddress.getByName(host)
        DatagramSocket().use { socket ->
            socket.broadcast = true
            repeat(3) { attempt ->
                val datagram = DatagramPacket(payload, payload.size, address, port)
                socket.send(datagram)
                if (attempt < 2) {
                    delay(80)
                }
            }
        }
    }

    private fun sendViaRelayBridge(device: PcDevice): WolDispatchResult {
        val baseHttp = toHttpBaseUrl(device.relayUrl)
        val bodyMap = mapOf(
            "deviceId" to device.deviceId,
            "macAddress" to device.macAddress,
            "broadcastIp" to device.broadcastIp,
            "port" to device.wolPort
        )
        val jsonBody = gson.toJson(bodyMap).toRequestBody("application/json; charset=utf-8".toMediaType())

        val reqBuilder = Request.Builder()
            .url("$baseHttp/api/wol")
            .post(jsonBody)
        if (device.authToken.isNotBlank()) {
            reqBuilder.header("Authorization", "Bearer ${device.authToken}")
        }

        return runCatching {
            httpClient.newCall(reqBuilder.build()).execute().use { res ->
                when (res.code) {
                    200 -> WolDispatchResult(true, "Relay로 PC 켜기 신호를 보냈습니다. 부팅까지 잠시 기다려 주세요.", listOf("Relay $baseHttp"))
                    401 -> WolDispatchResult(false, "인증 토큰이 맞지 않아 Relay로 켤 수 없습니다.")
                    403 -> WolDispatchResult(false, "Relay 서버에서 PC 켜기 기능이 꺼져 있습니다.")
                    else -> WolDispatchResult(false, "Relay로 PC를 켜지 못했습니다 (오류 ${res.code}).")
                }
            }
        }.getOrElse {
            WolDispatchResult(false, "Relay 서버에 연결하지 못했습니다. Relay 주소와 인터넷 연결을 확인해 주세요.")
        }
    }

    private fun discoverActiveInterfaceBroadcasts(): List<String> {
        val result = mutableListOf<String>()
        runCatching {
            val interfaces = NetworkInterface.getNetworkInterfaces() ?: return@runCatching
            for (nic in interfaces.toList()) {
                if (!nic.isUp || nic.isLoopback) continue
                for (ifAddr in nic.interfaceAddresses) {
                    val bcast = ifAddr.broadcast?.hostAddress
                    if (!bcast.isNullOrBlank() && !bcast.contains(':')) {
                        result.add(bcast)
                    }
                }
            }
        }
        return result
    }

    companion object {
        fun toHttpBaseUrl(rawUrl: String): String {
            val trimmed = rawUrl.trim().trimEnd('/')
            return when {
                trimmed.startsWith("wss://", ignoreCase = true) -> "https://" + trimmed.drop(6)
                trimmed.startsWith("ws://", ignoreCase = true) -> "http://" + trimmed.drop(5)
                trimmed.startsWith("https://", ignoreCase = true) || trimmed.startsWith("http://", ignoreCase = true) -> trimmed
                else -> "https://$trimmed"
            }
        }
    }
}
