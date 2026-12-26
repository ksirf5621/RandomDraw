using System.Collections.Concurrent;
using RandomDraw.Core.Algorithms;
using RandomDraw.Core.Models;
using RandomDraw.Core.Random;

namespace RandomDraw.Tests;

public class RandomDrawSessionTests
{
    [Fact]
    public void ScriptedOffsets_ProveExactFisherYatesOrderAndContinuation()
    {
        var random = new SequenceRandomSource(1, 2, 1, 0);
        var session = new RandomDrawSession(random);
        var request = new DrawRequest(1, 4, 2, DrawMode.WithoutReplacement);

        DrawResult first = session.Draw(request);
        Assert.Equal(new[] { 2, 4 }, first.Values);
        Assert.Equal(2, first.RemainingAfter);
        Assert.Equal(2, random.CallCount);

        DrawResult second = session.Draw(request);
        Assert.Equal(new[] { 1, 3 }, second.Values);
        Assert.Equal(0, second.RemainingAfter);
        Assert.Equal(4, random.CallCount);
        Assert.Equal(4, first.Values.Length + second.Values.Length);
    }

    [Fact]
    public void ExhaustedRound_ThrowsWithoutRandomCall_ThenResetStartsFresh()
    {
        var random = new SequenceRandomSource(1, 2, 1, 0, 0);
        var session = new RandomDrawSession(random);
        var request = new DrawRequest(1, 4, 2);
        session.Draw(request);
        session.Draw(request);

        DrawValidationException exhausted = Assert.Throws<DrawValidationException>(
            () => session.Draw(request));
        Assert.Equal(DrawErrorCode.InsufficientRemaining, exhausted.Error.Code);
        Assert.Equal(0, exhausted.Error.Available);
        Assert.Equal(4, random.CallCount);

        session.Reset();
        DrawResult afterReset = session.Draw(new DrawRequest(1, 4, 1));
        Assert.Equal(new[] { 1 }, afterReset.Values);
        Assert.Equal(3, afterReset.RemainingAfter);
        Assert.Equal(5, random.CallCount);
    }

    [Fact]
    public void RequestLargerThanRemaining_DoesNotPartiallyConsumeTheRound()
    {
        var random = new SequenceRandomSource(1, 2, 1, 0);
        var session = new RandomDrawSession(random);
        Assert.Equal(new[] { 2, 4 }, session.Draw(new DrawRequest(1, 4, 2)).Values);
        Assert.Equal(2, session.GetRemaining(new DrawRequest(1, 4, 1)));

        var tooMany = new DrawRequest(1, 4, 3);
        DrawValidationException error = Assert.Throws<DrawValidationException>(() => session.Draw(tooMany));
        Assert.Equal(DrawErrorCode.InsufficientRemaining, error.Error.Code);
        Assert.Equal(2, error.Error.Available);
        Assert.Equal(2, random.CallCount);
        Assert.Equal(2, session.GetRemaining(new DrawRequest(1, 4, 1)));

        DrawResult lastTwo = session.Draw(new DrawRequest(1, 4, 2));
        Assert.Equal(new[] { 1, 3 }, lastTwo.Values);
        Assert.Equal(0, lastTwo.RemainingAfter);
    }

    [Fact]
    public void FullDefaultRange_AcrossSingleDraws_NeverRepeatsUntilReset()
    {
        var session = new RandomDrawSession();
        var seen = new HashSet<int>();
        var request = new DrawRequest(DrawRules.DefaultMinimum, DrawRules.DefaultMaximum, 1);

        for (int i = 0; i < 44; i++)
        {
            DrawResult result = session.Draw(request);
            int value = Assert.Single(result.Values);
            Assert.InRange(value, 1, 44);
            Assert.True(seen.Add(value), $"Value {value} was drawn twice before reset.");
            Assert.Equal(43 - i, result.RemainingAfter);
        }

        Assert.Equal(44, seen.Count);
        Assert.Equal(Enumerable.Range(1, 44), seen.OrderBy(value => value));
        Assert.Equal(0, session.GetRemaining(request));

        DrawValidationException exhausted = Assert.Throws<DrawValidationException>(
            () => session.Draw(request));
        Assert.Equal(DrawErrorCode.InsufficientRemaining, exhausted.Error.Code);
        Assert.Equal(0, exhausted.Error.Available);

        session.Reset();
        Assert.Equal(44, session.GetRemaining(request));
        DrawResult nextRound = session.Draw(request);
        Assert.Single(nextRound.Values);
        Assert.Equal(43, nextRound.RemainingAfter);
    }

    [Fact]
    public void DrawingWholeRange_ReturnsEveryValueOnce_AndReportsZeroRemaining()
    {
        var session = new RandomDrawSession();
        DrawResult result = session.Draw(new DrawRequest(1, 44, 44));

        Assert.Equal(44, result.Values.Length);
        Assert.Equal(Enumerable.Range(1, 44), result.Values.OrderBy(value => value));
        Assert.Equal(0, result.RemainingAfter);
        Assert.Equal(0, session.GetRemaining(new DrawRequest(1, 44, 44)));
    }

    [Fact]
    public void ChangingRange_StartsFreshRound_AndGetRemainingReflectsIt()
    {
        var random = new SequenceRandomSource(1, 2, 1, 1, 0);
        var session = new RandomDrawSession(random);
        var firstRange = new DrawRequest(1, 4, 2);
        Assert.Equal(4, session.GetRemaining(firstRange));
        Assert.Equal(2, session.Draw(firstRange).RemainingAfter);
        Assert.Equal(2, session.GetRemaining(firstRange));
        Assert.Equal(3, session.GetRemaining(new DrawRequest(5, 7, 2)));

        DrawResult newRange = session.Draw(new DrawRequest(5, 7, 2));
        Assert.Equal(new[] { 6, 7 }, newRange.Values);
        Assert.Equal(1, newRange.RemainingAfter);
        Assert.Equal(1, session.GetRemaining(new DrawRequest(5, 7, 1)));

        DrawResult backToFirst = session.Draw(new DrawRequest(1, 4, 1));
        Assert.Equal(new[] { 1 }, backToFirst.Values);
        Assert.Equal(3, backToFirst.RemainingAfter);
    }

    [Fact]
    public void ChangingCount_DoesNotResetTheRound()
    {
        var session = new RandomDrawSession();
        DrawResult first = session.Draw(new DrawRequest(1, 10, 3));
        DrawResult second = session.Draw(new DrawRequest(1, 10, 2));

        Assert.Equal(7, first.RemainingAfter);
        Assert.Equal(5, second.RemainingAfter);
        Assert.Equal(5, first.Values.Concat(second.Values).Distinct().Count());
    }

    [Fact]
    public void AllowDuplicates_UsesFullRangeForEveryValue_AndDropsStalePool()
    {
        // 13 offsets: 5 repeat draws, 3 for unique [1,2,3], 1 for the post-reset draw,
        // 1 for the repeat-allowed draw that clears the pool, then 3 for a fresh round.
        var random = new SequenceRandomSource(0, 2, 2, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0);
        var session = new RandomDrawSession(random);
        var repeatsRequest = new DrawRequest(-1, 1, 5, DrawMode.AllowDuplicates);
        Assert.Null(session.GetRemaining(repeatsRequest));

        DrawResult repeats = session.Draw(repeatsRequest);
        Assert.Equal(new[] { -1, 1, 1, 0, -1 }, repeats.Values);
        Assert.Null(repeats.RemainingAfter);
        Assert.Equal(3, repeats.Values.Distinct().Count());
        Assert.Equal(5, random.CallCount);

        DrawResult unique = session.Draw(new DrawRequest(1, 3, 3, DrawMode.WithoutReplacement));
        Assert.Equal(new[] { 1, 2, 3 }, unique.Values);
        Assert.Equal(0, unique.RemainingAfter);
        Assert.Equal(8, random.CallCount);

        session.Reset();
        DrawResult afterReset = session.Draw(new DrawRequest(1, 3, 1));
        Assert.Equal(new[] { 2 }, afterReset.Values);
        Assert.Equal(2, afterReset.RemainingAfter);
        Assert.Equal(9, random.CallCount);

        // A duplicate-allowed draw clears no-repeat progress; switching back starts over.
        DrawResult repeatMidRound = session.Draw(new DrawRequest(1, 3, 1, DrawMode.AllowDuplicates));
        Assert.Equal(new[] { 1 }, repeatMidRound.Values);
        Assert.Null(repeatMidRound.RemainingAfter);
        Assert.Equal(10, random.CallCount);

        DrawResult freshRound = session.Draw(new DrawRequest(1, 3, 3));
        Assert.Equal(new[] { 1, 2, 3 }, freshRound.Values);
        Assert.Equal(0, freshRound.RemainingAfter);
        Assert.Equal(13, random.CallCount);
    }

    [Fact]
    public void AllowDuplicates_CanRepeatWithinOneLargeRequest()
    {
        var session = new RandomDrawSession();
        DrawResult result = session.Draw(new DrawRequest(1, 3, 30, DrawMode.AllowDuplicates));

        Assert.Equal(30, result.Values.Length);
        Assert.All(result.Values, value => Assert.InRange(value, 1, 3));
        Assert.True(result.Values.Distinct().Count() < result.Values.Length);
        Assert.Null(result.RemainingAfter);
    }

    [Fact]
    public void AllowDuplicates_AtCountCap_Works()
    {
        DrawResult result = new RandomDrawSession().Draw(
            new DrawRequest(1, 2, DrawRules.MaxDrawCount, DrawMode.AllowDuplicates));

        Assert.Equal(DrawRules.MaxDrawCount, result.Values.Length);
        Assert.All(result.Values, value => Assert.InRange(value, 1, 2));
    }

    [Fact]
    public void LargeRanges_AreSampledWithoutDuplicatesInsideAndAcrossDraws()
    {
        var session = new RandomDrawSession();
        var first = new DrawRequest(1, 1_000_000, 10);

        DrawResult result = session.Draw(first);
        Assert.Equal(10, result.Values.Length);
        Assert.Equal(10, result.Values.Distinct().Count());
        Assert.All(result.Values, value => Assert.InRange(value, 1, 1_000_000));
        Assert.Equal(999_990, result.RemainingAfter);

        DrawResult second = session.Draw(new DrawRequest(1, 1_000_000, 10));
        Assert.Equal(20, result.Values.Concat(second.Values).Distinct().Count());
        Assert.Equal(999_980, second.RemainingAfter);

        DrawResult negative = new RandomDrawSession().Draw(new DrawRequest(-500_000, 499_999, 5));
        Assert.Equal(5, negative.Values.Distinct().Count());
        Assert.All(negative.Values, value => Assert.InRange(value, -500_000, 499_999));
    }

    [Fact]
    public void ExtremeInt32Ranges_MapWithoutOverflow()
    {
        var low = new RandomDrawSession().Draw(
            new DrawRequest(int.MinValue, int.MinValue + 9, 10, DrawMode.WithoutReplacement));
        Assert.Equal(10, low.Values.Length);
        Assert.Equal(
            Enumerable.Range(0, 10).Select(offset => int.MinValue + offset),
            low.Values.OrderBy(value => value));

        var high = new RandomDrawSession().Draw(
            new DrawRequest(int.MaxValue - 9, int.MaxValue, 10, DrawMode.WithoutReplacement));
        Assert.Equal(10, high.Values.Length);
        Assert.Equal(int.MaxValue, high.Values.Max());
        Assert.All(high.Values, value => Assert.True(value >= int.MaxValue - 9));
    }

    [Fact]
    public void InvalidRequests_ThrowStructuredErrors_AndDoNotTouchTheRandomSource()
    {
        var random = new SequenceRandomSource();
        var session = new RandomDrawSession(random);

        var error = Assert.Throws<DrawValidationException>(
            () => session.Draw(new DrawRequest(10, 1, 1)));
        Assert.Equal(DrawErrorCode.RangeReversed, error.Error.Code);
        Assert.Equal(0, random.CallCount);

        DrawValidationException getRemaining = Assert.Throws<DrawValidationException>(
            () => session.GetRemaining(new DrawRequest(1, 10, 0)));
        Assert.Equal(DrawErrorCode.CountNotPositive, getRemaining.Error.Code);
        Assert.Equal(0, random.CallCount);
    }

    [Fact]
    public void UndefinedRandomSourceResult_FailsLoudly()
    {
        var session = new RandomDrawSession(new OutOfRangeRandomSource());

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => session.Draw(new DrawRequest(1, 4, 1)));
        Assert.Contains("outside the requested range", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConcurrentSingleDraws_ConsumeEachValueExactlyOnce()
    {
        var session = new RandomDrawSession();
        var seen = new ConcurrentBag<int>();

        Parallel.For(0, 44, _ =>
        {
            DrawResult result = session.Draw(new DrawRequest(1, 44, 1));
            seen.Add(Assert.Single(result.Values));
        });

        Assert.Equal(Enumerable.Range(1, 44), seen.OrderBy(value => value));
        Assert.Equal(0, session.GetRemaining(new DrawRequest(1, 44, 1)));
    }
}
