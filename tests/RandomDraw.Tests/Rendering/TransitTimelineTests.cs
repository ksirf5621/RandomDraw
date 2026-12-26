using RandomDraw.Rendering;

namespace RandomDraw.Tests;

public sealed class TransitTimelineTests
{
    private static TransitTimeline Create(
        int min = 1,
        int max = 6,
        int[]? results = null,
        int[]? priorSelected = null,
        int[]? priorSpent = null,
        bool allowDuplicates = false,
        int seed = 1337)
    {
        return new TransitTimeline(
            min,
            max,
            results ?? new[] { 3, 5 },
            priorSelected ?? Array.Empty<int>(),
            priorSpent ?? Array.Empty<int>(),
            allowDuplicates,
            seed);
    }

    [Fact]
    public void Constructor_MapsTheFrozenResultToUniqueTileIndices()
    {
        TransitTimeline timeline = Create();

        Assert.Equal(6, timeline.TileCount);
        Assert.Equal(1, timeline.Rows);
        Assert.False(timeline.IsSparse);
        Assert.Equal(new[] { 2, 4 }, timeline.SelectedIndices);
        Assert.Equal(2, timeline.SelectedCount);
        Assert.Equal(1498, timeline.DurationMs, 3);
        Assert.Equal(timeline.DurationMs, timeline.RevealMs, 3);
        Assert.Equal(28, timeline.StaggerMs, 3);
        Assert.Equal(860, timeline.FocusStartForTile(2), 3);
        Assert.Equal(888, timeline.FocusStartForTile(4), 3);
    }

    [Fact]
    public void Constructor_DeduplicatesHitTiles_AndKeepsThemInResultOrder()
    {
        TransitTimeline duplicates = Create(results: new[] { 2, 2, 4, 2 }, allowDuplicates: true);
        Assert.Equal(new[] { 1, 3 }, duplicates.SelectedIndices);

        TransitTimeline negative = Create(min: -3, max: 3, results: new[] { 2, -3, 0, 2 });
        Assert.Equal(new[] { 5, 0, 3 }, negative.SelectedIndices);
        Assert.Equal(7, negative.TileCount);
    }

    [Fact]
    public void EveryTile_ShowsItsBaselineBeforeTheScan_AndSettlesAtReveal()
    {
        TransitTimeline timeline = Create(results: new[] { 3, 5 });

        for (int i = 0; i < timeline.TileCount; i++)
        {
            TileVisual start = timeline.GetTileVisual(i, 0);
            Assert.Equal(1 + i, start.Value);
            Assert.Equal(TileFaceStyle.Idle, start.FromStyle);
            Assert.Equal(TileFaceStyle.Idle, start.ToStyle);
            Assert.Equal(1f, start.FlipScaleY);
            Assert.Equal(0f, start.Lift);
            Assert.Equal(0f, start.TickAlpha);

            TileVisual settled = timeline.GetTileVisual(i, timeline.DurationMs);
            Assert.Equal(1 + i, settled.Value);
            Assert.Equal(1f, settled.FlipScaleY);
            bool selected = i == 2 || i == 4;
            Assert.Equal(selected ? TileFaceStyle.Selected : TileFaceStyle.Idle, settled.ToStyle);
            Assert.Equal(selected ? 1f : 0f, settled.Lift, 4);
            Assert.Equal(selected ? 1f : 0f, settled.TickAlpha, 4);
        }
    }

    [Fact]
    public void ScanWave_FlipsEveryTileToAPassingCandidate_ThenReturnsIt()
    {
        TransitTimeline timeline = Create(results: new[] { 3, 5 });

        for (int i = 0; i < timeline.TileCount; i++)
        {
            double arrival = timeline.ScanArrivalForColumn(i % 11);
            int baseline = 1 + i;

            TileVisual midFlip = timeline.GetTileVisual(i, arrival + 20);
            Assert.True(midFlip.Value.HasValue);
            Assert.NotEqual(baseline, midFlip.Value!.Value);
            Assert.InRange(midFlip.FlipScaleY, 0.015f, 0.05f);
            Assert.Equal(TileFaceStyle.Idle, midFlip.ToStyle);
            Assert.Equal(0f, midFlip.Lift);
            Assert.Equal(0f, midFlip.TickAlpha);

            TileVisual afterWave = timeline.GetTileVisual(i, arrival + 250);
            Assert.Equal(baseline, afterWave.Value);
            Assert.Equal(1f, afterWave.FlipScaleY);
            Assert.Equal(0f, afterWave.Lift);
        }
    }

    [Fact]
    public void HitTiles_FollowCandidateThenFixedValue_AndOnlyTheyLift()
    {
        TransitTimeline timeline = Create(results: new[] { 3, 5 });

        foreach (int tile in timeline.SelectedIndices)
        {
            double focus = timeline.FocusStartForTile(tile);
            double firstSwap = focus + 150 * 0.5;
            double secondSwap = focus + 150 + 40 + 220 * 0.5;
            int finalValue = 1 + tile;

            TileVisual beforeFocus = timeline.GetTileVisual(tile, focus - 1);
            Assert.Equal(1 + tile, beforeFocus.Value);
            Assert.Equal(0f, beforeFocus.Lift);

            TileVisual candidate = timeline.GetTileVisual(tile, firstSwap + 5);
            Assert.NotEqual(finalValue, candidate.Value);
            Assert.Equal(TileFaceStyle.Idle, candidate.ToStyle);

            TileVisual firstNarrow = timeline.GetTileVisual(tile, firstSwap);
            Assert.InRange(firstNarrow.FlipScaleY, 0.015f, 0.05f);

            TileVisual lifted = timeline.GetTileVisual(tile, firstSwap + 10);
            Assert.True(lifted.Lift > 0f);

            TileVisual aboutToLand = timeline.GetTileVisual(tile, secondSwap - 1);
            Assert.NotEqual(finalValue, aboutToLand.Value);

            TileVisual landed = timeline.GetTileVisual(tile, secondSwap);
            Assert.Equal(finalValue, landed.Value);
            Assert.Equal(TileFaceStyle.Selected, landed.FromStyle);
            Assert.Equal(TileFaceStyle.Selected, landed.ToStyle);
            Assert.Equal(1f, landed.StyleBlend);
            Assert.Equal(0f, landed.TickAlpha);
        }

        // The second flip reaches its narrow point at the midpoint of its 220 ms interval.
        int otherTile = 4;
        double otherFocus = timeline.FocusStartForTile(otherTile);
        double narrowPoint = otherFocus + 150 + 40 + 220 * 0.5;
        TileVisual narrow = timeline.GetTileVisual(otherTile, narrowPoint);
        Assert.Equal(1 + otherTile, narrow.Value);
        Assert.InRange(narrow.FlipScaleY, 0.015f, 0.05f);
    }

    [Fact]
    public void NonSelectedTiles_NeverLiftOrTurnPorcelain()
    {
        TransitTimeline timeline = Create(results: new[] { 3, 5 });

        foreach (int index in Enumerable.Range(0, timeline.TileCount))
        {
            if (index == 2 || index == 4)
            {
                continue;
            }

            foreach (double t in new[] { 0, 100, 220, 300, 410, 600, 860, 1000, 1250, timeline.DurationMs })
            {
                TileVisual visual = timeline.GetTileVisual(index, t);
                Assert.Equal(0f, visual.Lift);
                Assert.Equal(0f, visual.TickAlpha);
                Assert.Equal(TileFaceStyle.Idle, visual.ToStyle);
            }
        }
    }

    [Fact]
    public void PreviousReveal_RetiresBeforeTheScan_AndSpentTilesStayAshed()
    {
        TransitTimeline unique = Create(results: new[] { 4 }, priorSelected: new[] { 2 }, priorSpent: new[] { 5 });

        TileVisual priorAtStart = unique.GetTileVisual(2, 0);
        Assert.Equal(3, priorAtStart.Value);
        Assert.Equal(TileFaceStyle.Selected, priorAtStart.FromStyle);
        Assert.Equal(TileFaceStyle.Spent, priorAtStart.ToStyle);
        Assert.Equal(0f, priorAtStart.StyleBlend);
        Assert.Equal(1f, priorAtStart.Lift, 3);
        Assert.Equal(1f, priorAtStart.TickAlpha, 3);

        TileVisual priorMidway = unique.GetTileVisual(2, 90);
        Assert.InRange(priorMidway.StyleBlend, 0.1f, 0.9f);
        Assert.InRange(priorMidway.Lift, 0.1f, 0.9f);

        TileVisual priorRetired = unique.GetTileVisual(2, TransitTimeline.RetireMs);
        Assert.Equal(TileFaceStyle.Spent, priorRetired.ToStyle);
        Assert.Equal(1f, priorRetired.StyleBlend);
        Assert.Equal(0f, priorRetired.Lift);
        Assert.Equal(0f, priorRetired.TickAlpha);

        TileVisual alreadySpent = unique.GetTileVisual(5, 0);
        Assert.Equal(6, alreadySpent.Value);
        Assert.Equal(TileFaceStyle.Spent, alreadySpent.FromStyle);
        Assert.Equal(TileFaceStyle.Spent, alreadySpent.ToStyle);
        Assert.Equal(1f, alreadySpent.StyleBlend);
        Assert.Equal(0f, alreadySpent.Lift);

        TransitTimeline repeats = Create(results: new[] { 4 }, priorSelected: new[] { 2 }, allowDuplicates: true, seed: 11);
        TileVisual repeatedRetired = repeats.GetTileVisual(2, TransitTimeline.RetireMs);
        Assert.Equal(TileFaceStyle.Idle, repeatedRetired.ToStyle);
    }

    [Fact]
    public void TimeIsClamped_AndEvaluationIsPureAndRepeatable()
    {
        TransitTimeline timeline = Create(results: new[] { 3, 5 }, seed: 4242);
        double[] times = { 0, 119.5, 260, 410, 777.7, 900, 1200, timeline.DurationMs - 0.25, timeline.DurationMs, 5000 };

        TileVisual[][] firstPass = times.Select(t => Enumerable.Range(0, timeline.TileCount)
            .Select(i => timeline.GetTileVisual(i, t)).ToArray()).ToArray();
        TileVisual[][] secondPass = times.Reverse().Select(t => Enumerable.Range(0, timeline.TileCount)
            .Select(i => timeline.GetTileVisual(i, t)).ToArray()).Reverse().ToArray();

        for (int t = 0; t < times.Length; t++)
        {
            Assert.Equal(firstPass[t], secondPass[t]);
        }

        for (int i = 0; i < timeline.TileCount; i++)
        {
            Assert.Equal(timeline.GetTileVisual(i, 0), timeline.GetTileVisual(i, -100));
            Assert.Equal(timeline.GetTileVisual(i, 0), timeline.GetTileVisual(i, double.NaN));
            Assert.Equal(timeline.GetTileVisual(i, timeline.DurationMs), timeline.GetTileVisual(i, timeline.DurationMs + 1000));
        }
    }

    [Fact]
    public void CosmeticSeed_CannotChangeTheFinalValuesOrSettledVisuals()
    {
        TransitTimeline a = Create(results: new[] { 3, 5 }, seed: 1);
        TransitTimeline b = Create(results: new[] { 3, 5 }, seed: int.MaxValue);

        for (int i = 0; i < a.TileCount; i++)
        {
            TileVisual landedA = a.GetTileVisual(i, a.DurationMs);
            TileVisual landedB = b.GetTileVisual(i, b.DurationMs);
            Assert.Equal(landedA.Value, landedB.Value);
            Assert.Equal(landedA.FromStyle, landedB.FromStyle);
            Assert.Equal(landedA.ToStyle, landedB.ToStyle);
            Assert.Equal(landedA.StyleBlend, landedB.StyleBlend);
            Assert.Equal(landedA.FlipScaleY, landedB.FlipScaleY);
            Assert.Equal(landedA.Lift, landedB.Lift);
            Assert.Equal(landedA.TickAlpha, landedB.TickAlpha);
        }
    }

    [Fact]
    public void ScanRule_SweepsLinearlyOnce_WithFadeAtBothEnds()
    {
        TransitTimeline timeline = Create();

        Assert.False(timeline.GetScanRule(0).Visible);
        Assert.False(timeline.GetScanRule(TransitTimeline.ScanStartMs - 0.01).Visible);
        Assert.False(timeline.GetScanRule(TransitTimeline.ScanEndMs).Visible);
        Assert.False(timeline.GetScanRule(TransitTimeline.ScanEndMs + 100).Visible);

        ScanRule quarter = timeline.GetScanRule(315);
        ScanRule middle = timeline.GetScanRule((TransitTimeline.ScanStartMs + TransitTimeline.ScanEndMs) / 2);
        Assert.True(quarter.Visible);
        Assert.InRange(quarter.Opacity, 0.01f, 1f);
        Assert.True(middle.Visible);
        Assert.Equal(0.5f, middle.X, 4);
        Assert.Equal(1f, middle.Opacity, 4);
        Assert.True(middle.X > quarter.X);
        Assert.InRange(timeline.GetScanRule(596).Opacity, 0f, 0.2f);
    }

    [Fact]
    public void SparseRange_ShowsBlankBaysUntilLanding_ThenFirst44ResultsInOrder()
    {
        int[] results = Enumerable.Range(1, 50).ToArray();
        TransitTimeline timeline = Create(min: 1, max: 100, results: results);

        Assert.True(timeline.IsSparse);
        Assert.Equal(44, timeline.TileCount);
        Assert.Equal(44, timeline.SelectedCount);
        Assert.Equal(Enumerable.Range(0, 44), timeline.SelectedIndices);
        Assert.Equal(1680, timeline.DurationMs, 3);

        for (int i = 0; i < timeline.TileCount; i++)
        {
            TileVisual atStart = timeline.GetTileVisual(i, 0);
            Assert.Null(atStart.Value);
            Assert.Equal(TileFaceStyle.Idle, atStart.ToStyle);
            Assert.Equal(0f, atStart.Lift);
        }

        for (int i = 0; i < 44; i++)
        {
            TileVisual shown = timeline.GetTileVisual(i, timeline.DurationMs);
            Assert.Equal(i + 1, shown.Value);
            Assert.Equal(TileFaceStyle.Selected, shown.ToStyle);
            Assert.Equal(1f, shown.Lift, 3);
        }

        TransitTimeline single = Create(min: 1, max: 1_000_000, results: new[] { 777 });
        Assert.True(single.IsSparse);
        Assert.Equal(44, single.TileCount);
        Assert.Equal(new[] { 0 }, single.SelectedIndices);
        Assert.Equal(777, single.GetTileVisual(0, single.DurationMs).Value);
        Assert.Null(single.GetTileVisual(1, single.DurationMs).Value);
    }

    [Fact]
    public void DustMotes_AreBoundedDeterministic_AndOptional()
    {
        TransitTimeline a = Create(seed: 99);
        TransitTimeline b = Create(seed: 99);
        int visible = 0;

        for (int i = 0; i < TransitTimeline.DustMoteCount; i++)
        {
            bool okA = a.TryGetDustMote(i, 700, out float x, out float y, out float r, out float alpha);
            bool okB = b.TryGetDustMote(i, 700, out float x2, out float y2, out float r2, out float alpha2);
            Assert.Equal(okA, okB);
            if (okA)
            {
                visible++;
                Assert.InRange(x, 0.03f, 0.97f);
                Assert.InRange(y, 0.03f, 0.97f);
                Assert.InRange(r, 0.7f, 1.8f);
                Assert.InRange(alpha, 0f, 0.4f);
                Assert.Equal(x, x2);
                Assert.Equal(y, y2);
                Assert.Equal(r, r2);
                Assert.Equal(alpha, alpha2);
            }
        }

        Assert.True(visible > 0);
        Assert.False(a.TryGetDustMote(-1, 700, out _, out _, out _, out _));
        Assert.False(a.TryGetDustMote(TransitTimeline.DustMoteCount, 700, out _, out _, out _, out _));
        Assert.False(a.TryGetDustMote(0, -10, out _, out _, out _, out _));
    }

    [Fact]
    public void InvalidArguments_AreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(min: 5, max: 1, results: new[] { 3 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(min: 1, max: 1_000_001, results: new[] { 3 }));
        Assert.Throws<ArgumentException>(() => Create(results: Array.Empty<int>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(min: 3, max: 6, results: new[] { 2 }));
        Assert.Throws<ArgumentNullException>(() => new TransitTimeline(1, 6, null!, Array.Empty<int>(), Array.Empty<int>(), false, 1));

        TransitTimeline timeline = Create();
        Assert.Throws<ArgumentOutOfRangeException>(() => timeline.GetTileVisual(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => timeline.GetTileVisual(timeline.TileCount, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => timeline.FocusStartForRank(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => timeline.FocusStartForRank(timeline.SelectedCount));
        Assert.True(double.IsNaN(timeline.FocusStartForTile(0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => timeline.ScanArrivalForColumn(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => timeline.ScanArrivalForColumn(11));
    }
}
