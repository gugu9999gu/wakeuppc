package com.wakeuppc.app.data

import com.google.gson.Gson
import com.google.gson.GsonBuilder
import com.google.gson.reflect.TypeToken
import com.wakeuppc.app.domain.PcDevice
import com.wakeuppc.app.domain.PcDeviceValidator
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import java.io.File
import java.util.UUID

class FilePcDeviceRepository(
    private val storageFile: File,
    private val gson: Gson = GsonBuilder().setPrettyPrinting().create()
) : PcDeviceRepository {

    private val lock = Any()
    private val _devices = MutableStateFlow<List<PcDevice>>(loadFromDisk())
    override val devices: StateFlow<List<PcDevice>> = _devices.asStateFlow()

    override fun getById(id: String): PcDevice? = _devices.value.firstOrNull { it.id == id }

    override fun create(device: PcDevice): Result<PcDevice> {
        val candidate = PcDeviceValidator.normalize(
            device.copy(id = device.id.ifBlank { UUID.randomUUID().toString() })
        )
        val validation = PcDeviceValidator.validate(candidate)
        if (!validation.isValid) {
            return Result.failure(IllegalArgumentException(validation.errors.values.first()))
        }

        synchronized(lock) {
            val updatedList = _devices.value + candidate
            persistToDisk(updatedList)
            _devices.value = updatedList
        }
        return Result.success(candidate)
    }

    override fun update(device: PcDevice): Result<PcDevice> {
        val candidate = PcDeviceValidator.normalize(device)
        val validation = PcDeviceValidator.validate(candidate)
        if (!validation.isValid) {
            return Result.failure(IllegalArgumentException(validation.errors.values.first()))
        }

        synchronized(lock) {
            val current = _devices.value
            val index = current.indexOfFirst { it.id == candidate.id }
            if (index < 0) {
                return Result.failure(NoSuchElementException("수정할 PC를 찾을 수 없습니다."))
            }

            val updatedList = current.toMutableList().apply { set(index, candidate) }
            persistToDisk(updatedList)
            _devices.value = updatedList
        }
        return Result.success(candidate)
    }

    override fun delete(id: String): Boolean {
        synchronized(lock) {
            val current = _devices.value
            val updatedList = current.filterNot { it.id == id }
            if (updatedList.size == current.size) {
                return false
            }

            persistToDisk(updatedList)
            _devices.value = updatedList
            return true
        }
    }

    private fun loadFromDisk(): List<PcDevice> {
        if (!storageFile.exists()) {
            return emptyList()
        }

        return runCatching {
            val json = storageFile.readText(Charsets.UTF_8)
            val listType = object : TypeToken<List<PcDevice>>() {}.type
            gson.fromJson<List<PcDevice>>(json, listType) ?: emptyList()
        }.getOrDefault(emptyList())
    }

    private fun persistToDisk(list: List<PcDevice>) {
        storageFile.parentFile?.mkdirs()
        val tempFile = File(storageFile.parentFile, "${storageFile.name}.tmp")
        tempFile.writeText(gson.toJson(list), Charsets.UTF_8)
        if (storageFile.exists()) {
            storageFile.delete()
        }
        if (!tempFile.renameTo(storageFile)) {
            storageFile.writeText(tempFile.readText(Charsets.UTF_8), Charsets.UTF_8)
            tempFile.delete()
        }
    }
}
