package com.stefa.djibridge.bridge

import com.google.gson.Gson
import com.google.gson.JsonObject
import com.google.gson.JsonParser
import java.time.Instant

object Protocol {
    const val CURRENT_VERSION = 1
    const val PC_ROLE = "pc-control"
    const val ANDROID_ROLE = "android-bridge"

    const val HELLO = "hello"
    const val HEARTBEAT = "heartbeat"
    const val CONNECTION_STATE = "connection_state"
    const val TELEMETRY = "telemetry"
    const val COMMAND_REQUEST = "command_request"
    const val COMMAND_RESULT = "command_result"
    const val ERROR = "error"

    const val REFRESH_STATUS = "refresh_status"
    const val TAKEOFF = "takeoff"
    const val LAND = "land"
    const val RETURN_TO_HOME = "rth"
    const val CAPTURE_PHOTO = "capture_photo"
    const val START_RECORDING = "start_recording"
    const val STOP_RECORDING = "stop_recording"

    val supportedCommands = listOf(
        REFRESH_STATUS,
        TAKEOFF,
        LAND,
        RETURN_TO_HOME,
        CAPTURE_PHOTO,
        START_RECORDING,
        STOP_RECORDING,
    )
}

data class BridgeEnvelope(
    val protocolVersion: Int,
    val type: String,
    val payload: JsonObject,
)

data class HelloPayload(
    val role: String,
    val deviceName: String,
    val appVersion: String,
    val supportedCommands: List<String>,
    val timestampUtc: String,
)

data class HeartbeatPayload(
    val timestampUtc: String,
)

data class ConnectionStatePayload(
    val bridgeConnected: Boolean,
    val rcConnected: Boolean,
    val aircraftConnected: Boolean,
    val homePointSet: Boolean,
    val aircraftModel: String?,
    val statusMessage: String,
    val timestampUtc: String,
)

data class TelemetryPayload(
    val rcConnected: Boolean,
    val aircraftConnected: Boolean,
    val batteryPercent: Int?,
    val satelliteCount: Int?,
    val altitudeMeters: Double?,
    val flightMode: String?,
    val homePointSet: Boolean,
    val timestampUtc: String,
)

data class CommandRequestPayload(
    val requestId: String,
    val command: String,
    val timestampUtc: String,
)

data class CommandResultPayload(
    val requestId: String,
    val command: String,
    val success: Boolean,
    val errorCode: String?,
    val message: String,
    val timestampUtc: String,
)

data class ErrorPayload(
    val requestId: String?,
    val code: String,
    val message: String,
    val timestampUtc: String,
)

object BridgeJson {
    private val gson = Gson()

    fun nowUtc(): String = Instant.now().toString()

    fun encode(type: String, payload: Any): String {
        val payloadJson = JsonParser.parseString(gson.toJson(payload)).asJsonObject
        val envelope = BridgeEnvelope(Protocol.CURRENT_VERSION, type, payloadJson)
        return gson.toJson(envelope)
    }

    fun decodeEnvelope(raw: String): BridgeEnvelope {
        val envelope = gson.fromJson(raw, BridgeEnvelope::class.java)
        require(envelope.protocolVersion == Protocol.CURRENT_VERSION) {
            "Unsupported protocol version ${envelope.protocolVersion}"
        }
        return envelope
    }

    fun <T> decodePayload(payload: JsonObject, clazz: Class<T>): T {
        return gson.fromJson(payload, clazz)
    }
}
