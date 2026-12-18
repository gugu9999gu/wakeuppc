package com.wakeuppc.app

import com.wakeuppc.app.data.FilePcDeviceRepository
import com.wakeuppc.app.domain.ConnectionMode
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.domain.PcDeviceValidator
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.rules.TemporaryFolder

class PcDeviceValidatorAndCrudTest {
    @get:Rule
    val tempFolder = TemporaryFolder()

    @Test
    fun validator_rejectsMissingFieldsAndBadFormats() {
        val invalid = PcDevice(
            name = "",
            macAddress = "1234",
            lanIp = "",
            relayUrl = "ftp://bad",
            agentPort = 70000
        )
        val result = PcDeviceValidator.validate(invalid)
        assertFalse(result.isValid)
        assertTrue(result.errors.containsKey("name"))
        assertTrue(result.errors.containsKey("macAddress"))
        assertTrue(result.errors.containsKey("agentPort"))
        assertTrue(result.errors.containsKey("relayUrl"))
    }

    @Test
    fun fileRepository_supportsFullCrudAndPersistsAcrossReload() {
        val file = tempFolder.newFile("devices.json")
        file.delete()

        val repo = FilePcDeviceRepository(file)
        assertTrue(repo.devices.value.isEmpty())

        // Create
        val created = repo.create(
            PcDevice(
                deviceId = "pc-home",
                name = "거실 PC",
                macAddress = "aa-bb-cc-dd-ee-ff",
                lanIp = "192.168.0.20",
                broadcastIp = "192.168.0.255",
                authToken = "tok-1"
            )
        ).getOrThrow()

        assertEquals("AA:BB:CC:DD:EE:FF", created.macAddress)
        assertEquals(1, repo.devices.value.size)
        assertNotNull(repo.getById(created.id))

        // Update
        val updated = repo.update(
            created.copy(
                name = "안방 워크스테이션",
                relayUrl = "wss://relay.example.com",
                connectionMode = ConnectionMode.RELAY
            )
        ).getOrThrow()
        assertEquals("안방 워크스테이션", updated.name)
        assertEquals(ConnectionMode.RELAY, repo.getById(created.id)?.connectionMode)

        // Reload from disk verifies persistence
        val reloadedRepo = FilePcDeviceRepository(file)
        assertEquals(1, reloadedRepo.devices.value.size)
        assertEquals("안방 워크스테이션", reloadedRepo.devices.value.first().name)
        assertEquals("wss://relay.example.com", reloadedRepo.devices.value.first().relayUrl)

        // Delete
        assertTrue(reloadedRepo.delete(created.id))
        assertNull(reloadedRepo.getById(created.id))
        assertTrue(reloadedRepo.devices.value.isEmpty())
    }
}
