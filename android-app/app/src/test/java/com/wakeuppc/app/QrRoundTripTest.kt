package com.wakeuppc.app

import com.google.zxing.common.BitMatrix
import com.google.zxing.qrcode.decoder.Decoder
import com.wakeuppc.app.data.PairingCodeParser
import com.wakeuppc.app.data.QrFrameDecoder
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

/**
 * Proof that the PC app's own QR encoder (QrCodeEncoder.cs) produces codes a real decoder reads.
 * qr-fixtures.txt is written by the .NET test suite from QrCodeEncoder output (and that suite fails
 * if the file drifts), so every matrix decoded here is exactly what the PC app draws.
 */
class QrRoundTripTest {
    private class Fixture(val text: String, val rows: List<String>)

    private fun loadFixtures(): List<Fixture> {
        val lines = javaClass.getResourceAsStream("/qr-fixtures.txt")!!
            .bufferedReader(Charsets.UTF_8).readLines()
        val fixtures = mutableListOf<Fixture>()
        var i = 0
        while (i < lines.size && lines[i].isNotEmpty()) {
            val size = lines[i + 1].toInt()
            fixtures += Fixture(lines[i], lines.subList(i + 2, i + 2 + size))
            i += 2 + size
        }
        return fixtures
    }

    @Test
    fun zxingDecoder_readsEveryGeneratedMatrixExactly() {
        val fixtures = loadFixtures()
        assertEquals(7, fixtures.size)
        assertEquals(listOf(49, 57, 21, 41, 45, 77, 77), fixtures.map { it.rows.size })

        for (fixture in fixtures) {
            val size = fixture.rows.size
            val bits = BitMatrix(size)
            fixture.rows.forEachIndexed { y, row ->
                assertEquals(size, row.length)
                row.forEachIndexed { x, c -> if (c == '1') bits.set(x, y) }
            }
            val result = Decoder().decode(bits)
            assertEquals(fixture.text, result.text)
        }

        // Error-correction levels survived too: only the last fixture needed the L fallback.
        assertEquals("M", decodeEcLevel(fixtures[0]))
        assertEquals("L", decodeEcLevel(fixtures[6]))
    }

    private fun decodeEcLevel(fixture: Fixture): String {
        val size = fixture.rows.size
        val bits = BitMatrix(size)
        fixture.rows.forEachIndexed { y, row -> row.forEachIndexed { x, c -> if (c == '1') bits.set(x, y) } }
        return Decoder().decode(bits).ecLevel
    }

    @Test
    fun cameraFramePath_detectsAndDecodesRenderedQr_thenParsesAllPairingFields() {
        val decoder = QrFrameDecoder()
        for (fixture in loadFixtures()) {
            // Render like a camera would see the PC screen: 5px modules, 4-module quiet zone, grey levels.
            val scale = 5
            val quiet = 4
            val size = fixture.rows.size
            val side = (size + quiet * 2) * scale
            val luminance = ByteArray(side * side) { 0xE6.toByte() }
            for (y in 0 until size) for (x in 0 until size) {
                if (fixture.rows[y][x] != '1') continue
                for (dy in 0 until scale) for (dx in 0 until scale) {
                    luminance[((y + quiet) * scale + dy) * side + (x + quiet) * scale + dx] = 0x1E
                }
            }
            assertEquals(fixture.text, decoder.decode(luminance, side, side))
        }

        val fixtures = loadFixtures()
        val lan = PairingCodeParser.parse(fixtures[0].text).getOrThrow()
        assertEquals("a1b2c3d4e5f6", lan.deviceId)
        assertEquals("OFFICE-PC", lan.name)
        assertEquals("AA:BB:CC:DD:EE:FF", lan.macAddress)
        assertEquals("192.168.0.15", lan.lanIp)
        assertEquals("192.168.0.255", lan.broadcastIp)
        assertEquals(48720, lan.agentPort)
        assertEquals("Zx9_Qw-7Lm2Np4Rs6Tu8Vy0AbCdEfGhI", lan.authToken)
        assertEquals("", lan.relayUrl)

        val relay = PairingCodeParser.parse(fixtures[1].text).getOrThrow()
        assertEquals("거실 PC&1", relay.name)
        assertEquals("wss://relay.example.com:8443/home?room=1", relay.relayUrl)
        assertEquals("Zx9_Qw-7Lm2Np4Rs6Tu8Vy0AbCdEfGhI", relay.authToken)
    }

    @Test
    fun pairingUri_rejectsForeignAndFutureCodes_andKeepsPlusSigns() {
        assertTrue(PairingCodeParser.parse("https://example.com/").isFailure)
        assertTrue(PairingCodeParser.parse("wakeuppc://pair?v=2&m=AABBCCDDEEFF").isFailure)
        assertTrue(PairingCodeParser.parse("wakeuppc://pair?v=1&h=PC").isFailure)
        assertTrue(decoderMiss())
        val parsed = PairingCodeParser.parse("wakeuppc://pair?v=1&m=AABBCCDDEEFF&i=10.0.0.2&t=a+b%20c").getOrThrow()
        assertEquals("a+b c", parsed.authToken)
        assertEquals("내 Windows PC", parsed.name)
        assertEquals(48720, parsed.agentPort)
    }

    private fun decoderMiss(): Boolean = QrFrameDecoder().decode(ByteArray(64 * 64) { 0x7F }, 64, 64) == null
}
