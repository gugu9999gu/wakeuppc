package com.wakeuppc.app.domain

object WolPacketFactory {
    const val MAGIC_PACKET_LENGTH = 102
    private const val HEADER_BYTES = 6
    private const val MAC_BYTES = 6
    private const val MAC_REPETITIONS = 16
    private val HEX_12_REGEX = Regex("^[0-9A-Fa-f]{12}$")

    fun parseMacBytes(rawMac: String?): ByteArray? {
        if (rawMac.isNullOrBlank()) {
            return null
        }

        val cleaned = rawMac.trim()
            .replace(":", "")
            .replace("-", "")
            .replace(".", "")

        if (!HEX_12_REGEX.matches(cleaned)) {
            return null
        }

        return ByteArray(MAC_BYTES) { idx ->
            cleaned.substring(idx * 2, idx * 2 + 2).toInt(16).toByte()
        }
    }

    fun normalizeMac(rawMac: String?): String? {
        val bytes = parseMacBytes(rawMac) ?: return null
        return bytes.joinToString(":") { "%02X".format(it.toInt() and 0xFF) }
    }

    fun buildMagicPacket(macAddress: String): ByteArray {
        val macBytes = parseMacBytes(macAddress)
            ?: throw IllegalArgumentException("유효하지 않은 MAC 주소입니다: $macAddress")

        val packet = ByteArray(MAGIC_PACKET_LENGTH)
        for (i in 0 until HEADER_BYTES) {
            packet[i] = 0xFF.toByte()
        }

        for (rep in 0 until MAC_REPETITIONS) {
            System.arraycopy(macBytes, 0, packet, HEADER_BYTES + rep * MAC_BYTES, MAC_BYTES)
        }

        return packet
    }
}
