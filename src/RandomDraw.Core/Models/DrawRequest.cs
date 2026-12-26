namespace RandomDraw.Core.Models;

/// <summary>
/// A validated-on-use description of one draw. It is plain data and never touches the UI.
/// </summary>
public sealed record DrawRequest(
    int MinValue,
    int MaxValue,
    int Count,
    DrawMode Mode = DrawMode.WithoutReplacement)
{
    public static DrawRequest Default => new(1, 44, 1, DrawMode.WithoutReplacement);
}
