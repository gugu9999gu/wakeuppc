package com.wakeuppc.app

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.viewModels
import androidx.compose.material3.SnackbarDuration
import androidx.compose.material3.SnackbarHostState
import androidx.compose.runtime.LaunchedEffect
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

private data class EditorRequest(val device: PcDevice, val isEditing: Boolean, val startWithScanner: Boolean = false)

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

                var editor by remember { mutableStateOf<EditorRequest?>(null) }
                val selectedDevice = devices.firstOrNull { it.id == selectedId }

                // Feedback messages float as a snackbar; a newer message replaces the one on screen.
                val snackbarHostState = remember { SnackbarHostState() }
                LaunchedEffect(banner) {
                    val message = banner ?: return@LaunchedEffect
                    snackbarHostState.showSnackbar(message, withDismissAction = true, duration = SnackbarDuration.Short)
                    viewModel.clearBanner()
                }

                val request = editor
                if (request != null) {
                    PcEditorDialog(
                        initialDevice = request.device,
                        isEditing = request.isEditing,
                        startWithScanner = request.startWithScanner,
                        onParsePairingCode = viewModel::parsePairingCode,
                        onDismiss = { editor = null },
                        onSave = { updated ->
                            if (viewModel.saveDevice(updated, request.isEditing).isSuccess) {
                                editor = null
                            }
                        }
                    )
                } else if (selectedDevice == null) {
                    PcListScreen(
                        devices = devices,
                        discovered = discovered,
                        isScanning = isScanning,
                        isActionBusy = isBusy,
                        snackbarHostState = snackbarHostState,
                        onScanQr = { editor = EditorRequest(PcDevice(), isEditing = false, startWithScanner = true) },
                        onScanLan = viewModel::scanLan,
                        onAddClick = { editor = EditorRequest(PcDevice(), isEditing = false) },
                        onAddFromDiscovery = { item ->
                            editor = EditorRequest(
                                PcDevice(
                                    deviceId = item.deviceId,
                                    name = item.hostName,
                                    macAddress = item.macAddress,
                                    lanIp = item.lanIp,
                                    broadcastIp = item.broadcastIp,
                                    agentPort = item.agentPort
                                ),
                                isEditing = false
                            )
                        },
                        onEditClick = { editor = EditorRequest(it, isEditing = true) },
                        onDeleteConfirm = viewModel::deleteDevice,
                        onWakeClick = { viewModel.wakeDevice(it) },
                        onOpenMonitor = viewModel::openMonitor
                    )
                } else {
                    BackHandler(onBack = viewModel::closeMonitor)
                    PcMonitorScreen(
                        device = selectedDevice,
                        monitor = monitor,
                        isActionBusy = isBusy,
                        snackbarHostState = snackbarHostState,
                        onBack = viewModel::closeMonitor,
                        onEdit = { editor = EditorRequest(selectedDevice, isEditing = true) },
                        onWakeLanOrWan = { viewModel.wakeDevice(selectedDevice, preferRelayWol = false) },
                        onWakeViaRelay = { viewModel.wakeDevice(selectedDevice, preferRelayWol = true) },
                        onLockPcConfirmed = viewModel::lockCurrentPc,
                        onChangeMode = { mode -> viewModel.updateConnectionMode(selectedDevice, mode) }
                    )
                }
            }
        }
    }
}
