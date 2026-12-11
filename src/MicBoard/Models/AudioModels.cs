namespace MicBoard.Models;

public enum SystemCaptureMode
{
    Off,
    Process,
    Device
}

public sealed class DeviceOption
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsVirtualCable { get; set; }
    public bool IsDefault { get; set; }
    public override string ToString() => Name;
}

public sealed class ProcessOption
{
    public int ProcessId { get; set; }
    public string ProcessName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public override string ToString() => DisplayName;
}

public sealed class VirtualCableStatus
{
    public bool IsReady { get; set; }
    public string? RenderDeviceId { get; set; }
    public string? CaptureDeviceId { get; set; }
    public string RenderName { get; set; } = string.Empty;
    public string CaptureName { get; set; } = string.Empty;
    public string StatusText { get; set; } = "未检测到虚拟声卡";
    public string? InstallerPath { get; set; }
    public string PairKind { get; set; } = string.Empty;

    public static VirtualCableStatus NotReady { get; } = new() { StatusText = "未检测到虚拟声卡" };
}
