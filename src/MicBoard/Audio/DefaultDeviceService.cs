using System.Runtime.InteropServices;

namespace MicBoard.Audio;

public static class DefaultDeviceService
{
    public static bool SetDefaultCapture(string deviceId, params int[] roles)
    {
        return SetDefault(deviceId, roles, "麦克风");
    }

    public static bool SetDefaultRender(string deviceId, params int[] roles)
    {
        return SetDefault(deviceId, roles, "播放设备");
    }

    private static bool SetDefault(string deviceId, int[] roles, string label)
    {
        if (string.IsNullOrWhiteSpace(deviceId)) return false;
        if (roles.Length == 0) roles = new[] { 0, 1, 2 }; // Console, Multimedia, Communications
        try
        {
            var policy = (IPolicyConfig)new PolicyConfigClient();
            foreach (var role in roles)
            {
                var hr = policy.SetDefaultEndpoint(deviceId, role);
                if (hr != 0)
                {
                    Log.Warn($"设置默认{label}失败 role={role} hr=0x{hr:X8}");
                    return false;
                }
            }
            Log.Info($"已将默认{label}设置为 {deviceId}");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error($"设置默认{label}异常", ex);
            return false;
        }
    }

    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, out IntPtr ppFormat);
        [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, out IntPtr ppFormat);
        [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName);
        [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pEndpointFormat, IntPtr mixFormat);
        [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, out long pmftDefaultPeriod, out long pmftMinimumPeriod);
        [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, ref long pmPeriod);
        [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, out IntPtr pMode);
        [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr mode);
        [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, ref IntPtr key, out IntPtr pv);
        [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, ref IntPtr key, ref IntPtr pv);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int role);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bVisible);
    }

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    private class PolicyConfigClient
    {
    }
}
