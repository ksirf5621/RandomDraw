using System.Numerics;

namespace RandomDraw.Rendering;

/// <summary>A rectangle in layout space (DIPs), independent of any UI framework.</summary>
public readonly record struct LayoutRect(float X, float Y, float Width, float Height)
{
    public float Left => X;
    public float Top => Y;
    public float Right => X + Width;
    public float Bottom => Y + Height;
}

/// <summary>
/// Measured geometry for the letterpress tray. The plate always has 11 columns; the number
/// of occupied rows follows the tile count (1–4). This is pure math so it can be unit-tested
/// without a display and shared by the renderer, hit geometry and telemetry.
/// </summary>
public readonly record struct TileLayout
{
    public const int Columns = 11;
    public const int MaxRows = 4;
    public const int MaxTileCount = Columns * MaxRows;
    public const float TileAspect = 74f / 98f; // width / height

    public int TileCount { get; init; }
    public int Rows { get; init; }
    public float CanvasWidth { get; init; }
    public float CanvasHeight { get; init; }
    public float TileWidth { get; init; }
    public float TileHeight { get; init; }
    public float HorizontalGap { get; init; }
    public float VerticalGap { get; init; }
    public float TileCornerRadius { get; init; }
    public LayoutRect Chassis { get; init; }
    public LayoutRect Grid { get; init; }

    public int TotalSlots => Rows * Columns;
    public int EmptyBaysInLastRow => Rows * Columns - TileCount;
    public int ColumnOf(int index) => index % Columns;
    public int RowOf(int index) => index / Columns;

    /// <summary>Top-left of a tile's baseline face (no lift, flip or scale applied).</summary>
    public Vector2 GetTileOrigin(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, TileCount);

        int column = index % Columns;
        int row = index / Columns;
        return new Vector2(
            Grid.X + column * (TileWidth + HorizontalGap),
            Grid.Y + row * (TileHeight + VerticalGap));
    }

    public LayoutRect GetTileRect(int index)
    {
        Vector2 origin = GetTileOrigin(index);
        return new LayoutRect(origin.X, origin.Y, TileWidth, TileHeight);
    }

    /// <summary>Origin of an unoccupied bay in the partially filled last row.</summary>
    public Vector2 GetEmptyBayOrigin(int offsetFromEnd)
    {
        if (offsetFromEnd < 0 || offsetFromEnd >= EmptyBaysInLastRow)
        {
            throw new ArgumentOutOfRangeException(nameof(offsetFromEnd));
        }

        int lastRowStart = (Rows - 1) * Columns;
        int highestOccupied = TileCount - 1;
        int bayIndex = highestOccupied + 1 + offsetFromEnd;
        if (bayIndex >= Rows * Columns)
        {
            throw new ArgumentOutOfRangeException(nameof(offsetFromEnd));
        }

        return GetSlotOrigin(bayIndex, lastRowStart);
    }

    private Vector2 GetSlotOrigin(int slotIndex, int rowStart)
    {
        int column = slotIndex - rowStart;
        int row = slotIndex / Columns;
        return new Vector2(
            Grid.X + column * (TileWidth + HorizontalGap),
            Grid.Y + row * (TileHeight + VerticalGap));
    }

    /// <summary>
    /// Computes a centered, top-biased tray with comfortable outer breathing room. Tiles are
    /// width-led with a height cap, preserving the 74:98 aspect so the plate never clips.
    /// </summary>
    public static TileLayout Calculate(float canvasWidth, float canvasHeight, int tileCount)
    {
        if (!(canvasWidth > 0) || !(canvasHeight > 0) ||
            float.IsNaN(canvasWidth) || float.IsNaN(canvasHeight) ||
            float.IsInfinity(canvasWidth) || float.IsInfinity(canvasHeight))
        {
            throw new ArgumentOutOfRangeException(nameof(canvasWidth), "Canvas size must be finite and positive.");
        }

        if (tileCount < 1 || tileCount > MaxTileCount)
        {
            throw new ArgumentOutOfRangeException(nameof(tileCount), $"Tile count must be 1..{MaxTileCount}.");
        }

        if (canvasWidth < 240f || canvasHeight < 160f)
        {
            throw new ArgumentOutOfRangeException(nameof(canvasWidth), "Canvas is too small for an 11-column plate.");
        }

        int rows = (tileCount + Columns - 1) / Columns;

        float marginX = Math.Clamp(canvasWidth * 0.030f, 14f, 36f);
        float outerReserveY = Math.Clamp(canvasHeight * 0.055f, 10f, 42f);
        float usableWidth = MathF.Max(120f, canvasWidth - marginX * 2f);
        float usableHeight = MathF.Max(120f, canvasHeight - outerReserveY * 2f);

        float padX = Math.Clamp(usableWidth * 0.026f, 12f, 26f);
        float padTop = Math.Clamp(usableHeight * 0.032f, 10f, 22f);
        float padBottom = padTop + Math.Clamp(usableHeight * 0.020f, 5f, 12f);
        float horizontalGap = Math.Clamp(usableWidth * 0.0125f, 6f, 12f);
        float verticalGap = horizontalGap * 1.22f;

        float widthLimited = (usableWidth - padX * 2f - (Columns - 1) * horizontalGap) / Columns;
        float heightLimited = (usableHeight - padTop - padBottom - (rows - 1) * verticalGap) / rows * TileAspect;
        float tileWidth = MathF.Max(18f, MathF.Min(widthLimited, heightLimited));
        float tileHeight = tileWidth / TileAspect;

        // Keep gaps in proportion when the height was the limiting dimension.
        if (tileWidth < widthLimited - 0.5f)
        {
            verticalGap = MathF.Max(4f, MathF.Min(verticalGap, tileHeight * 0.15f));
            horizontalGap = MathF.Max(4f, verticalGap / 1.22f);
        }

        float gridWidth = Columns * tileWidth + (Columns - 1) * horizontalGap;
        float gridHeight = rows * tileHeight + (rows - 1) * verticalGap;
        float chassisWidth = gridWidth + padX * 2f;
        float chassisHeight = gridHeight + padTop + padBottom;
        float chassisX = (canvasWidth - chassisWidth) / 2f;
        float chassisY = (canvasHeight - chassisHeight) * 0.47f;

        return new TileLayout
        {
            TileCount = tileCount,
            Rows = rows,
            CanvasWidth = canvasWidth,
            CanvasHeight = canvasHeight,
            TileWidth = tileWidth,
            TileHeight = tileHeight,
            HorizontalGap = horizontalGap,
            VerticalGap = verticalGap,
            TileCornerRadius = Math.Clamp(tileWidth * 0.060f, 3f, 5.5f),
            Chassis = new LayoutRect(chassisX, chassisY, chassisWidth, chassisHeight),
            Grid = new LayoutRect(chassisX + padX, chassisY + padTop, gridWidth, gridHeight),
        };
    }
}
