namespace PcControl.Protocol;

public static class ProtocolConstants
{
    public const int CurrentVersion = 1;
    public const string PcRole = "pc-control";
    public const string AndroidRole = "android-bridge";

    public static class MessageTypes
    {
        public const string Hello = "hello";
        public const string Heartbeat = "heartbeat";
        public const string ConnectionState = "connection_state";
        public const string Telemetry = "telemetry";
        public const string CommandRequest = "command_request";
        public const string CommandResult = "command_result";
        public const string Error = "error";
    }

    public static class Commands
    {
        public const string RefreshStatus = "refresh_status";
        public const string Takeoff = "takeoff";
        public const string Land = "land";
        public const string ReturnToHome = "rth";
        public const string CapturePhoto = "capture_photo";
        public const string StartRecording = "start_recording";
        public const string StopRecording = "stop_recording";

        public static readonly IReadOnlyList<string> All =
        [
            RefreshStatus,
            Takeoff,
            Land,
            ReturnToHome,
            CapturePhoto,
            StartRecording,
            StopRecording
        ];
    }
}
