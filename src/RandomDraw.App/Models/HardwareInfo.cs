namespace RandomDraw_App.Models;

/// <summary>A read-only snapshot of the hardware that drives the automatic recommendation.</summary>
public sealed record HardwareInfo(
    string CpuName,
    int LogicalCores,
    ulong TotalMemoryBytes,
    string GpuName,
    string PrimaryDisplayName,
    string OsDescription,
    int ScreenWidth,
    int ScreenHeight,
    int Dpi,
    ulong? ReportedGpuMemoryBytes = null)
{
    public double MemoryGb => TotalMemoryBytes / 1073741824.0;

    public string CpuShortName
    {
        get
        {
            var comma = CpuName.IndexOf(',');
            return comma > 0 ? CpuName[..comma].Trim() : CpuName;
        }
    }

    public string CpuAndMemoryLine => $"{CpuShortName} · {LogicalCores} 线程 · {MemoryGb:0.#} GB 内存";

    public string GraphicsLine =>
        $"{GpuName} · {ScreenWidth}×{ScreenHeight} · {Dpi} DPI ({Dpi / 96.0:0.##}×)";
}
