using PcControl.Core.Models;
using PcControl.Protocol;

namespace PcControl.Core.Tests;

public sealed class OperatorStateTests
{
    [Fact]
    public void ApplyConnectionAndTelemetry_EnablesSupervisoryCommands()
    {
        var state = new OperatorState();

        state.SetBridgeConnected(true);
        state.Apply(new ConnectionStatePayload(
            true,
            true,
            true,
            true,
            "Mavic Mini",
            "Ready",
            DateTimeOffset.UtcNow));

        state.Apply(new TelemetryPayload(
            true,
            true,
            86,
            14,
            2.4,
            "GPS",
            true,
            DateTimeOffset.UtcNow));

        Assert.True(state.CanRefreshStatus);
        Assert.True(state.CanSendSupervisoryCommands);
        Assert.Equal(86, state.BatteryPercent);
        Assert.Equal("GPS", state.FlightMode);
    }

    [Fact]
    public void ResetForDisconnect_ClearsCommandAvailability()
    {
        var state = new OperatorState();

        state.SetBridgeConnected(true);
        state.ResetForDisconnect("Bridge offline.");

        Assert.False(state.CanRefreshStatus);
        Assert.False(state.CanSendSupervisoryCommands);
        Assert.Equal("Bridge offline.", state.StatusMessage);
    }
}
