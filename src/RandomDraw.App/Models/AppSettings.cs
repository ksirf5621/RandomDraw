namespace RandomDraw_App.Models;

public sealed class AppSettings
{
    public QualityPreference QualityPreference { get; set; } = QualityPreference.Auto;

    public bool ReduceMotion { get; set; }
}
