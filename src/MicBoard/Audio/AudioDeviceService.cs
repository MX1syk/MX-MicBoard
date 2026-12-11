using System.Diagnostics;
using System.IO;
using NAudio.CoreAudioApi;
using MicBoard.Models;

namespace MicBoard.Audio;

public sealed class AudioDeviceService
{
    public IReadOnlyList<DeviceOption> GetRenderDevices()
        => Enumerate(DataFlow.Render);

    public IReadOnlyList<DeviceOption> GetCaptureDevices()
        => Enumerate(DataFlow.Capture);

    private static List<DeviceOption> Enumerate(DataFlow flow)
    {
        var result = new List<DeviceOption>();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            string? defaultId = null;
            try
            {
                defaultId = enumerator.GetDefaultAudioEndpoint(flow, Role.Multimedia).ID;
            }
            catch { }

            using var devices = enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active);
            foreach (var device in devices)
            {
                var name = device.FriendlyName;
                result.Add(new DeviceOption
                {
                    Id = device.ID,
                    Name = name,
                    IsVirtualCable = IsVirtualName(name),
                    IsDefault = string.Equals(device.ID, defaultId, StringComparison.OrdinalIgnoreCase)
                });
            }
        }
        catch (Exception ex)
        {
            Log.Error("枚举音频设备失败", ex);
        }
        return result
            .OrderByDescending(d => d.IsVirtualCable)
            .ThenByDescending(d => d.IsDefault)
            .ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public static bool IsVirtualName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var n = name.ToLowerInvariant();
        return n.Contains("cable input") || n.Contains("cable output") ||
               n.Contains("voicemeeter") || n.Contains("virtual cable") ||
               n.Contains("dubbing speaker") || n.Contains("dubbing microphone");
    }

    public VirtualCableStatus DetectVirtualCable()
    {
        var status = new VirtualCableStatus
        {
            InstallerPath = FindInstaller()
        };

        try
        {
            var render = GetRenderDevices();
            var capture = GetCaptureDevices();
            var cableIn = render.FirstOrDefault(d => d.Name.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase));
            var cableOut = capture.FirstOrDefault(d => d.Name.Contains("CABLE Output", StringComparison.OrdinalIgnoreCase));
            if (cableIn is not null && cableOut is not null)
            {
                status.IsReady = true;
                status.RenderDeviceId = cableIn.Id;
                status.CaptureDeviceId = cableOut.Id;
                status.RenderName = cableIn.Name;
                status.CaptureName = cableOut.Name;
                status.PairKind = "VB-CABLE";
                status.StatusText = "VB-CABLE 已就绪";
                return status;
            }

            var vmIn = render.FirstOrDefault(d => d.Name.Contains("VoiceMeeter Input", StringComparison.OrdinalIgnoreCase));
            var vmOut = capture.FirstOrDefault(d => d.Name.Contains("VoiceMeeter Output", StringComparison.OrdinalIgnoreCase));
            if (vmIn is not null && vmOut is not null)
            {
                status.IsReady = false;
                status.RenderDeviceId = vmIn.Id;
                status.CaptureDeviceId = vmOut.Id;
                status.RenderName = vmIn.Name;
                status.CaptureName = vmOut.Name;
                status.PairKind = "VoiceMeeter";
                status.StatusText = "检测到 VoiceMeeter，请启动 Voicemeeter 并确认 VAIO 路由";
                return status;
            }

            var dubIn = render.FirstOrDefault(d => d.Name.Contains("Dubbing Speaker", StringComparison.OrdinalIgnoreCase));
            var dubOut = capture.FirstOrDefault(d => d.Name.Contains("Dubbing Microphone", StringComparison.OrdinalIgnoreCase));
            if (dubIn is not null && dubOut is not null)
            {
                status.IsReady = false;
                status.RenderDeviceId = dubIn.Id;
                status.CaptureDeviceId = dubOut.Id;
                status.RenderName = dubIn.Name;
                status.CaptureName = dubOut.Name;
                status.PairKind = "Dubbing";
                status.StatusText = "检测到 Dubbing 虚拟设备，但驱动可能已失效（需要 Dubbing AI 运行）";
                return status;
            }
        }
        catch (Exception ex)
        {
            Log.Error("检测虚拟声卡失败", ex);
        }

        status.StatusText = "未检测到 VB-CABLE";
        return status;
    }

    public string? FindInstaller()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "tools", "VB-CABLE", "VBCABLE_Setup_x64.exe"),
            Path.Combine(AppContext.BaseDirectory, "tools", "VBCABLE46", "VBCABLE_Setup_x64.exe"),
            Path.Combine(AppContext.BaseDirectory, "tools", "VBCABLE_Setup_x64.exe"),
            Path.Combine(AppContext.BaseDirectory, "VBCABLE_Setup_x64.exe"),
            @"C:\Program Files\VB\CABLEVM\VBCABLE_Setup_x64.exe",
            @"C:\Program Files\VB\CABLE\VBCABLE_Setup_x64.exe",
            @"C:\Program Files\VB\Voicemeeter\VBCABLE_Setup_x64.exe",
            @"C:\Program Files (x86)\VB\Voicemeeter\VBCABLE_Setup_x64.exe"
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public IReadOnlyList<ProcessOption> GetAudioProcesses()
    {
        var result = new Dictionary<int, ProcessOption>();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
            foreach (var device in devices)
            {
                try
                {
                    var sessions = device.AudioSessionManager.Sessions;
                    for (var i = 0; i < sessions.Count; i++)
                    {
                        var session = sessions[i];
                        try
                        {
                            var pid = (int)session.GetProcessID;
                            if (pid <= 4 || pid == Environment.ProcessId || result.ContainsKey(pid)) continue;
                            Process process;
                            try { process = Process.GetProcessById(pid); }
                            catch { continue; }
                            var name = process.ProcessName;
                            var title = string.IsNullOrWhiteSpace(process.MainWindowTitle) ? name : process.MainWindowTitle;
                            var display = string.IsNullOrWhiteSpace(session.DisplayName) ? title : $"{title}  ·  {name}";
                            display = $"{display}  ·  PID {pid}";
                            result[pid] = new ProcessOption
                            {
                                ProcessId = pid,
                                ProcessName = name,
                                DisplayName = display
                            };
                        }
                        catch
                        {
                            // 某些系统会话无法读取
                        }
                    }
                }
                catch
                {
                    // 某个设备会话不可读时继续枚举下一个
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"枚举音频程序失败: {ex.Message}");
        }

        return result.Values.OrderBy(p => p.ProcessName, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public string? GetDeviceName(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDevice(id);
            return device.FriendlyName;
        }
        catch
        {
            return null;
        }
    }
}
