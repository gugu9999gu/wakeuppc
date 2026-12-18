package com.wakeuppc.app

import com.wakeuppc.app.domain.WolPacketFactory
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class WolPacketFactoryTest {
    @Test
    fun normalizeMac_handlesStandardFormats() {
        assertEquals("AA:BB:CC:DD:EE:FF", WolPacketFactory.normalizeMac("aa-bb-cc-dd-ee-ff"))
        assertEquals("AA:BB:CC:DD:EE:FF", WolPacketFactory.normalizeMac("aabbccddeeff"))
        assertEquals("01:23:45:67:89:AB", WolPacketFactory.normalizeMac("01:23:45:67:89:ab"))
        assertNull(WolPacketFactory.normalizeMac("invalid-mac"))
        assertNull(WolPacketFactory.normalizeMac("ZZ:BB:CC:DD:EE:FF"))
    }

    @Test
    fun buildMagicPacket_returnsExact102BytePayload() {
        val packet = WolPacketFactory.buildMagicPacket("12:34:56:78:9A:BC")
        assertEquals(102, packet.size)

        for (i in 0 until 6) {
            assertEquals(0xFF.toByte(), packet[i])
        }

        val expectedMac = byteArrayOf(0x12, 0x34, 0x56, 0x78, 0x9A.toByte(), 0xBC.toByte())
        for (rep in 0 until 16) {
            val slice = packet.copyOfRange(6 + rep * 6, 6 + (rep + 1) * 6)
            assertArrayEquals(expectedMac, slice)
        }
    }

    @Test(expected = IllegalArgumentException::class)
    fun buildMagicPacket_rejectsInvalidMac() {
        WolPacketFactory.buildMagicPacket("12:34:56")
    }
}
