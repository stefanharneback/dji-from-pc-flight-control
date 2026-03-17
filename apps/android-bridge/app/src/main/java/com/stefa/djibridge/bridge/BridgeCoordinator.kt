package com.stefa.djibridge.bridge

import android.content.Context
import com.stefa.djibridge.BuildConfig
import com.stefa.djibridge.dji.DjiEventListener
import com.stefa.djibridge.dji.DjiFacade
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch

class BridgeCoordinator(
    private val djiFacade: DjiFacade,
) : DjiEventListener, BridgeWebSocketClient.Listener {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val websocketClient = BridgeWebSocketClient(this)
    private val commandDispatcher = CommandDispatcher(djiFacade)
    private val mutableState = MutableStateFlow(
        BridgeUiState(
            endpoint = BuildConfig.DEFAULT_PC_ENDPOINT,
            sdkStatus = "Awaiting DJI SDK initialization.",
        )
    )

    private var snapshot: DroneSnapshot = DroneSnapshot()

    val state: StateFlow<BridgeUiState> = mutableState.asStateFlow()

    fun initialize(context: Context) {
        djiFacade.initialize(context, this)
        updateState { current -> current.copy(sdkStatus = "DJI SDK initialization requested.") }
    }

    fun connectToPc(endpoint: String) {
        val normalizedEndpoint = endpoint.trim()
        updateState { current ->
            current.copy(
                endpoint = normalizedEndpoint,
                lastError = null,
            )
        }
        websocketClient.connect(normalizedEndpoint)
    }

    fun disconnectFromPc() {
        websocketClient.disconnect()
        updateState { current -> current.copy(socketConnected = false) }
    }

    fun pushSnapshot() {
        if (!websocketClient.isConnected) {
            return
        }

        websocketClient.sendConnectionState(snapshot.toConnectionStatePayload(websocketClient.isConnected))
        websocketClient.sendTelemetry(snapshot.toTelemetryPayload())
        websocketClient.sendHeartbeat()
    }

    fun dispose() {
        websocketClient.disconnect()
        scope.cancel()
    }

    override fun onSnapshotChanged(snapshot: DroneSnapshot) {
        this.snapshot = snapshot
        updateState { current -> current.copy(snapshot = snapshot) }
        pushSnapshot()
    }

    override fun onStatusChanged(message: String) {
        updateState { current -> current.copy(sdkStatus = message) }
    }

    override fun onConnected() {
        updateState { current -> current.copy(socketConnected = true, lastError = null) }
        websocketClient.sendHello(android.os.Build.MODEL ?: "Android Device", BuildConfig.VERSION_NAME)
        pushSnapshot()
    }

    override fun onDisconnected(reason: String) {
        updateState { current -> current.copy(socketConnected = false, lastError = reason) }
    }

    override fun onCommandRequest(request: CommandRequestPayload) {
        scope.launch {
            val result = commandDispatcher.dispatch(request)
            if (request.command == Protocol.REFRESH_STATUS) {
                pushSnapshot()
            }
            websocketClient.sendCommandResult(result)
        }
    }

    override fun onSocketError(message: String) {
        updateState { current -> current.copy(socketConnected = false, lastError = message) }
    }

    private fun updateState(transform: (BridgeUiState) -> BridgeUiState) {
        mutableState.value = transform(mutableState.value)
    }
}
