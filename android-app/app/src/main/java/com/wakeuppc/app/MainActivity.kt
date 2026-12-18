package com.wakeuppc.app

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.viewModels
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.ui.MainViewModel
import com.wakeuppc.app.ui.PcEditorDialog
import com.wakeuppc.app.ui.PcListScreen
import com.wakeuppc.app.ui.PcMonitorScreen
import com.wakeuppc.app.ui.theme.WakeUpPcTheme

class MainActivity : ComponentActivity() {
    private val viewModel: MainViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContent {
            WakeUpPcTheme {
                val devices by viewModel.devices.collectAsState()
                val selectedId by viewModel.selectedDeviceId.collectAsState()
                val monitor by viewModel.liveMonitor.collectAsState()
                val discovered by viewModel.discoveredDevices.collectAsState()
                val isScanning by viewModel.isScanning.collectAsState()
                val isBusy by viewModel.isActionBusy.collectAsState()
                val banner by viewModel.bannerMessage.collectAsState()

                var editorTarget by remember { mutableStateOf<Pair<PcDevice, Boolean>?>(null) }
                val selectedDevice = devices.firstOrNull { it.id == selectedId }

                if (selectedDevice == null) {
                    PcListScreen(
                        devices = devices,
                        discovered = discovered,
                        isScanning = isScanning,
                        isActionBusy = isBusy,
                        bannerMessage = banner,
                        onDismissBanner = viewModel::clearBanner,
                        onScanLan = viewModel::scanLan,
                        onAddClick = { editorTarget = PcDevice() to false },
                        onAddFromDiscovery = { item ->
                            editorTarget = PcDevice(
                                deviceId = item.deviceId,
                                name = item.hostName,
                                macAddress = item.macAddress,
                                lanIp = item.lanIp,
                                broadcastIp = item.broadcastIp,
                                agentPort = item.agentPort
                            ) to false
                        },
                        onEditClick = { editorTarget = it to true },
                        onDeleteConfirm = viewModel::deleteDevice,
                        onWakeClick = { viewModel.wakeDevice(it) },
                        onOpenMonitor = viewModel::openMonitor
                    )
                } else {
                    PcMonitorScreen(
                        device = selectedDevice,
                        monitor = monitor,
                        isActionBusy = isBusy,
                        bannerMessage = banner,
                        onDismissBanner = viewModel::clearBanner,
                        onBack = viewModel::closeMonitor,
                        onEdit = { editorTarget = selectedDevice to true },
                        onWakeLanOrWan = { viewModel.wakeDevice(selectedDevice, preferRelayWol = false) },
                        onWakeViaRelay = { viewModel.wakeDevice(selectedDevice, preferRelayWol = true) },
                        onLockPcConfirmed = viewModel::lockCurrentPc,
                        onChangeMode = { mode -> viewModel.updateConnectionMode(selectedDevice, mode) }
                    )
                }

                editorTarget?.let { (draft, isEditing) ->
                    PcEditorDialog(
                        initialDevice = draft,
                        isEditing = isEditing,
                        onParsePairingJson = viewModel::parsePairingJson,
                        onDismiss = { editorTarget = null },
                        onSave = { updated ->
                            val result = viewModel.saveDevice(updated, isEditing)
                            if (result.isSuccess) {
                                editorTarget = null
                            }
                        }
                    )
                }
            }
        }
    }
}
