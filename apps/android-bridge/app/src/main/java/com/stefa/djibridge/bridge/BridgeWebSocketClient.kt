package com.stefa.djibridge.bridge

import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import java.util.concurrent.TimeUnit

class BridgeWebSocketClient(
    private val listener: Listener,
) {
    interface Listener {
        fun onConnected()
        fun onDisconnected(reason: String)
        fun onCommandRequest(request: CommandRequestPayload)
        fun onSocketError(message: String)
    }

    private val client = OkHttpClient.Builder()
        .readTimeout(0, TimeUnit.MILLISECONDS)
        .build()

    private var socket: WebSocket? = null
    var isConnected: Boolean = false
        private set

    fun connect(url: String) {
        disconnect()
        socket = client.newWebSocket(
            Request.Builder().url(url).build(),
            object : WebSocketListener() {
                override fun onOpen(webSocket: WebSocket, response: Response) {
                    isConnected = true
                    listener.onConnected()
                }

                override fun onMessage(webSocket: WebSocket, text: String) {
                    runCatching {
                        val envelope = BridgeJson.decodeEnvelope(text)
                        if (envelope.type == Protocol.COMMAND_REQUEST) {
                            val payload = BridgeJson.decodePayload(envelope.payload, CommandRequestPayload::class.java)
                            listener.onCommandRequest(payload)
                        }
                    }.onFailure { error ->
                        listener.onSocketError(error.message ?: "Unknown socket parse error.")
                    }
                }

                override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) {
                    isConnected = false
                    listener.onSocketError(t.message ?: "WebSocket failure.")
                }

                override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
                    isConnected = false
                    listener.onDisconnected(reason.ifBlank { "Socket closed." })
                }
            }
        )
    }

    fun disconnect() {
        socket?.close(1000, "User disconnected")
        socket = null
        isConnected = false
    }

    fun sendHello(deviceName: String, appVersion: String) {
        send(
            Protocol.HELLO,
            HelloPayload(
                role = Protocol.ANDROID_ROLE,
                deviceName = deviceName,
                appVersion = appVersion,
                supportedCommands = Protocol.supportedCommands,
                timestampUtc = BridgeJson.nowUtc(),
            ),
        )
    }

    fun sendHeartbeat() {
        send(Protocol.HEARTBEAT, HeartbeatPayload(timestampUtc = BridgeJson.nowUtc()))
    }

    fun sendConnectionState(payload: ConnectionStatePayload) {
        send(Protocol.CONNECTION_STATE, payload)
    }

    fun sendTelemetry(payload: TelemetryPayload) {
        send(Protocol.TELEMETRY, payload)
    }

    fun sendCommandResult(payload: CommandResultPayload) {
        send(Protocol.COMMAND_RESULT, payload)
    }

    fun sendError(payload: ErrorPayload) {
        send(Protocol.ERROR, payload)
    }

    private fun send(type: String, payload: Any) {
        socket?.send(BridgeJson.encode(type, payload))
    }
}
