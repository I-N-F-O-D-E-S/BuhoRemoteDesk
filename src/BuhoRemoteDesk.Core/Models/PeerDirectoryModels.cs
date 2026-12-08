namespace BuhoRemoteDesk.Core.Models;

public sealed class PeerRegistrationRequest
{
    public string SessionId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string MachineName { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public int Port { get; set; } = 7070;
    public bool IsOnline { get; set; } = true;
}

public sealed class PeerDirectoryEntry
{
    public string SessionId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string MachineName { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public int Port { get; set; }
    public bool IsOnline { get; set; }
    public DateTimeOffset LastSeenUtc { get; set; }
}
