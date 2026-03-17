package com.stefa.djibridge

import android.Manifest
import android.content.pm.PackageManager
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.result.contract.ActivityResultContracts
import androidx.core.content.ContextCompat
import androidx.lifecycle.lifecycleScope
import com.stefa.djibridge.bridge.BridgeCoordinator
import com.stefa.djibridge.bridge.BridgeUiState
import com.stefa.djibridge.databinding.ActivityMainBinding
import com.stefa.djibridge.dji.LegacyDjiFacade
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {
    private lateinit var binding: ActivityMainBinding
    private lateinit var coordinator: BridgeCoordinator

    private val permissionLauncher = registerForActivityResult(
        ActivityResultContracts.RequestMultiplePermissions()
    ) { }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        binding = ActivityMainBinding.inflate(layoutInflater)
        setContentView(binding.root)

        coordinator = BridgeCoordinator(LegacyDjiFacade())
        coordinator.initialize(applicationContext)

        if (BuildConfig.DEFAULT_PC_ENDPOINT.isNotBlank()) {
            binding.endpointInput.setText(BuildConfig.DEFAULT_PC_ENDPOINT)
        }

        binding.connectButton.setOnClickListener {
            coordinator.connectToPc(binding.endpointInput.text.toString())
        }

        binding.disconnectButton.setOnClickListener {
            coordinator.disconnectFromPc()
        }

        binding.refreshButton.setOnClickListener {
            coordinator.pushSnapshot()
        }

        lifecycleScope.launch {
            coordinator.state.collect(::render)
        }

        requestRuntimePermissions()
    }

    override fun onDestroy() {
        coordinator.dispose()
        super.onDestroy()
    }

    private fun render(state: BridgeUiState) {
        binding.sdkStatusText.text = state.sdkStatus
        binding.bridgeStatusText.text = buildString {
            append("PC endpoint: ")
            append(if (state.endpoint.isBlank()) "not configured" else state.endpoint)
            appendLine()
            append("Socket connected: ")
            append(if (state.socketConnected) "yes" else "no")
            state.lastError?.let {
                appendLine()
                append("Last error: ")
                append(it)
            }
        }

        val snapshot = state.snapshot
        binding.telemetryText.text = buildString {
            appendLine("Aircraft model: ${snapshot.aircraftModel ?: "unknown"}")
            appendLine("Status: ${snapshot.statusMessage}")
            appendLine("RC connected: ${snapshot.rcConnected}")
            appendLine("Aircraft connected: ${snapshot.aircraftConnected}")
            appendLine("Home point set: ${snapshot.homePointSet}")
            appendLine("Battery: ${snapshot.batteryPercent ?: -1}%")
            appendLine("Satellites: ${snapshot.satelliteCount ?: -1}")
            appendLine("Altitude: ${snapshot.altitudeMeters ?: 0.0} m")
            appendLine("Flight mode: ${snapshot.flightMode ?: "unknown"}")
            append("Timestamp: ${snapshot.timestampUtc}")
        }
    }

    private fun requestRuntimePermissions() {
        val permissions = listOf(
            Manifest.permission.ACCESS_FINE_LOCATION,
            Manifest.permission.ACCESS_COARSE_LOCATION,
            Manifest.permission.READ_PHONE_STATE,
            Manifest.permission.BLUETOOTH_CONNECT,
        )

        val missing = permissions.filter { permission ->
            ContextCompat.checkSelfPermission(this, permission) != PackageManager.PERMISSION_GRANTED
        }

        if (missing.isNotEmpty()) {
            permissionLauncher.launch(missing.toTypedArray())
        }
    }
}
