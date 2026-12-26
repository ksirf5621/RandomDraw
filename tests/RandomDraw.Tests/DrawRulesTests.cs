using RandomDraw.Core.Algorithms;
using RandomDraw.Core.Models;

namespace RandomDraw.Tests;

public class DrawRulesTests
{
    [Fact]
    public void Defaults_MatchTheProductBrief()
    {
        Assert.Equal(1, DrawRules.DefaultMinimum);
        Assert.Equal(44, DrawRules.DefaultMaximum);
        Assert.Equal(1, DrawRules.DefaultCount);

        DrawRequest request = DrawRequest.Default;
        Assert.Equal(1, request.MinValue);
        Assert.Equal(44, request.MaxValue);
        Assert.Equal(1, request.Count);
        Assert.Equal(DrawMode.WithoutReplacement, request.Mode);
        Assert.Null(DrawRules.Validate(request));
        Assert.Equal(44, DrawRules.GetRangeSize(request.MinValue, request.MaxValue));
    }

    [Fact]
    public void SingletonsAndSingleValueRanges_AreValid()
    {
        Assert.Null(DrawRules.Validate(new DrawRequest(7, 7, 1)));
        Assert.Null(DrawRules.Validate(new DrawRequest(7, 7, 1, DrawMode.AllowDuplicates)));
        Assert.Null(DrawRules.Validate(new DrawRequest(7, 7, 100, DrawMode.AllowDuplicates)));
    }

    [Fact]
    public void ReversedRange_ReturnsRangeReversed()
    {
        DrawValidationError? error = DrawRules.Validate(new DrawRequest(20, 19, 1));

        Assert.NotNull(error);
        Assert.Equal(DrawErrorCode.RangeReversed, error.Code);
    }

    [Fact]
    public void RangeAtCap_IsValid_AndOneValueBeyondCap_IsRejected()
    {
        Assert.Equal(1_000_000, DrawRules.MaxRangeSize);
        Assert.Null(DrawRules.Validate(new DrawRequest(1, 1_000_000, 1)));
        Assert.Null(DrawRules.Validate(new DrawRequest(-500_000, 499_999, 10)));

        DrawValidationError? error = DrawRules.Validate(new DrawRequest(0, 1_000_000, 1));
        Assert.NotNull(error);
        Assert.Equal(DrawErrorCode.RangeTooLarge, error.Code);
        Assert.Equal(DrawRules.MaxRangeSize, error.Available);
    }

    [Fact]
    public void FullInt32Span_IsRejectedWithoutOverflow()
    {
        DrawValidationError? error = DrawRules.Validate(
            new DrawRequest(int.MinValue, int.MaxValue, 1));

        Assert.NotNull(error);
        Assert.Equal(DrawErrorCode.RangeTooLarge, error.Code);
        Assert.Equal(4_294_967_296L, DrawRules.GetRangeSize(int.MinValue, int.MaxValue));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void NonPositiveCount_IsRejected(int count)
    {
        DrawValidationError? error = DrawRules.Validate(new DrawRequest(1, 10, count));

        Assert.NotNull(error);
        Assert.Equal(DrawErrorCode.CountNotPositive, error.Code);
    }

    [Fact]
    public void CountBeyondCap_IsRejected_WithCapAvailable()
    {
        Assert.Equal(10_000, DrawRules.MaxDrawCount);
        Assert.Null(DrawRules.Validate(new DrawRequest(1, 2, 10_000, DrawMode.AllowDuplicates)));

        DrawValidationError? error = DrawRules.Validate(
            new DrawRequest(1, 2, 10_001, DrawMode.AllowDuplicates));
        Assert.NotNull(error);
        Assert.Equal(DrawErrorCode.CountTooLarge, error.Code);
        Assert.Equal(DrawRules.MaxDrawCount, error.Available);
    }

    [Fact]
    public void NoRepeatCountLargerThanRange_IsRejected_ButRepeatModeAllowsIt()
    {
        DrawValidationError? error = DrawRules.Validate(
            new DrawRequest(4, 9, 7, DrawMode.WithoutReplacement));
        Assert.NotNull(error);
        Assert.Equal(DrawErrorCode.CountExceedsRange, error.Code);
        Assert.Equal(6, error.Available);

        Assert.Null(DrawRules.Validate(new DrawRequest(4, 9, 7, DrawMode.AllowDuplicates)));
        Assert.Null(DrawRules.Validate(new DrawRequest(4, 9, 6, DrawMode.WithoutReplacement)));
    }

    [Fact]
    public void UndefinedMode_IsRejected()
    {
        DrawValidationError? error = DrawRules.Validate(
            new DrawRequest(1, 10, 1, (DrawMode)99));

        Assert.NotNull(error);
        Assert.Equal(DrawErrorCode.InvalidMode, error.Code);
    }

    [Fact]
    public void RangesNearInt32Limits_KeepTheirValues()
    {
        Assert.Null(DrawRules.Validate(new DrawRequest(int.MinValue, int.MinValue + 9, 2)));
        Assert.Null(DrawRules.Validate(new DrawRequest(int.MaxValue - 9, int.MaxValue, 2)));
        Assert.Equal(10, DrawRules.GetRangeSize(int.MinValue, int.MinValue + 9));
        Assert.Equal(10, DrawRules.GetRangeSize(int.MaxValue - 9, int.MaxValue));
    }
}
