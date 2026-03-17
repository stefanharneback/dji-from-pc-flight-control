package com.stefa.djibridge.dji

import android.content.Context
import com.stefa.djibridge.bridge.CommandOutcome
import com.stefa.djibridge.bridge.DroneSnapshot

interface DjiEventListener {
    fun onSnapshotChanged(snapshot: DroneSnapshot)
    fun onStatusChanged(message: String)
}

interface DjiFacade {
    fun initialize(context: Context, listener: DjiEventListener)
    fun currentSnapshot(): DroneSnapshot
    suspend fun takeoff(): CommandOutcome
    suspend fun land(): CommandOutcome
    suspend fun returnToHome(): CommandOutcome
    suspend fun capturePhoto(): CommandOutcome
    suspend fun startRecording(): CommandOutcome
    suspend fun stopRecording(): CommandOutcome
}
