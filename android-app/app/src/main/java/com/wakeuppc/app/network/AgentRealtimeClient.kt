package com.wakeuppc.app.network

import com.google.gson.Gson
import com.wakeuppc.app.domain.ActivitySnapshotDto
import com.wakeuppc.app.domain.ConnectionMode
import com.wakeuppc.app.domain.LiveConnectionState
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.domain.RelayEnvelopeDto
import com.wakeuppc.app.domain.RemoteCommandRequestDto
import com.wakeuppc.app.domain.RemoteCommandResponseDto
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeoutOrNull
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import java.time.Instant
import java.util.UUID
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.TimeUnit

data class LiveMonitorState(
    val connectionState: LiveConnectionState = LiveConnectionState.DISCONNECTED,
    val statusDetail: String = "연결 대기 중",
    val snapshot: ActivitySnapshotDto? = null,
    val activeTransportLabel: String = "-"
)

class AgentRealtimeClient(
    private val scope: CoroutineScope,
    private val gson: Gson = Gson()
) {
    private val httpClient = OkHttpClient.Builder()
        .connectTimeout(4, TimeUnit.SECONDS)
        .readTimeout(0, TimeUnit.MILLISECONDS)
        .pingInterval(20, TimeUnit.SECONDS)
        .build()

    private val _state = MutableStateFlow(LiveMonitorState())
    val state: StateFlow<LiveMonitorState> = _state.asStateFlow()

    private val pendingCommands = ConcurrentHashMap<String, CompletableDeferred<RemoteCommandResponseDto>>()
    private var monitorJob: Job? = null
    @Volatile
    private var currentSocket: WebSocket? = null
    @Volatile
    private var activeDevice: PcDevice? = null

    fun startMonitoring(device: PcDevice) {
        stopMonitoring()
        activeDevice = device
        monitorJob = scope.launch(Dispatchers.IO) {
            runReconnectLoop(device)
        }
    }

    fun stopMonitoring() {
        monitorJob?.cancel()
        monitorJob = null
        currentSocket?.close(1000, "stopped")
        currentSocket = null
        activeDevice = null
        pendingCommands.values.forEach { it.cancel() }
        pendingCommands.clear()
        _state.value = LiveMonitorState()
    }

    suspend fun sendLockWorkstation(): Result<RemoteCommandResponseDto> {
        val device = activeDevice ?: return Result.failure(IllegalStateException("선택된 PC가 없습니다."))
        if (device.authToken.isBlank()) {
            return Result.failure(IllegalStateException("인증 토큰이 없습니다. PC 창의 QR 코드를 스캔해 연동해 주세요."))
        }

        val commandId = UUID.randomUUID().toString().take(8)
        val cmdReq = RemoteCommandRequestDto(
            commandId = commandId,
            action = "lock",
            requestedAtUtc = Instant.now().toString()
        )

        val ws = currentSocket
        if (ws != null) {
            val deferred = CompletableDeferred<RemoteCommandResponseDto>()
            pendingCommands[commandId] = deferred
            val envelope = RelayEnvelopeDto(
                type = "command",
                deviceId = device.deviceId.ifBlank { null },
                command = cmdReq
            )
            val sent = ws.send(gson.toJson(envelope))
            if (sent) {
                val reply = withTimeoutOrNull(5000) { deferred.await() }
                pendingCommands.remove(commandId)
                if (reply != null) {
                    return if (reply.success) {
                        Result.success(reply)
                    } else {
                        Result.failure(IllegalStateException(reply.message.ifBlank { "원격 잠금 실패" }))
                    }
                }
            } else {
                pendingCommands.remove(commandId)
            }
        }

        // Direct LAN HTTP fallback when WebSocket is reconnecting.
        if (device.lanIp.isNotBlank() && device.connectionMode != ConnectionMode.RELAY) {
            return sendLockOverLanHttp(device, cmdReq)
        }

        return Result.failure(IllegalStateException("PC에 연결되어 있지 않습니다."))
    }

    private suspend fun sendLockOverLanHttp(
        device: PcDevice,
        cmdReq: RemoteCommandRequestDto
    ): Result<RemoteCommandResponseDto> = withContext(Dispatchers.IO) {
        val url = "http://${device.lanIp}:${device.agentPort}/api/commands/lock"
        val body = gson.toJson(cmdReq).toRequestBody("application/json; charset=utf-8".toMediaType())
        val req = Request.Builder()
            .url(url)
            .header("Authorization", "Bearer ${device.authToken}")
            .post(body)
            .build()

        runCatching {
            val shortClient = httpClient.newBuilder().readTimeout(5, TimeUnit.SECONDS).build()
            shortClient.newCall(req).execute().use { res ->
                if (res.code == 401) {
                    throw IllegalStateException("인증 토큰이 맞지 않습니다. PC 창의 QR 코드를 다시 스캔해 주세요.")
                }
                if (!res.isSuccessful) {
                    throw IllegalStateException("PC가 잠금 요청을 처리하지 못했습니다 (오류 ${res.code}).")
                }
                val text = res.body?.string().orEmpty()
                gson.fromJson(text, RemoteCommandResponseDto::class.java)
                    ?: RemoteCommandResponseDto(cmdReq.commandId, "lock", true, "PC 화면을 잠갔습니다.", true, "")
            }
        }
    }

    private suspend fun runReconnectLoop(device: PcDevice) {
        var attempt = 0
        while (scope.isActive) {
            val useRelay = chooseRelayTransport(device, attempt)
            val closedSignal = CompletableDeferred<Unit>()

            if (useRelay) {
                connectRelayWebSocket(device, closedSignal)
            } else if (device.lanIp.isNotBlank()) {
                connectLanWebSocket(device, closedSignal)
            } else {
                _state.value = _state.value.copy(
                    connectionState = LiveConnectionState.ERROR,
                    statusDetail = "LAN IP 또는 Relay 주소를 입력해 주세요."
                )
                return
            }

            closedSignal.await()
            currentSocket = null
            attempt++
            val backoffMs = minOf(2000L * attempt, 8000L)
            delay(backoffMs)
        }
    }

    private fun chooseRelayTransport(device: PcDevice, attempt: Int): Boolean {
        return when (device.connectionMode) {
            ConnectionMode.LAN_DIRECT -> false
            ConnectionMode.RELAY -> device.relayUrl.isNotBlank()
            ConnectionMode.AUTO -> {
                if (device.lanIp.isBlank()) return device.relayUrl.isNotBlank()
                if (device.relayUrl.isBlank()) return false
                // Alternate LAN -> Relay -> LAN when LAN fails in AUTO mode
                attempt % 2 == 1
            }
        }
    }

    private fun connectLanWebSocket(device: PcDevice, closedSignal: CompletableDeferred<Unit>) {
        val wsUrl = "ws://${device.lanIp}:${device.agentPort}/ws/activity"
        _state.value = _state.value.copy(
            connectionState = LiveConnectionState.CONNECTING,
            statusDetail = "같은 Wi-Fi로 연결하는 중...",
            activeTransportLabel = "LAN"
        )

        val reqBuilder = Request.Builder().url(wsUrl)
        if (device.authToken.isNotBlank()) {
            reqBuilder.header("Authorization", "Bearer ${device.authToken}")
        }

        currentSocket = httpClient.newWebSocket(reqBuilder.build(), object : WebSocketListener() {
            override fun onOpen(webSocket: WebSocket, response: Response) {
                _state.value = _state.value.copy(
                    connectionState = LiveConnectionState.CONNECTED_LAN,
                    statusDetail = "같은 Wi-Fi로 연결됨",
                    activeTransportLabel = "LAN"
                )
            }

            override fun onMessage(webSocket: WebSocket, text: String) {
                handleIncomingEnvelope(text, viaRelay = false)
            }

            override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) {
                val isAuth = response?.code == 401
                _state.value = _state.value.copy(
                    connectionState = if (isAuth) LiveConnectionState.AUTH_ERROR else LiveConnectionState.AGENT_OFFLINE,
                    statusDetail = if (isAuth) "인증 토큰 확인 필요" else "PC가 응답하지 않습니다"
                )
                closedSignal.complete(Unit)
            }

            override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
                if (_state.value.connectionState != LiveConnectionState.AUTH_ERROR) {
                    _state.value = _state.value.copy(
                        connectionState = LiveConnectionState.DISCONNECTED,
                        statusDetail = "연결이 끊겨 다시 연결하는 중..."
                    )
                }
                closedSignal.complete(Unit)
            }
        })
    }

    private fun connectRelayWebSocket(device: PcDevice, closedSignal: CompletableDeferred<Unit>) {
        val wsUrl = buildRelayClientWsUrl(device.relayUrl)
        _state.value = _state.value.copy(
            connectionState = LiveConnectionState.CONNECTING,
            statusDetail = "Relay로 연결하는 중...",
            activeTransportLabel = "Relay"
        )

        val request = Request.Builder().url(wsUrl).build()
        currentSocket = httpClient.newWebSocket(request, object : WebSocketListener() {
            override fun onOpen(webSocket: WebSocket, response: Response) {
                val sub = RelayEnvelopeDto(
                    type = "subscribe_client",
                    deviceId = device.deviceId,
                    authToken = device.authToken
                )
                webSocket.send(gson.toJson(sub))
            }

            override fun onMessage(webSocket: WebSocket, text: String) {
                handleIncomingEnvelope(text, viaRelay = true)
            }

            override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) {
                _state.value = _state.value.copy(
                    connectionState = LiveConnectionState.ERROR,
                    statusDetail = "Relay 서버에 연결하지 못했습니다"
                )
                closedSignal.complete(Unit)
            }

            override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
                closedSignal.complete(Unit)
            }
        })
    }

    private fun handleIncomingEnvelope(text: String, viaRelay: Boolean) {
        val env = runCatching { gson.fromJson(text, RelayEnvelopeDto::class.java) }.getOrNull() ?: return
        when (env.type) {
            "subscribed" -> {
                val online = env.agentOnline == true
                _state.value = _state.value.copy(
                    connectionState = if (online) LiveConnectionState.CONNECTED_RELAY else LiveConnectionState.AGENT_OFFLINE,
                    statusDetail = if (online) "Relay로 연결됨" else "Relay 연결됨 · PC 응답 없음",
                    activeTransportLabel = "Relay"
                )
            }

            "agent_presence" -> {
                val online = env.agentOnline == true
                _state.value = _state.value.copy(
                    connectionState = if (online) LiveConnectionState.CONNECTED_RELAY else LiveConnectionState.AGENT_OFFLINE,
                    statusDetail = if (online) "Relay로 연결됨" else "PC 연결이 끊어졌습니다"
                )
            }

            "snapshot" -> {
                val snap = env.snapshot ?: return
                _state.value = _state.value.copy(
                    connectionState = if (viaRelay) LiveConnectionState.CONNECTED_RELAY else LiveConnectionState.CONNECTED_LAN,
                    statusDetail = if (viaRelay) "Relay로 실시간 수신 중" else "같은 Wi-Fi로 실시간 수신 중",
                    snapshot = snap
                )
            }

            "command_result" -> {
                val result = env.commandResult ?: return
                pendingCommands.remove(result.commandId)?.complete(result)
            }

            "error" -> {
                val msg = env.errorMessage ?: "서버 오류"
                val isAuth = msg.contains("인증") || msg.contains("토큰")
                _state.value = _state.value.copy(
                    connectionState = if (isAuth) LiveConnectionState.AUTH_ERROR else LiveConnectionState.ERROR,
                    statusDetail = msg
                )
            }
        }
    }

    companion object {
        fun buildRelayClientWsUrl(rawUrl: String): String {
            var trimmed = rawUrl.trim().trimEnd('/')
            trimmed = when {
                trimmed.startsWith("https://", ignoreCase = true) -> "wss://" + trimmed.drop(8)
                trimmed.startsWith("http://", ignoreCase = true) -> "ws://" + trimmed.drop(7)
                trimmed.startsWith("ws://", ignoreCase = true) || trimmed.startsWith("wss://", ignoreCase = true) -> trimmed
                else -> "wss://$trimmed"
            }
            if (!trimmed.endsWith("/ws/client", ignoreCase = true)) {
                trimmed += "/ws/client"
            }
            return trimmed
        }
    }
}
