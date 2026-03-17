package com.stefa.djibridge.bridge

import com.stefa.djibridge.dji.DjiFacade

class CommandDispatcher(
    private val djiFacade: DjiFacade,
) {
    suspend fun dispatch(request: CommandRequestPayload): CommandResultPayload {
        val outcome = when (request.command) {
            Protocol.REFRESH_STATUS -> CommandOutcome(
                success = true,
                message = "Snapshot refresh requested.",
            )

            Protocol.TAKEOFF -> djiFacade.takeoff()
            Protocol.LAND -> djiFacade.land()
            Protocol.RETURN_TO_HOME -> djiFacade.returnToHome()
            Protocol.CAPTURE_PHOTO -> djiFacade.capturePhoto()
            Protocol.START_RECORDING -> djiFacade.startRecording()
            Protocol.STOP_RECORDING -> djiFacade.stopRecording()
            else -> CommandOutcome(
                success = false,
                errorCode = "unsupported_command",
                message = "Unsupported command '${request.command}'.",
            )
        }

        return CommandResultPayload(
            requestId = request.requestId,
            command = request.command,
            success = outcome.success,
            errorCode = outcome.errorCode,
            message = outcome.message,
            timestampUtc = BridgeJson.nowUtc(),
        )
    }
}
