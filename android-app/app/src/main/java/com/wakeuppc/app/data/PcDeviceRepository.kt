package com.wakeuppc.app.data

import com.wakeuppc.app.domain.PcDevice
import kotlinx.coroutines.flow.StateFlow

interface PcDeviceRepository {
    val devices: StateFlow<List<PcDevice>>
    fun getById(id: String): PcDevice?
    fun create(device: PcDevice): Result<PcDevice>
    fun update(device: PcDevice): Result<PcDevice>
    fun delete(id: String): Boolean
}
