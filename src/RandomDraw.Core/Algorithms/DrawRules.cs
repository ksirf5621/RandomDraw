using RandomDraw.Core.Models;

namespace RandomDraw.Core.Algorithms;

/// <summary>
/// The single source of truth for draw limits and request validation.
/// </summary>
public static class DrawRules
{
    public const int DefaultMinimum = 1;
    public const int DefaultMaximum = 44;
    public const int DefaultCount = 1;

    /// <summary>
    /// Upper bound on an inclusive range. A full no-repeat round keeps one 32-bit
    /// slot per value, so this caps that working set at about 4 MB.
    /// </summary>
    public const int MaxRangeSize = 1_000_000;

    /// <summary>Upper bound on values returned by one request.</summary>
    public const int MaxDrawCount = 10_000;

    /// <summary>Inclusive range size computed without 32-bit overflow.</summary>
    public static long GetRangeSize(int minValue, int maxValue)
        => (long)maxValue - minValue + 1;

    /// <summary>
    /// Validates the request without touching any random source or session state.
    /// Returns <c>null</c> when the request is valid.
    /// </summary>
    public static DrawValidationError? Validate(DrawRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.MinValue > request.MaxValue)
        {
            return new DrawValidationError(DrawErrorCode.RangeReversed);
        }

        long rangeSize = GetRangeSize(request.MinValue, request.MaxValue);
        if (rangeSize > MaxRangeSize)
        {
            return new DrawValidationError(DrawErrorCode.RangeTooLarge, MaxRangeSize);
        }

        if (request.Count <= 0)
        {
            return new DrawValidationError(DrawErrorCode.CountNotPositive);
        }

        if (request.Count > MaxDrawCount)
        {
            return new DrawValidationError(DrawErrorCode.CountTooLarge, MaxDrawCount);
        }

        if (!Enum.IsDefined(request.Mode))
        {
            return new DrawValidationError(DrawErrorCode.InvalidMode);
        }

        if (request.Mode == DrawMode.WithoutReplacement && request.Count > rangeSize)
        {
            return new DrawValidationError(DrawErrorCode.CountExceedsRange, (int)rangeSize);
        }

        return null;
    }
}
