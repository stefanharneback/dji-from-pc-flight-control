package com.stefa.djibridge.bridge

data class DroneSnapshot(
    val rcConnected: Boolean = false,
    val aircraftConnected: Boolean = false,
    val homePointSet: Boolean = false,
    val aircraftModel: String? = null,
    val statusMessage: String = "Waiting for DJI SDK registration.",
    val batteryPercent: Int? = null,
    val satelliteCount: Int? = null,
    val altitudeMeters: Double? = null,
    val flightMode: String? = null,
    val timestampUtc: String = BridgeJson.nowUtc(),
) {
    fun toConnectionStatePayload(bridgeConnected: Boolean): ConnectionStatePayload {
        return ConnectionStatePayload(
            bridgeConnected = bridgeConnected,
            rcConnected = rcConnected,
            aircraftConnected = aircraftConnected,
            homePointSet = homePointSet,
            aircraftModel = aircraftModel,
            statusMessage = statusMessage,
            timestampUtc = timestampUtc,
        )
    }

    fun toTelemetryPayload(): TelemetryPayload {
        return TelemetryPayload(
            rcConnected = rcConnected,
            aircraftConnected = aircraftConnected,
            batteryPercent = batteryPercent,
            satelliteCount = satelliteCount,
            altitudeMeters = altitudeMeters,
            flightMode = flightMode,
            homePointSet = homePointSet,
            timestampUtc = timestampUtc,
        )
    }
}

data class CommandOutcome(
    val success: Boolean,
    val errorCode: String? = null,
    val message: String,
)

data class BridgeUiState(
    val endpoint: String = "",
    val socketConnected: Boolean = false,
    val sdkStatus: String = "Not initialized",
    val snapshot: DroneSnapshot = DroneSnapshot(),
    val lastError: String? = null,
)
