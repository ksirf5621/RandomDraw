namespace RandomDraw.Core.Models;

/// <summary>
/// Controls whether values may be drawn again.
/// </summary>
public enum DrawMode
{
    /// <summary>
    /// A value is removed from the round's pool when it is drawn. Values never repeat
    /// within a draw or across draws until <see cref="Random.RandomDrawSession.Reset"/>.
    /// </summary>
    WithoutReplacement,

    /// <summary>
    /// Every value is chosen independently, so values may repeat within and across draws.
    /// </summary>
    AllowDuplicates,
}
