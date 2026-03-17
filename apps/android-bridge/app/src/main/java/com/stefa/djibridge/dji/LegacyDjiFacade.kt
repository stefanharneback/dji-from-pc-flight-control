package com.stefa.djibridge.dji

import android.content.Context
import com.stefa.djibridge.bridge.BridgeJson
import com.stefa.djibridge.bridge.CommandOutcome
import com.stefa.djibridge.bridge.DroneSnapshot
import dji.common.camera.SettingsDefinitions
import dji.common.error.DJIError
import dji.common.util.CommonCallbacks
import dji.sdk.base.BaseProduct
import dji.sdk.camera.Camera
import dji.sdk.flightcontroller.FlightController
import dji.sdk.products.Aircraft
import dji.sdk.sdkmanager.DJISDKInitEvent
import dji.sdk.sdkmanager.DJISDKManager
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlin.coroutines.resume

class LegacyDjiFacade : DjiFacade {
    private var listener: DjiEventListener? = null
    private var snapshot = DroneSnapshot()
    private var product: BaseProduct? = null
    private var flightController: FlightController? = null
    private var camera: Camera? = null

    override fun initialize(context: Context, listener: DjiEventListener) {
        this.listener = listener
        updateStatus("Registering DJI Mobile SDK.")

        DJISDKManager.getInstance().registerApp(
            context.applicationContext,
            object : DJISDKManager.SDKManagerCallback {
                override fun onRegister(error: DJIError?) {
                    if (error == null) {
                        updateStatus("DJI SDK registered. Connecting to product.")
                        DJISDKManager.getInstance().startConnectionToProduct()
                    } else {
                        updateStatus("DJI SDK registration failed: ${error.description}")
                    }
                }

                override fun onProductDisconnect() {
                    product = null
                    flightController = null
                    camera = null
                    snapshot = snapshot.copy(
                        rcConnected = false,
                        aircraftConnected = false,
                        homePointSet = false,
                        aircraftModel = null,
                        statusMessage = "Aircraft disconnected.",
                        batteryPercent = null,
                        satelliteCount = null,
                        altitudeMeters = null,
                        flightMode = null,
                        timestampUtc = BridgeJson.nowUtc(),
                    )
                    notifySnapshot()
                }

                override fun onProductConnect(baseProduct: BaseProduct?) {
                    bindProduct(baseProduct)
                }

                override fun onProductChanged(baseProduct: BaseProduct?) {
                    bindProduct(baseProduct)
                }

                override fun onComponentChange(
                    key: BaseProduct.ComponentKey?,
                    oldComponent: dji.sdk.base.BaseComponent?,
                    newComponent: dji.sdk.base.BaseComponent?,
                ) {
                    bindProduct(DJISDKManager.getInstance().product)
                }

                override fun onInitProcess(event: DJISDKInitEvent?, totalProcess: Int) {
                    val initState = event?.initializationState?.toString() ?: "unknown"
                    updateStatus("DJI SDK init: $initState ($totalProcess%)")
                }

                override fun onDatabaseDownloadProgress(current: Long, total: Long) {
                    updateStatus("DJI database download: $current / $total")
                }
            }
        )
    }

    override fun currentSnapshot(): DroneSnapshot = snapshot

    override suspend fun takeoff(): CommandOutcome {
        if (flightController == null) {
            return CommandOutcome(false, "flight_controller_unavailable", "No flight controller available.")
        }

        return executeFlightCommand("Takeoff") { callback ->
            flightController?.startTakeoff(callback)
        }
    }

    override suspend fun land(): CommandOutcome {
        if (flightController == null) {
            return CommandOutcome(false, "flight_controller_unavailable", "No flight controller available.")
        }

        return executeFlightCommand("Landing") { callback ->
            flightController?.startLanding(callback)
        }
    }

    override suspend fun returnToHome(): CommandOutcome {
        if (flightController == null) {
            return CommandOutcome(false, "flight_controller_unavailable", "No flight controller available.")
        }

        return executeFlightCommand("Return-to-home") { callback ->
            flightController?.startGoHome(callback)
        }
    }

    override suspend fun capturePhoto(): CommandOutcome {
        val activeCamera = camera ?: return CommandOutcome(false, "camera_unavailable", "No camera available.")

        return setCameraMode(activeCamera, SettingsDefinitions.CameraMode.SHOOT_PHOTO).takeIf { !it.success }
            ?: executeCompletion("Capture photo") { callback -> activeCamera.startShootPhoto(callback) }
    }

    override suspend fun startRecording(): CommandOutcome {
        val activeCamera = camera ?: return CommandOutcome(false, "camera_unavailable", "No camera available.")

        return setCameraMode(activeCamera, SettingsDefinitions.CameraMode.RECORD_VIDEO).takeIf { !it.success }
            ?: executeCompletion("Start recording") { callback -> activeCamera.startRecordVideo(callback) }
    }

    override suspend fun stopRecording(): CommandOutcome {
        val activeCamera = camera ?: return CommandOutcome(false, "camera_unavailable", "No camera available.")
        return executeCompletion("Stop recording") { callback -> activeCamera.stopRecordVideo(callback) }
    }

    private fun bindProduct(baseProduct: BaseProduct?) {
        product = baseProduct
        val aircraft = baseProduct as? Aircraft
        flightController = aircraft?.flightController
        camera = baseProduct?.camera

        val initialSnapshot = snapshot.copy(
            rcConnected = baseProduct != null,
            aircraftConnected = aircraft != null,
            aircraftModel = baseProduct?.model?.displayName,
            statusMessage = if (baseProduct != null) "Aircraft connected." else "Aircraft unavailable.",
            timestampUtc = BridgeJson.nowUtc(),
        )

        snapshot = initialSnapshot
        notifySnapshot()

        flightController?.setStateCallback { state ->
            snapshot = snapshot.copy(
                rcConnected = true,
                aircraftConnected = true,
                homePointSet = state.isHomeLocationSet,
                satelliteCount = state.satelliteCount,
                altitudeMeters = state.aircraftLocation.altitude.toDouble(),
                flightMode = state.flightModeString,
                timestampUtc = BridgeJson.nowUtc(),
            )
            notifySnapshot()
        }

        aircraft?.battery?.setStateCallback { state ->
            snapshot = snapshot.copy(
                batteryPercent = state.chargeRemainingInPercent,
                timestampUtc = BridgeJson.nowUtc(),
            )
            notifySnapshot()
        }
    }

    private suspend fun setCameraMode(camera: Camera, mode: SettingsDefinitions.CameraMode): CommandOutcome {
        return executeCompletion("Set camera mode to $mode") { callback ->
            camera.setMode(mode, callback)
        }
    }

    private suspend fun executeFlightCommand(
        label: String,
        block: (CommonCallbacks.CompletionCallback<DJIError>) -> Unit,
    ): CommandOutcome {
        return executeCompletion(label, block)
    }

    private suspend fun executeCompletion(
        label: String,
        block: (CommonCallbacks.CompletionCallback<DJIError>) -> Unit,
    ): CommandOutcome = suspendCancellableCoroutine { continuation ->
        block.invoke(
            object : CommonCallbacks.CompletionCallback<DJIError> {
                override fun onResult(error: DJIError?) {
                    val outcome = if (error == null) {
                        CommandOutcome(true, message = "$label accepted by DJI SDK.")
                    } else {
                        CommandOutcome(
                            false,
                            error.errorCode.toString(),
                            "$label failed: ${error.description}",
                        )
                    }

                    if (continuation.isActive) {
                        continuation.resume(outcome)
                    }
                }
            }
        )
    }

    private fun updateStatus(message: String) {
        snapshot = snapshot.copy(
            statusMessage = message,
            timestampUtc = BridgeJson.nowUtc(),
        )
        listener?.onStatusChanged(message)
        notifySnapshot()
    }

    private fun notifySnapshot() {
        listener?.onSnapshotChanged(snapshot)
    }
}
