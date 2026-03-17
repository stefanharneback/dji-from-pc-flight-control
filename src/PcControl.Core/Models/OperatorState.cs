using PcControl.Core.Infrastructure;
using PcControl.Protocol;

namespace PcControl.Core.Models;

public sealed class OperatorState : ObservableObject
{
    private bool _bridgeConnected;
    private bool _rcConnected;
    private bool _aircraftConnected;
    private bool _homePointSet;
    private string? _aircraftModel;
    private string _statusMessage = "Waiting for Android bridge connection.";
    private string _remoteDeviceName = "Not connected";
    private string _remoteAppVersion = "n/a";
    private int? _batteryPercent;
    private int? _satelliteCount;
    private double? _altitudeMeters;
    private string _flightMode = "Unknown";
    private DateTimeOffset? _lastTelemetryUtc;

    public bool BridgeConnected
    {
        get => _bridgeConnected;
        private set => SetProperty(ref _bridgeConnected, value);
    }

    public bool RcConnected
    {
        get => _rcConnected;
        private set => SetProperty(ref _rcConnected, value);
    }

    public bool AircraftConnected
    {
        get => _aircraftConnected;
        private set => SetProperty(ref _aircraftConnected, value);
    }

    public bool HomePointSet
    {
        get => _homePointSet;
        private set => SetProperty(ref _homePointSet, value);
    }

    public string? AircraftModel
    {
        get => _aircraftModel;
        private set => SetProperty(ref _aircraftModel, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string RemoteDeviceName
    {
        get => _remoteDeviceName;
        private set => SetProperty(ref _remoteDeviceName, value);
    }

    public string RemoteAppVersion
    {
        get => _remoteAppVersion;
        private set => SetProperty(ref _remoteAppVersion, value);
    }

    public int? BatteryPercent
    {
        get => _batteryPercent;
        private set => SetProperty(ref _batteryPercent, value);
    }

    public int? SatelliteCount
    {
        get => _satelliteCount;
        private set => SetProperty(ref _satelliteCount, value);
    }

    public double? AltitudeMeters
    {
        get => _altitudeMeters;
        private set => SetProperty(ref _altitudeMeters, value);
    }

    public string FlightMode
    {
        get => _flightMode;
        private set => SetProperty(ref _flightMode, value);
    }

    public DateTimeOffset? LastTelemetryUtc
    {
        get => _lastTelemetryUtc;
        private set => SetProperty(ref _lastTelemetryUtc, value);
    }

    public bool CanRefreshStatus => BridgeConnected;

    public bool CanSendSupervisoryCommands => BridgeConnected && RcConnected && AircraftConnected;

    public string ConnectionSummary =>
        $"Bridge {(BridgeConnected ? "online" : "offline")} | RC {(RcConnected ? "online" : "offline")} | Aircraft {(AircraftConnected ? "online" : "offline")}";

    public void SetBridgeConnected(bool isConnected, string? statusMessage = null)
    {
        BridgeConnected = isConnected;
        StatusMessage = statusMessage ?? (isConnected ? "Android bridge connected." : "Android bridge disconnected.");

        if (!isConnected)
        {
            RcConnected = false;
            AircraftConnected = false;
        }

        RaiseComputedPropertyChanges();
    }

    public void ResetForDisconnect(string statusMessage)
    {
        BridgeConnected = false;
        RcConnected = false;
        AircraftConnected = false;
        HomePointSet = false;
        AircraftModel = null;
        BatteryPercent = null;
        SatelliteCount = null;
        AltitudeMeters = null;
        FlightMode = "Unknown";
        LastTelemetryUtc = null;
        RemoteDeviceName = "Not connected";
        RemoteAppVersion = "n/a";
        StatusMessage = statusMessage;
        RaiseComputedPropertyChanges();
    }

    public void ApplyHello(HelloPayload payload)
    {
        BridgeConnected = true;
        RemoteDeviceName = payload.DeviceName;
        RemoteAppVersion = payload.AppVersion;
        StatusMessage = $"Bridge ready from {payload.DeviceName}.";
        RaiseComputedPropertyChanges();
    }

    public void Apply(ConnectionStatePayload payload)
    {
        BridgeConnected = payload.BridgeConnected;
        RcConnected = payload.RcConnected;
        AircraftConnected = payload.AircraftConnected;
        HomePointSet = payload.HomePointSet;
        AircraftModel = payload.AircraftModel;
        StatusMessage = payload.StatusMessage ?? StatusMessage;
        RaiseComputedPropertyChanges();
    }

    public void Apply(TelemetryPayload payload)
    {
        RcConnected = payload.RcConnected;
        AircraftConnected = payload.AircraftConnected;
        HomePointSet = payload.HomePointSet;
        BatteryPercent = payload.BatteryPercent;
        SatelliteCount = payload.SatelliteCount;
        AltitudeMeters = payload.AltitudeMeters;
        FlightMode = payload.FlightMode ?? "Unknown";
        LastTelemetryUtc = payload.TimestampUtc;
        RaiseComputedPropertyChanges();
    }

    private void RaiseComputedPropertyChanges()
    {
        OnPropertyChanged(nameof(CanRefreshStatus));
        OnPropertyChanged(nameof(CanSendSupervisoryCommands));
        OnPropertyChanged(nameof(ConnectionSummary));
    }
}
