using System.Collections.ObjectModel;
using System.ComponentModel;
using PcControl.Core.Infrastructure;
using PcControl.Core.Models;
using PcControl.Core.Services;
using PcControl.Protocol;

namespace PcControl.Core.ViewModels;

public sealed class MainWindowViewModel : ObservableObject, IAsyncDisposable
{
    private readonly BridgeServer _bridgeServer;
    private readonly Func<string, bool> _confirmAction;
    private readonly SynchronizationContext? _uiContext;
    private bool _isServerRunning;
    private string _endpoint = "Starting...";
    private string _lastCommandResult = "No commands sent yet.";
    private bool _isInitialized;

    public MainWindowViewModel(
        BridgeServer bridgeServer,
        Func<string, bool> confirmAction)
    {
        _bridgeServer = bridgeServer ?? throw new ArgumentNullException(nameof(bridgeServer));
        _confirmAction = confirmAction ?? throw new ArgumentNullException(nameof(confirmAction));
        _uiContext = SynchronizationContext.Current;

        State = new OperatorState();
        Logs = [];

        RefreshStatusCommand = new AsyncRelayCommand(
            () => SendCommandAsync(ProtocolConstants.Commands.RefreshStatus),
            () => State.CanRefreshStatus);

        TakeoffCommand = new AsyncRelayCommand(
            () => ConfirmAndSendAsync(ProtocolConstants.Commands.Takeoff, "Confirm takeoff?"),
            () => State.CanSendSupervisoryCommands);

        LandCommand = new AsyncRelayCommand(
            () => ConfirmAndSendAsync(ProtocolConstants.Commands.Land, "Confirm landing?"),
            () => State.CanSendSupervisoryCommands);

        ReturnToHomeCommand = new AsyncRelayCommand(
            () => ConfirmAndSendAsync(ProtocolConstants.Commands.ReturnToHome, "Confirm return-to-home?"),
            () => State.CanSendSupervisoryCommands);

        CapturePhotoCommand = new AsyncRelayCommand(
            () => SendCommandAsync(ProtocolConstants.Commands.CapturePhoto),
            () => State.CanSendSupervisoryCommands);

        StartRecordingCommand = new AsyncRelayCommand(
            () => SendCommandAsync(ProtocolConstants.Commands.StartRecording),
            () => State.CanSendSupervisoryCommands);

        StopRecordingCommand = new AsyncRelayCommand(
            () => SendCommandAsync(ProtocolConstants.Commands.StopRecording),
            () => State.CanSendSupervisoryCommands);

        State.PropertyChanged += HandleStatePropertyChanged;
        _bridgeServer.BridgeAvailabilityChanged += HandleBridgeAvailabilityChanged;
        _bridgeServer.LogPublished += HandleLogPublished;
        _bridgeServer.HelloReceived += HandleHelloReceived;
        _bridgeServer.ConnectionStateReceived += HandleConnectionStateReceived;
        _bridgeServer.TelemetryReceived += HandleTelemetryReceived;
        _bridgeServer.ErrorReceived += HandleErrorReceived;
    }

    public OperatorState State { get; }

    public ObservableCollection<BridgeLogEntry> Logs { get; }

    public AsyncRelayCommand RefreshStatusCommand { get; }

    public AsyncRelayCommand TakeoffCommand { get; }

    public AsyncRelayCommand LandCommand { get; }

    public AsyncRelayCommand ReturnToHomeCommand { get; }

    public AsyncRelayCommand CapturePhotoCommand { get; }

    public AsyncRelayCommand StartRecordingCommand { get; }

    public AsyncRelayCommand StopRecordingCommand { get; }

    public bool IsServerRunning
    {
        get => _isServerRunning;
        private set
        {
            if (SetProperty(ref _isServerRunning, value))
            {
                OnPropertyChanged(nameof(ServerStatus));
            }
        }
    }

    public string Endpoint
    {
        get => _endpoint;
        private set
        {
            if (SetProperty(ref _endpoint, value))
            {
                OnPropertyChanged(nameof(ServerStatus));
            }
        }
    }

    public string ServerStatus => IsServerRunning
        ? $"Listening on {Endpoint}"
        : "Bridge server is offline.";

    public string LastCommandResult
    {
        get => _lastCommandResult;
        private set => SetProperty(ref _lastCommandResult, value);
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_isInitialized)
        {
            return;
        }

        await _bridgeServer.StartAsync(cancellationToken).ConfigureAwait(false);
        _isInitialized = true;
        PostToUi(() =>
        {
            IsServerRunning = true;
            Endpoint = _bridgeServer.PublicWebSocketUri.ToString();
        });
    }

    public async ValueTask DisposeAsync()
    {
        await _bridgeServer.DisposeAsync().ConfigureAwait(false);
    }

    private async Task ConfirmAndSendAsync(string command, string confirmationPrompt)
    {
        if (!_confirmAction(confirmationPrompt))
        {
            return;
        }

        await SendCommandAsync(command).ConfigureAwait(false);
    }

    private async Task SendCommandAsync(string command)
    {
        try
        {
            var result = await _bridgeServer.SendCommandAsync(command).ConfigureAwait(false);
            PostToUi(() =>
            {
                LastCommandResult = $"{result.Command}: {(result.Success ? "OK" : "FAILED")} - {result.Message}";
            });
        }
        catch (Exception exception)
        {
            PostToUi(() =>
            {
                LastCommandResult = $"{command}: FAILED - {exception.Message}";
                AddLog(new BridgeLogEntry(DateTimeOffset.UtcNow, "error", LastCommandResult));
            });
        }
    }

    private void HandleStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        NotifyCommandStates();
    }

    private void HandleBridgeAvailabilityChanged(bool isConnected)
    {
        PostToUi(() =>
        {
            if (isConnected)
            {
                State.SetBridgeConnected(true, "Android bridge connected.");
            }
            else
            {
                State.ResetForDisconnect("Android bridge disconnected.");
            }
        });
    }

    private void HandleHelloReceived(HelloPayload payload)
    {
        PostToUi(() => State.ApplyHello(payload));
    }

    private void HandleConnectionStateReceived(ConnectionStatePayload payload)
    {
        PostToUi(() => State.Apply(payload));
    }

    private void HandleTelemetryReceived(TelemetryPayload payload)
    {
        PostToUi(() => State.Apply(payload));
    }

    private void HandleErrorReceived(ErrorPayload payload)
    {
        PostToUi(() =>
        {
            LastCommandResult = $"{payload.Code}: {payload.Message}";
        });
    }

    private void HandleLogPublished(BridgeLogEntry entry)
    {
        PostToUi(() => AddLog(entry));
    }

    private void AddLog(BridgeLogEntry entry)
    {
        Logs.Insert(0, entry);

        while (Logs.Count > 250)
        {
            Logs.RemoveAt(Logs.Count - 1);
        }
    }

    private void NotifyCommandStates()
    {
        RefreshStatusCommand.NotifyCanExecuteChanged();
        TakeoffCommand.NotifyCanExecuteChanged();
        LandCommand.NotifyCanExecuteChanged();
        ReturnToHomeCommand.NotifyCanExecuteChanged();
        CapturePhotoCommand.NotifyCanExecuteChanged();
        StartRecordingCommand.NotifyCanExecuteChanged();
        StopRecordingCommand.NotifyCanExecuteChanged();
    }

    private void PostToUi(Action action)
    {
        if (_uiContext is null)
        {
            action();
            return;
        }

        _uiContext.Post(static state => ((Action)state!).Invoke(), action);
    }
}
