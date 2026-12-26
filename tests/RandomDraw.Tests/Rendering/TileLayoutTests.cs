using RandomDraw.Rendering;

namespace RandomDraw.Tests;

public sealed class TileLayoutTests
{
    [Theory]
    [InlineData(1440, 900, 44)]
    [InlineData(1280, 720, 44)]
    [InlineData(1280, 680, 44)]
    [InlineData(1920, 1040, 44)]
    [InlineData(960, 520, 44)]
    [InlineData(760, 400, 1)]
    [InlineData(900, 600, 5)]
    [InlineData(900, 600, 11)]
    [InlineData(900, 600, 12)]
    [InlineData(900, 600, 23)]
    [InlineData(900, 600, 34)]
    [InlineData(900, 320, 44)]
    public void Calculate_StaysInsideCanvas_PreservesAspect_AndSeparatesEveryTile(float width, float height, int count)
    {
        TileLayout layout = TileLayout.Calculate(width, height, count);

        Assert.Equal(count, layout.TileCount);
        Assert.Equal(11, TileLayout.Columns);
        Assert.Equal((count + 10) / 11, layout.Rows);
        Assert.InRange(layout.Rows, 1, 4);
        Assert.Equal((double)TileLayout.TileAspect, layout.TileWidth / layout.TileHeight, 3);
        Assert.True(layout.TileWidth > 0);
        Assert.True(layout.TileHeight > 0);
        Assert.InRange(layout.Chassis.X, -0.01f, width + 0.01f);
        Assert.InRange(layout.Chassis.Y, -0.01f, height + 0.01f);
        Assert.True(layout.Chassis.Right <= width + 0.01f);
        Assert.True(layout.Chassis.Bottom <= height + 0.01f);
        Assert.True(layout.Grid.X >= layout.Chassis.X - 0.01f);
        Assert.True(layout.Grid.Y >= layout.Chassis.Y - 0.01f);
        Assert.True(layout.Grid.Right <= layout.Chassis.Right + 0.01f);
        Assert.True(layout.Grid.Bottom <= layout.Chassis.Bottom + 0.01f);
        Assert.InRange(layout.TileCornerRadius, 3f, 5.5f);

        for (int i = 0; i < count; i++)
        {
            LayoutRect tile = layout.GetTileRect(i);
            Assert.True(tile.X >= layout.Grid.X - 0.01f);
            Assert.True(tile.Y >= layout.Grid.Y - 0.01f);
            Assert.True(tile.Right <= layout.Grid.Right + 0.01f);
            Assert.True(tile.Bottom <= layout.Grid.Bottom + 0.01f);
            Assert.True(tile.Width > 0 && tile.Height > 0);

            for (int j = i + 1; j < count; j++)
            {
                LayoutRect other = layout.GetTileRect(j);
                bool separated =
                    tile.Right <= other.X + 0.01f ||
                    other.Right <= tile.X + 0.01f ||
                    tile.Bottom <= other.Y + 0.01f ||
                    other.Bottom <= tile.Y + 0.01f;
                Assert.True(separated, $"Tiles {i} and {j} overlap.");
            }
        }
    }

    [Fact]
    public void TileOrigins_AdvanceByTheMeasuredGaps()
    {
        TileLayout layout = TileLayout.Calculate(900, 600, 44);

        for (int i = 0; i < 43; i++)
        {
            var current = layout.GetTileOrigin(i);
            var next = layout.GetTileOrigin(i + 1);
            if (layout.ColumnOf(i) == 10)
            {
                Assert.Equal(layout.Grid.X, next.X, 3);
                Assert.Equal(current.Y + layout.TileHeight + layout.VerticalGap, next.Y, 3);
            }
            else
            {
                Assert.Equal(current.X + layout.TileWidth + layout.HorizontalGap, next.X, 3);
                Assert.Equal(current.Y, next.Y, 3);
            }
        }
    }

    [Fact]
    public void EmptyBays_ContinueTheLastRowGrid()
    {
        TileLayout layout = TileLayout.Calculate(900, 600, 5);

        Assert.Equal(6, layout.EmptyBaysInLastRow);
        var firstEmpty = layout.GetEmptyBayOrigin(0);
        var lastEmpty = layout.GetEmptyBayOrigin(5);
        var fifth = layout.GetTileOrigin(4);

        Assert.Equal(fifth.X + layout.TileWidth + layout.HorizontalGap, firstEmpty.X, 3);
        Assert.Equal(fifth.Y, firstEmpty.Y, 3);
        Assert.Equal(layout.Grid.X + 10 * (layout.TileWidth + layout.HorizontalGap), lastEmpty.X, 3);
        Assert.Throws<ArgumentOutOfRangeException>(() => layout.GetEmptyBayOrigin(6));
        Assert.Throws<ArgumentOutOfRangeException>(() => layout.GetEmptyBayOrigin(-1));

        TileLayout twoRows = TileLayout.Calculate(900, 600, 13);
        Assert.Equal(9, twoRows.EmptyBaysInLastRow);
        var expected = twoRows.GetEmptyBayOrigin(0);
        Assert.Equal(twoRows.Grid.X + 2 * (twoRows.TileWidth + twoRows.HorizontalGap), expected.X, 3);
        Assert.Equal(twoRows.Grid.Y + twoRows.TileHeight + twoRows.VerticalGap, expected.Y, 3);
    }

    [Fact]
    public void FullPlate_HasNoEmptyBays_AndInvalidIndicesThrow()
    {
        TileLayout full = TileLayout.Calculate(900, 600, 44);
        Assert.Equal(0, full.EmptyBaysInLastRow);
        Assert.Throws<ArgumentOutOfRangeException>(() => full.GetEmptyBayOrigin(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => full.GetTileOrigin(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => full.GetTileOrigin(44));
    }

    [Theory]
    [InlineData(0, 100, 44)]
    [InlineData(-10, 100, 44)]
    [InlineData(100, 100, 44)]
    [InlineData(float.NaN, 100, 44)]
    [InlineData(float.PositiveInfinity, 100, 44)]
    [InlineData(100, 0, 44)]
    [InlineData(100, float.NaN, 44)]
    [InlineData(100, 100, 0)]
    [InlineData(100, 100, 45)]
    [InlineData(100, 100, -1)]
    public void Calculate_RejectsInvalidCanvasOrCount(float width, float height, int count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TileLayout.Calculate(width, height, count));
    }

    [Fact]
    public void Tiles_AreHeightLimited_WhenTheCanvasIsShortAndWide()
    {
        TileLayout tallEnough = TileLayout.Calculate(1600, 900, 44);
        TileLayout shortCanvas = TileLayout.Calculate(1600, 300, 44);

        Assert.True(shortCanvas.TileWidth < tallEnough.TileWidth);
        Assert.True(shortCanvas.TileWidth < (1600f - 2 * 36f) / 11f);
        Assert.True(shortCanvas.Chassis.Right <= 1600.01f);
        Assert.True(shortCanvas.Chassis.Y >= 0);
        Assert.True(shortCanvas.Chassis.Bottom <= 300.01f);
    }
}
