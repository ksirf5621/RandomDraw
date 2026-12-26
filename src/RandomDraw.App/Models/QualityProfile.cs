namespace RandomDraw_App.Models;

/// <summary>The four user-visible quality tiers required by the product brief.</summary>
public enum QualityTier
{
    Lite = 0,
    Balanced = 1,
    High = 2,
    Ultra = 3,
}

/// <summary>Persisted preference. Auto resolves to a recommended concrete tier.</summary>
public enum QualityPreference
{
    Auto = 0,
    Lite = 1,
    Balanced = 2,
    High = 3,
    Ultra = 4,
}

public sealed record QualityProfile(
    QualityTier Tier,
    string Name,
    string EnglishName,
    string Summary,
    int FpsCap,
    bool UsesRealtimeBlur,
    bool UsesSpecularSheen,
    bool UsesDust,
    int ShadowLayers,
    float ShadowStrength)
{
    public string DisplayName => $"{Name} · {EnglishName}";
}

public static class QualityProfiles
{
    public static readonly QualityProfile Lite = new(
        QualityTier.Lite, "轻量", "Lite",
        "静态表面 · 简化阴影 · 30 fps 帧节拍上限",
        30, false, false, false, 2, 0.72f);

    public static readonly QualityProfile Balanced = new(
        QualityTier.Balanced, "均衡", "Balanced",
        "静态分层玻璃 · 完整核心动画 · 60 fps 目标",
        60, false, false, false, 3, 0.90f);

    public static readonly QualityProfile High = new(
        QualityTier.High, "高画质", "High",
        "实时玻璃模糊 · 柔化阴影 · 光扫",
        60, true, true, false, 4, 1.00f);

    public static readonly QualityProfile Ultra = new(
        QualityTier.Ultra, "极致", "Ultra",
        "实时玻璃模糊 · 光尘 · 最柔和的阴影",
        60, true, true, true, 5, 1.12f);

    public static IReadOnlyList<QualityProfile> All { get; } = new[] { Lite, Balanced, High, Ultra };

    public static QualityProfile FromTier(QualityTier tier) => tier switch
    {
        QualityTier.Lite => Lite,
        QualityTier.Balanced => Balanced,
        QualityTier.High => High,
        QualityTier.Ultra => Ultra,
        _ => Balanced,
    };

    public static QualityTier ToTier(QualityPreference preference) => preference switch
    {
        QualityPreference.Lite => QualityTier.Lite,
        QualityPreference.Balanced => QualityTier.Balanced,
        QualityPreference.High => QualityTier.High,
        QualityPreference.Ultra => QualityTier.Ultra,
        _ => throw new ArgumentOutOfRangeException(nameof(preference)),
    };

    public static QualityPreference ToPreference(QualityTier tier) => tier switch
    {
        QualityTier.Lite => QualityPreference.Lite,
        QualityTier.Balanced => QualityPreference.Balanced,
        QualityTier.High => QualityPreference.High,
        QualityTier.Ultra => QualityPreference.Ultra,
        _ => QualityPreference.Balanced,
    };

    /// <summary>
    /// Conservative first-launch recommendation from hardware only. Runtime cadence sampling
    /// starts from this tier and may step down once or twice during a draw if frames are late.
    /// </summary>
    public static QualityTier Recommend(HardwareInfo hardware)
    {
        const ulong balancedMemory = 7_000_000_000UL;
        const ulong highMemory = 15_000_000_000UL;

        if (hardware.LogicalCores < 4 || hardware.TotalMemoryBytes < balancedMemory)
        {
            return QualityTier.Lite;
        }

        if (hardware.LogicalCores >= 8 && hardware.TotalMemoryBytes >= highMemory)
        {
            return IsDiscreteGpu(hardware.GpuName) ? QualityTier.Ultra : QualityTier.High;
        }

        return QualityTier.Balanced;
    }

    private static bool IsDiscreteGpu(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        return name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)
            || name.Contains("GeForce", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Radeon RX", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Radeon Pro", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Intel(R) Arc", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Intel Arc", StringComparison.OrdinalIgnoreCase);
    }
}
