namespace RandomDraw.Core.Models;

/// <summary>
/// Stable, UI-agnostic reason codes. The app layer maps these to localised copy.
/// </summary>
public enum DrawErrorCode
{
    /// <summary>The minimum is greater than the maximum, so the range is empty.</summary>
    RangeReversed,

    /// <summary>The inclusive range is larger than <see cref="Algorithms.DrawRules.MaxRangeSize"/>.</summary>
    RangeTooLarge,

    /// <summary>The requested count is zero or negative.</summary>
    CountNotPositive,

    /// <summary>The requested count exceeds <see cref="Algorithms.DrawRules.MaxDrawCount"/>.</summary>
    CountTooLarge,

    /// <summary>Without replacement, the requested count exceeds the range size.</summary>
    CountExceedsRange,

    /// <summary>The draw mode is not a defined <see cref="DrawMode"/> value.</summary>
    InvalidMode,

    /// <summary>The round's pool has fewer values left than this draw needs.</summary>
    InsufficientRemaining,
}
