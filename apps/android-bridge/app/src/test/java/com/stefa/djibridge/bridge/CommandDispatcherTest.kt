package com.stefa.djibridge.bridge

import com.stefa.djibridge.dji.DjiEventListener
import com.stefa.djibridge.dji.DjiFacade
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class CommandDispatcherTest {
    @Test
    fun unsupportedCommandReturnsFailure() = runBlocking {
        val dispatcher = CommandDispatcher(FakeDjiFacade())

        val result = dispatcher.dispatch(
            CommandRequestPayload(
                requestId = "abc",
                command = "unsupported",
                timestampUtc = BridgeJson.nowUtc(),
            )
        )

        assertFalse(result.success)
        assertEquals("unsupported_command", result.errorCode)
    }

    @Test
    fun takeoffDelegatesToFacade() = runBlocking {
        val dispatcher = CommandDispatcher(FakeDjiFacade())

        val result = dispatcher.dispatch(
            CommandRequestPayload(
                requestId = "abc",
                command = Protocol.TAKEOFF,
                timestampUtc = BridgeJson.nowUtc(),
            )
        )

        assertTrue(result.success)
        assertEquals(Protocol.TAKEOFF, result.command)
    }
}

private class FakeDjiFacade : DjiFacade {
    override fun initialize(context: android.content.Context, listener: DjiEventListener) = Unit

    override fun currentSnapshot(): DroneSnapshot = DroneSnapshot()

    override suspend fun takeoff(): CommandOutcome = CommandOutcome(true, message = "Takeoff OK")

    override suspend fun land(): CommandOutcome = CommandOutcome(true, message = "Land OK")

    override suspend fun returnToHome(): CommandOutcome = CommandOutcome(true, message = "RTH OK")

    override suspend fun capturePhoto(): CommandOutcome = CommandOutcome(true, message = "Photo OK")

    override suspend fun startRecording(): CommandOutcome = CommandOutcome(true, message = "Recording OK")

    override suspend fun stopRecording(): CommandOutcome = CommandOutcome(true, message = "Stop recording OK")
}
