package com.wakeuppc.app.network

import com.google.gson.Gson
import com.wakeuppc.app.domain.DiscoveryAnnouncementDto
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.NetworkInterface
import java.net.SocketTimeoutException

class LanDiscoveryScanner(
    private val discoveryPort: Int = 48721,
    private val gson: Gson = Gson()
) {
    suspend fun scan(timeoutMs: Int = 1600): List<DiscoveryAnnouncementDto> =
        withContext(Dispatchers.IO) {
            val found = linkedMapOf<String, DiscoveryAnnouncementDto>()
            val probeBytes = "WAKEUPPC_DISCOVER_V1".toByteArray(Charsets.UTF_8)

            runCatching {
                DatagramSocket().use { socket ->
                    socket.broadcast = true
                    socket.soTimeout = 350

                    val targets = linkedSetOf("255.255.255.255")
                    runCatching {
                        val nics = NetworkInterface.getNetworkInterfaces()
                        if (nics != null) {
                            for (nic in nics.toList()) {
                                if (!nic.isUp || nic.isLoopback) continue
                                for (addr in nic.interfaceAddresses) {
                                    val bcast = addr.broadcast?.hostAddress
                                    if (!bcast.isNullOrBlank() && !bcast.contains(':')) {
                                        targets.add(bcast)
                                    }
                                }
                            }
                        }
                    }

                    for (host in targets) {
                        runCatching {
                            val packet = DatagramPacket(
                                probeBytes,
                                probeBytes.size,
                                InetAddress.getByName(host),
                                discoveryPort
                            )
                            socket.send(packet)
                        }
                    }

                    val deadline = System.currentTimeMillis() + timeoutMs
                    val buffer = ByteArray(2048)

                    while (System.currentTimeMillis() < deadline) {
                        val responsePacket = DatagramPacket(buffer, buffer.size)
                        try {
                            socket.receive(responsePacket)
                            val json = String(responsePacket.data, 0, responsePacket.length, Charsets.UTF_8)
                            val parsed = gson.fromJson(json, DiscoveryAnnouncementDto::class.java)
                            if (parsed != null && parsed.macAddress.isNotBlank()) {
                                val key = parsed.deviceId.ifBlank { parsed.macAddress }
                                found[key] = parsed
                            }
                        } catch (_: SocketTimeoutException) {
                            // Continue until overall scan deadline expires.
                        }
                    }
                }
            }

            found.values.toList()
        }
}
