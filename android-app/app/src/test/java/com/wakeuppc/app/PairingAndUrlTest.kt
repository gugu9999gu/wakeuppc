package com.wakeuppc.app

import com.wakeuppc.app.data.PairingCodeParser
import com.wakeuppc.app.network.AgentRealtimeClient
import com.wakeuppc.app.network.WolSender
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class PairingAndUrlTest {
    @Test
    fun pairingCodeParser_parsesAgentPairingJson() {
        val json = """
            {
              "deviceId": "dev-abc",
              "hostName": "OFFICE-PC",
              "macAddress": "11-22-33-44-55-66",
              "lanIp": "192.168.1.50",
              "broadcastIp": "192.168.1.255",
              "agentPort": 48720,
              "authToken": "secure-token-xyz",
              "relayUrl": "wss://relay.myhome.net"
            }
        """.trimIndent()

        val parsed = PairingCodeParser.parse(json).getOrThrow()
        assertEquals("dev-abc", parsed.deviceId)
        assertEquals("OFFICE-PC", parsed.name)
        assertEquals("11:22:33:44:55:66", parsed.macAddress)
        assertEquals("192.168.1.50", parsed.lanIp)
        assertEquals("secure-token-xyz", parsed.authToken)
        assertEquals("wss://relay.myhome.net", parsed.relayUrl)
    }

    @Test
    fun pairingCodeParser_rejectsInvalidJson() {
        assertTrue(PairingCodeParser.parse("{}").isFailure)
        assertTrue(PairingCodeParser.parse("").isFailure)
    }

    @Test
    fun relayUrlHelpers_normalizeSchemes() {
        assertEquals("wss://relay.example.com/ws/client", AgentRealtimeClient.buildRelayClientWsUrl("https://relay.example.com/"))
        assertEquals("ws://192.168.0.10:48722/ws/client", AgentRealtimeClient.buildRelayClientWsUrl("http://192.168.0.10:48722"))
        assertEquals("https://relay.example.com", WolSender.toHttpBaseUrl("wss://relay.example.com/"))
    }
}
