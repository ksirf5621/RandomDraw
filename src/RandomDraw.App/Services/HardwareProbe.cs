using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using RandomDraw_App.Models;

namespace RandomDraw_App.Services;

/// <summary>Read-only hardware inventory used for the first-launch recommendation.</summary>
public static class HardwareProbe
{
    private const int SmCxScreen = 0;
    private const int SmCyScreen = 1;

    public static HardwareInfo Probe()
    {
        var cpuName = ReadCpuName();
        var logicalCores = Environment.ProcessorCount;
        var totalMemory = ReadTotalMemoryBytes();
        var (gpuName, displayName) = ReadPrimaryDisplayAdapter();
        var screenWidth = GetSystemMetrics(SmCxScreen);
        var screenHeight = GetSystemMetrics(SmCyScreen);
        var dpi = ReadSystemDpi();

        return new HardwareInfo(
            cpuName,
            logicalCores,
            totalMemory,
            gpuName,
            displayName,
            RuntimeInformation.OSDescription.Trim(),
            screenWidth > 0 ? screenWidth : 1920,
            screenHeight > 0 ? screenHeight : 1080,
            dpi,
            ReadReportedGpuMemory(gpuName));
    }

    private static string ReadCpuName()
    {
        try
        {
            var value = Registry.GetValue(
                @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
                "ProcessorNameString",
                null) as string;
            return string.IsNullOrWhiteSpace(value) ? "未知处理器" : value.Trim();
        }
        catch
        {
            return "未知处理器";
        }
    }

    private static ulong ReadTotalMemoryBytes()
    {
        try
        {
            var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            return GlobalMemoryStatusEx(ref status) ? status.TotalPhys : 0;
        }
        catch
        {
            return 0;
        }
    }

    private static (string GpuName, string DisplayName) ReadPrimaryDisplayAdapter()
    {
        string? primaryGpu = null;
        string? primaryDisplay = null;
        string? fallbackGpu = null;
        string? fallbackDisplay = null;

        try
        {
            for (uint index = 0; index < 32; index++)
            {
                var device = NewDisplayDevice();
                if (!EnumDisplayDevices(null, index, ref device, 0))
                {
                    break;
                }

                var name = (device.DeviceString ?? string.Empty).Trim('\0', ' ');
                if (name.Length == 0 || IsSoftwareAdapter(name))
                {
                    continue;
                }

                var attached = (device.StateFlags & 0x1) != 0;
                var primary = (device.StateFlags & 0x4) != 0;
                var display = (device.DeviceName ?? string.Empty).Trim('\0', ' ');

                if (primary)
                {
                    primaryGpu = name;
                    primaryDisplay = display;
                    break;
                }

                if (attached && fallbackGpu is null)
                {
                    fallbackGpu = name;
                    fallbackDisplay = display;
                }
            }
        }
        catch
        {
            // Fall through to the neutral fallback label.
        }

        var gpu = primaryGpu ?? fallbackGpu ?? "未知显示适配器";
        return (gpu, primaryDisplay ?? fallbackDisplay ?? string.Empty);
    }

    private static bool IsSoftwareAdapter(string name) =>
        name.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Microsoft Remote Display", StringComparison.OrdinalIgnoreCase)
        || name.Contains("GameViewer Virtual", StringComparison.OrdinalIgnoreCase);

    private static DISPLAY_DEVICE NewDisplayDevice() => new()
    {
        Size = Marshal.SizeOf<DISPLAY_DEVICE>(),
        DeviceName = string.Empty,
        DeviceString = string.Empty,
        DeviceId = string.Empty,
        DeviceKey = string.Empty,
    };

    private static int ReadSystemDpi()
    {
        try
        {
            var dpi = (int)GetDpiForSystem();
            return dpi > 0 ? dpi : 96;
        }
        catch
        {
            return 96;
        }
    }

    private static ulong? ReadReportedGpuMemory(string gpuName)
    {
        try
        {
            const string classKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
            using var root = Registry.LocalMachine.OpenSubKey(classKey);
            if (root is null)
            {
                return null;
            }

            foreach (var subKeyName in root.GetSubKeyNames())
            {
                using var subKey = root.OpenSubKey(subKeyName);
                if (subKey?.GetValue("DriverDesc") is not string description
                    || !string.Equals(description.Trim(), gpuName.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var raw = subKey.GetValue("HardwareInformation.qwMemorySize")
                    ?? subKey.GetValue("qwMemorySize")
                    ?? subKey.GetValue("HardwareInformation.MemorySize");
                var bytes = ToUlong(raw);
                if (bytes is > 0)
                {
                    return bytes;
                }
            }
        }
        catch
        {
            // Optional information; absence is fine.
        }

        return null;
    }

    private static ulong? ToUlong(object? value)
    {
        try
        {
            switch (value)
            {
                case byte[] bytes when bytes.Length >= 4:
                    ulong result = 0;
                    var count = Math.Min(8, bytes.Length);
                    for (var i = 0; i < count; i++)
                    {
                        result |= (ulong)bytes[i] << (8 * i);
                    }

                    return result;
                case null:
                    return null;
                default:
                    return Convert.ToUInt64(value, CultureInfo.InvariantCulture);
            }
        }
        catch
        {
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public int Size;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;

        public uint StateFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceId;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevices(
        string? device,
        uint deviceNumber,
        ref DISPLAY_DEVICE displayDevice,
        uint flags);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();
}
