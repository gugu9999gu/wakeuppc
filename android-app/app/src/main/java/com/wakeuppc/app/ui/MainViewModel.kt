package com.wakeuppc.app.ui

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.wakeuppc.app.data.FilePcDeviceRepository
import com.wakeuppc.app.data.PairingCodeParser
import com.wakeuppc.app.data.PcDeviceRepository
import com.wakeuppc.app.domain.ConnectionMode
import com.wakeuppc.app.domain.DiscoveryAnnouncementDto
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.domain.WolPacketFactory
import com.wakeuppc.app.network.AgentRealtimeClient
import com.wakeuppc.app.network.LanDiscoveryScanner
import com.wakeuppc.app.network.LiveMonitorState
import com.wakeuppc.app.network.WolSender
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import java.io.File

class MainViewModel(application: Application) : AndroidViewModel(application) {
    private val repository: PcDeviceRepository = FilePcDeviceRepository(
        File(application.filesDir, "pc_devices.json")
    )
    private val wolSender = WolSender()
    private val discoveryScanner = LanDiscoveryScanner()
    private val realtimeClient = AgentRealtimeClient(viewModelScope)

    val devices: StateFlow<List<PcDevice>> = repository.devices
    val liveMonitor: StateFlow<LiveMonitorState> = realtimeClient.state

    private val _selectedDeviceId = MutableStateFlow<String?>(null)
    val selectedDeviceId: StateFlow<String?> = _selectedDeviceId.asStateFlow()

    private val _discoveredDevices = MutableStateFlow<List<DiscoveryAnnouncementDto>>(emptyList())
    val discoveredDevices: StateFlow<List<DiscoveryAnnouncementDto>> = _discoveredDevices.asStateFlow()

    private val _isScanning = MutableStateFlow(false)
    val isScanning: StateFlow<Boolean> = _isScanning.asStateFlow()

    private val _isActionBusy = MutableStateFlow(false)
    val isActionBusy: StateFlow<Boolean> = _isActionBusy.asStateFlow()

    private val _bannerMessage = MutableStateFlow<String?>(null)
    val bannerMessage: StateFlow<String?> = _bannerMessage.asStateFlow()

    fun openMonitor(device: PcDevice) {
        _selectedDeviceId.value = device.id
        realtimeClient.startMonitoring(device)
    }

    fun closeMonitor() {
        realtimeClient.stopMonitoring()
        _selectedDeviceId.value = null
    }

    /**
     * Saves a PC. Registering a PC whose MAC is already saved (e.g. re-scanning the QR after the PC issued
     * a new token) refreshes that entry instead of adding a duplicate.
     */
    fun saveDevice(device: PcDevice, isEditing: Boolean): Result<PcDevice> {
        val mac = WolPacketFactory.normalizeMac(device.macAddress)
        val existing = if (isEditing) null else devices.value.firstOrNull { mac != null && it.macAddress == mac }
        val result = when {
            isEditing -> repository.update(device)
            existing != null -> repository.update(
                device.copy(
                    id = existing.id,
                    wanHost = device.wanHost.ifBlank { existing.wanHost },
                    wanWolPort = if (device.wanHost.isBlank()) existing.wanWolPort else device.wanWolPort,
                    relayUrl = device.relayUrl.ifBlank { existing.relayUrl }
                )
            )
            else -> repository.create(device)
        }
        result.fold(
            onSuccess = { saved ->
                _bannerMessage.value = when {
                    isEditing -> "'${saved.name}' 정보를 저장했습니다."
                    existing != null -> "이미 등록된 '${saved.name}'의 연동 정보를 새로 고쳤습니다."
                    else -> "'${saved.name}' PC를 등록했습니다."
                }
                if (_selectedDeviceId.value == saved.id) {
                    realtimeClient.startMonitoring(saved)
                }
            },
            onFailure = { _bannerMessage.value = it.message ?: "저장하지 못했습니다. 다시 시도해 주세요." }
        )
        return result
    }

    fun deleteDevice(device: PcDevice) {
        if (_selectedDeviceId.value == device.id) {
            closeMonitor()
        }
        if (repository.delete(device.id)) {
            _bannerMessage.value = "'${device.name}' PC를 삭제했습니다."
        }
    }

    fun parsePairingCode(rawCode: String): Result<PcDevice> = PairingCodeParser.parse(rawCode)

    fun scanLan() {
        if (_isScanning.value) return
        viewModelScope.launch {
            _isScanning.value = true
            val found = discoveryScanner.scan()
            _discoveredDevices.value = found
            _isScanning.value = false
            _bannerMessage.value = if (found.isEmpty()) {
                "같은 Wi-Fi에서 WakeUpPC가 실행 중인 PC를 찾지 못했습니다."
            } else {
                "같은 Wi-Fi에서 PC ${found.size}대를 찾았습니다."
            }
        }
    }

    fun wakeDevice(device: PcDevice, preferRelayWol: Boolean = false) {
        viewModelScope.launch {
            _isActionBusy.value = true
            val res = wolSender.wakePc(device, preferRelayWol)
            _isActionBusy.value = false
            _bannerMessage.value = res.message
        }
    }

    fun lockCurrentPc() {
        viewModelScope.launch {
            _isActionBusy.value = true
            val res = realtimeClient.sendLockWorkstation()
            _isActionBusy.value = false
            _bannerMessage.value = res.fold(
                onSuccess = { it.message.ifBlank { "PC 화면을 잠갔습니다." } },
                onFailure = { "PC를 잠그지 못했습니다. ${it.message ?: "연결 상태를 확인해 주세요."}" }
            )
        }
    }

    fun updateConnectionMode(device: PcDevice, mode: ConnectionMode) {
        if (device.connectionMode == mode) return
        saveDevice(device.copy(connectionMode = mode), isEditing = true)
    }

    fun clearBanner() {
        _bannerMessage.value = null
    }

    override fun onCleared() {
        realtimeClient.stopMonitoring()
        super.onCleared()
    }
}
