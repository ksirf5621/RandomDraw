using System.Globalization;
using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Text;
using RandomDraw.Rendering;
using RandomDraw_App.Models;
using Windows.Foundation;
using Windows.UI;

namespace RandomDraw_App.Rendering;

/// <summary>
/// Draws the letterpress tray and every tile on one Win2D canvas. All geometry comes from
/// <see cref="TileLayout"/> and all motion comes from <see cref="TransitTimeline"/>; this class
/// only turns those immutable values into pixels. Brushes and text formats are cached per layout
/// and tier so the render loop does not allocate a new resource graph on every frame.
/// </summary>
public sealed class TilePlateRenderer : IDisposable
{
    private const float ChassisRadius = 10f;
    private const float LiftFraction = 0.085f;
    private const float DepthFraction = 0.045f;

    private QualityProfile _profile;
    private int _staticMin = 1;
    private int _staticMax = 44;
    private int[] _staticResult = Array.Empty<int>();
    private int[] _staticSpent = Array.Empty<int>();
    private readonly HashSet<int> _selectedSet = new();
    private readonly HashSet<int> _spentSet = new();

    private TransitTimeline? _timeline;
    private double _timelineMs;
    private bool _timelineActive;

    private TileLayout _layout;
    private bool _hasResources;
    private QualityTier _resourceTier = (QualityTier)(-1);
    private int _resourceMaxDigits = -1;

    private CanvasLinearGradientBrush[,]? _faceBrushes;
    private CanvasLinearGradientBrush[,]? _bodyBrushes;
    private CanvasLinearGradientBrush? _chassisBrush;
    private CanvasLinearGradientBrush? _coverSheenBrush;
    private CanvasTextFormat[] _textFormats = Array.Empty<CanvasTextFormat>();

    public TilePlateRenderer(QualityProfile profile)
    {
        _profile = profile;
        SetStatic(1, 44, Array.Empty<int>(), null);
    }

    public void SetProfile(QualityProfile profile)
    {
        _profile = profile;
    }

    /// <summary>
    /// Draws a resting state: revealed values stay lifted, earlier no-repeat values sit in ash,
    /// and a sparse range shows only the leading result bays. No animation clock is involved.
    /// </summary>
    public void SetStatic(int minValue, int maxValue, IReadOnlyCollection<int> spentValues, IReadOnlyList<int>? revealedValues)
    {
        _staticMin = minValue;
        _staticMax = Math.Max(minValue, maxValue);
        _staticResult = revealedValues is null ? Array.Empty<int>() : revealedValues.ToArray();
        _staticSpent = spentValues.Count == 0 ? Array.Empty<int>() : spentValues.ToArray();

        _selectedSet.Clear();
        foreach (int value in _staticResult)
        {
            _selectedSet.Add(value);
        }

        _spentSet.Clear();
        foreach (int value in _staticSpent)
        {
            if (!_selectedSet.Contains(value))
            {
                _spentSet.Add(value);
            }
        }

        _timeline = null;
        _timelineActive = false;
        _timelineMs = 0;
    }

    public void BeginTimeline(TransitTimeline timeline)
    {
        _timeline = timeline;
        _timelineActive = true;
        _timelineMs = 0;
    }

    public void SetTime(double timeMs)
    {
        _timelineMs = timeMs;
    }

    public void Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        CanvasDrawingSession ds = args.DrawingSession;
        ds.Clear(Color.FromArgb(0, 0, 0, 0));

        if (!TryGetLayout(sender, out TileLayout layout))
        {
            return;
        }

        int activeMax = _timelineActive && _timeline is not null ? _timeline.MaxValue : _staticMax;
        int maxDigits = Math.Max(2, Math.Max(Math.Abs(activeMax), Math.Abs(_staticMin)).ToString(CultureInfo.InvariantCulture).Length);
        EnsureResources(sender, layout, maxDigits);

        DrawChassis(ds, layout);
        DrawSlots(ds, layout, layout.TileCount);

        if (_timelineActive && _timeline is not null)
        {
            ScanRule rule = _timeline.GetScanRule(_timelineMs);
            if (rule.Visible && rule.Opacity > 0.001f)
            {
                DrawScanRule(ds, layout, rule);
            }
        }

        for (int index = 0; index < layout.TileCount; index++)
        {
            TileVisual visual = _timelineActive && _timeline is not null
                ? _timeline.GetTileVisual(index, _timelineMs)
                : GetStaticVisual(index);

            // Sparse trays have no value in bays the result did not land on. Those bays stay
            // recessed until a cosmetic passing candidate briefly crosses them.
            if (visual.Value is null &&
                visual.FromStyle == TileFaceStyle.Idle &&
                visual.ToStyle == TileFaceStyle.Idle &&
                visual.Lift <= 0.001f &&
                visual.TickAlpha <= 0.001f &&
                visual.FlipScaleY >= 0.999f)
            {
                continue;
            }

            DrawTile(ds, layout, index, visual);
        }

        if (_profile.UsesSpecularSheen && _coverSheenBrush is not null)
        {
            LayoutRect c = layout.Chassis;
            ds.FillRoundedRectangle(
                new Rect(c.X + 0.5f, c.Y + 0.5f, Math.Max(0, c.Width - 1f), Math.Max(0, c.Height - 1f)),
                ChassisRadius - 0.5f,
                ChassisRadius - 0.5f,
                _coverSheenBrush);
        }

        if (_profile.UsesDust && _timelineActive && _timeline is not null)
        {
            DrawDust(ds, layout);
        }
    }

    private bool TryGetLayout(CanvasControl sender, out TileLayout layout)
    {
        float width = (float)sender.Size.Width;
        float height = (float)sender.Size.Height;
        int count = _timelineActive && _timeline is not null
            ? _timeline.TileCount
            : Math.Clamp(_staticMax - _staticMin + 1, 1, TileLayout.MaxTileCount);

        try
        {
            layout = TileLayout.Calculate(width, height, count);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            layout = default;
            return false;
        }
    }

    private TileVisual GetStaticVisual(int index)
    {
        int rangeSize = _staticMax - _staticMin + 1;
        if (rangeSize > TileLayout.MaxTileCount)
        {
            if (index < Math.Min(_staticResult.Length, TileLayout.MaxTileCount))
            {
                return new TileVisual(_staticResult[index], TileFaceStyle.Selected, TileFaceStyle.Selected, 1f, 1f, 1f, 1f);
            }

            return new TileVisual(null, TileFaceStyle.Idle, TileFaceStyle.Idle, 1f, 1f, 0f, 0f);
        }

        int value = _staticMin + index;
        TileFaceStyle style = _selectedSet.Contains(value)
            ? TileFaceStyle.Selected
            : _spentSet.Contains(value)
                ? TileFaceStyle.Spent
                : TileFaceStyle.Idle;
        bool selected = style == TileFaceStyle.Selected;
        return new TileVisual(value, style, style, 1f, 1f, selected ? 1f : 0f, selected ? 1f : 0f);
    }

    private void DrawChassis(CanvasDrawingSession ds, TileLayout layout)
    {
        LayoutRect chassis = layout.Chassis;
        if (chassis.Width <= 0 || chassis.Height <= 0)
        {
            return;
        }

        // Soft ambience: stacked low-alpha rounded rectangles (no post-processing filter per
        // frame). More layers are purchased only at the higher tiers.
        int layers = _profile.ShadowLayers;
        for (int k = layers; k >= 1; k--)
        {
            float t = k / (float)layers;
            float spread = 3f + t * (6f + layers * 1.6f);
            float drop = 5f + t * (10f + _profile.ShadowStrength * 4f);
            int alpha = (int)Math.Clamp(_profile.ShadowStrength * (3f + 11f * t), 0f, 44f);
            ds.FillRoundedRectangle(
                new Rect(chassis.X - spread, chassis.Y + drop, chassis.Width + spread * 2f, chassis.Height + spread),
                ChassisRadius + spread,
                ChassisRadius + spread,
                Color.FromArgb((byte)alpha, 0, 0, 0));
        }

        if (_chassisBrush is not null)
        {
            ds.FillRoundedRectangle(
                new Rect(chassis.X, chassis.Y, chassis.Width, chassis.Height),
                ChassisRadius,
                ChassisRadius,
                _chassisBrush);
        }

        ds.DrawRoundedRectangle(
            new Rect(chassis.X + 0.5f, chassis.Y + 0.5f, Math.Max(0, chassis.Width - 1f), Math.Max(0, chassis.Height - 1f)),
            ChassisRadius - 0.5f,
            ChassisRadius - 0.5f,
            Color.FromArgb(42, 255, 255, 255),
            1f);
        ds.DrawRoundedRectangle(
            new Rect(chassis.X + 1.5f, chassis.Y + 1.5f, Math.Max(0, chassis.Width - 3f), Math.Max(0, chassis.Height - 3f)),
            ChassisRadius - 1.5f,
            ChassisRadius - 1.5f,
            Color.FromArgb(14, 255, 255, 255),
            1f);
    }

    private void DrawSlots(CanvasDrawingSession ds, TileLayout layout, int tileCount)
    {
        float radius = layout.TileCornerRadius + 0.6f;
        int total = layout.TotalSlots;
        for (int slot = 0; slot < total; slot++)
        {
            Vector2 origin = slot < tileCount
                ? layout.GetTileOrigin(slot)
                : layout.GetEmptyBayOrigin(slot - tileCount);
            var bay = new Rect(origin.X - 0.6f, origin.Y - 0.6f, layout.TileWidth + 1.2f, layout.TileHeight + 1.2f);
            ds.FillRoundedRectangle(bay, radius, radius, Color.FromArgb(138, 5, 7, 9));
            ds.DrawRoundedRectangle(bay, radius, radius, Color.FromArgb(24, 255, 255, 255), 1f);
        }
    }

    private static void DrawScanRule(CanvasDrawingSession ds, TileLayout layout, ScanRule rule)
    {
        LayoutRect grid = layout.Grid;
        float x = grid.X + Math.Clamp(rule.X, 0f, 1f) * grid.Width;
        float top = grid.Y - Math.Min(12f, layout.VerticalGap);
        float bottom = grid.Y + grid.Height + Math.Min(12f, layout.VerticalGap);
        float fade = Math.Clamp(rule.Opacity, 0f, 1f);
        var brass = Color.FromArgb((byte)(fade * 185f), 196, 171, 132);
        float lineWidth = MathF.Max(1f, layout.HorizontalGap * 0.085f);
        ds.DrawLine(x, top, x, bottom, brass, lineWidth);
    }

    private void DrawTile(CanvasDrawingSession ds, TileLayout layout, int index, TileVisual visual)
    {
        Vector2 origin = layout.GetTileOrigin(index);
        float tileWidth = layout.TileWidth;
        float tileHeight = layout.TileHeight;
        float flip = Math.Clamp(visual.FlipScaleY, 0.015f, 1f);
        float lift = Math.Clamp(visual.Lift, 0f, 1.06f);
        float liftPx = MathF.Max(4f, tileHeight * LiftFraction) * lift;
        float faceHeight = MathF.Max(1.5f, tileHeight * flip);
        float faceTop = origin.Y - liftPx + (tileHeight - faceHeight) * 0.5f;
        float x = origin.X;
        float radius = MathF.Min(layout.TileCornerRadius, faceHeight * 0.28f);
        TileFaceStyle style = visual.StyleBlend >= 0.5f ? visual.ToStyle : visual.FromStyle;
        int styleIndex = (int)style;
        int row = index / TileLayout.Columns;

        DrawTileShadow(ds, layout, origin, tileWidth, tileHeight, radius, style, lift);

        if (visual.TickAlpha > 0.01f)
        {
            float tickWidth = MathF.Max(8f, tileWidth * 0.32f);
            float tickHeight = MathF.Max(1.2f, tileHeight * 0.016f);
            float tickY = origin.Y + tileHeight + Math.Min(4.4f, layout.VerticalGap * 0.30f);
            byte alpha = (byte)Math.Clamp(visual.TickAlpha * 235f, 0f, 255f);
            ds.FillRoundedRectangle(
                new Rect(x + (tileWidth - tickWidth) * 0.5f, tickY, tickWidth, tickHeight),
                tickHeight * 0.5f,
                tickHeight * 0.5f,
                Color.FromArgb(alpha, 196, 171, 132));
        }

        float depth = MathF.Max(1.6f, tileHeight * DepthFraction) * MathF.Max(0.35f, flip);
        var bodyRect = new Rect(x, faceTop + depth, tileWidth, faceHeight);
        if (_bodyBrushes is not null)
        {
            ds.FillRoundedRectangle(bodyRect, radius, radius, _bodyBrushes[styleIndex, row]);
        }

        var faceRect = new Rect(x, faceTop, tileWidth, faceHeight);
        if (_faceBrushes is not null)
        {
            ds.FillRoundedRectangle(faceRect, radius, radius, _faceBrushes[styleIndex, row]);
        }

        if (faceHeight > 3f)
        {
            Color border = style switch
            {
                TileFaceStyle.Selected => Color.FromArgb(70, 255, 255, 255),
                TileFaceStyle.Spent => Color.FromArgb(34, 255, 255, 255),
                _ => Color.FromArgb(50, 255, 255, 255),
            };
            ds.DrawRoundedRectangle(
                new Rect(x + 0.5f, faceTop + 0.5f, Math.Max(0, tileWidth - 1f), Math.Max(0, faceHeight - 1f)),
                MathF.Max(0f, radius - 0.5f),
                MathF.Max(0f, radius - 0.5f),
                border,
                1f);
        }

        if (visual.Value is int value && flip > 0.56f && faceHeight > 8f)
        {
            string text = FormatValue(value);
            int formatIndex = Math.Clamp(text.Length - 1, 0, _textFormats.Length - 1);
            if (_textFormats.Length > 0)
            {
                Color ink = style switch
                {
                    TileFaceStyle.Selected => Color.FromArgb(255, 23, 25, 27),
                    TileFaceStyle.Spent => Color.FromArgb(255, 46, 46, 43),
                    _ => Color.FromArgb(255, 236, 238, 240),
                };
                ds.DrawText(
                    text,
                    new Vector2(x + tileWidth * 0.5f, faceTop + faceHeight * 0.5f),
                    ink,
                    _textFormats[formatIndex]);
            }
        }
    }

    private void DrawTileShadow(
        CanvasDrawingSession ds,
        TileLayout layout,
        Vector2 origin,
        float tileWidth,
        float tileHeight,
        float radius,
        TileFaceStyle style,
        float lift)
    {
        int layers = style == TileFaceStyle.Selected
            ? _profile.ShadowLayers
            : Math.Min(_profile.ShadowLayers, 2);
        int baseAlpha = style == TileFaceStyle.Selected ? 78 : style == TileFaceStyle.Spent ? 24 : 25;

        for (int k = layers; k >= 1; k--)
        {
            float t = k / (float)layers;
            float spread = 0.7f + t * (1.8f + lift * 2.6f);
            float drop = 1.2f + lift * (2.0f + t * 4.8f) + t * (style == TileFaceStyle.Selected ? 2.2f : 1.2f);
            int alpha = (int)Math.Clamp(baseAlpha * _profile.ShadowStrength * (1f - 0.50f * t) / layers * 1.5f, 0f, 255f);
            var shadowRect = new Rect(
                origin.X - spread,
                origin.Y + drop,
                tileWidth + spread * 2f,
                tileHeight + spread);
            float expandedRadius = radius + spread;
            ds.FillRoundedRectangle(
                shadowRect,
                expandedRadius,
                expandedRadius,
                Color.FromArgb((byte)alpha, 0, 0, 0));
        }
    }

    private void DrawDust(CanvasDrawingSession ds, TileLayout layout)
    {
        if (_timeline is null)
        {
            return;
        }

        LayoutRect c = layout.Chassis;
        const int count = 12;
        for (int i = 0; i < count; i++)
        {
            if (!_timeline.TryGetDustMote(i, _timelineMs, out float nx, out float ny, out float radius, out float alpha))
            {
                continue;
            }

            float px = c.X + 10f + nx * Math.Max(0, c.Width - 20f);
            float py = c.Y + 10f + ny * Math.Max(0, c.Height - 20f);
            byte a = (byte)Math.Clamp(alpha * 165f, 0f, 68f);
            ds.FillCircle(px, py, radius * 0.85f, Color.FromArgb(a, 224, 213, 193));
        }
    }

    private string FormatValue(int value)
    {
        int activeMax = _timelineActive && _timeline is not null ? _timeline.MaxValue : _staticMax;
        return activeMax <= 99 && value >= 0
            ? value.ToString("D2", CultureInfo.InvariantCulture)
            : value.ToString(CultureInfo.InvariantCulture);
    }

    private void EnsureResources(CanvasControl sender, TileLayout layout, int maxDigits)
    {
        if (_hasResources && layout.Equals(_layout) && _resourceTier == _profile.Tier && _resourceMaxDigits == maxDigits)
        {
            return;
        }

        DisposeBrushes();

        int rows = layout.Rows;
        _faceBrushes = new CanvasLinearGradientBrush[3, rows];
        _bodyBrushes = new CanvasLinearGradientBrush[3, rows];

        for (int row = 0; row < rows; row++)
        {
            float top = layout.Grid.Y + row * (layout.TileHeight + layout.VerticalGap);
            Vector2 start = new(layout.Grid.X, top);
            Vector2 end = new(layout.Grid.X, top + layout.TileHeight);
            for (int styleIndex = 0; styleIndex < 3; styleIndex++)
            {
                TileFaceStyle style = (TileFaceStyle)styleIndex;
                var face = new CanvasLinearGradientBrush(sender, FaceTopColor(style), FaceBottomColor(style))
                {
                    StartPoint = start,
                    EndPoint = end,
                };
                var body = new CanvasLinearGradientBrush(sender, BodyTopColor(style), BodyBottomColor(style))
                {
                    StartPoint = start,
                    EndPoint = end,
                };
                _faceBrushes[styleIndex, row] = face;
                _bodyBrushes[styleIndex, row] = body;
            }
        }

        LayoutRect chassis = layout.Chassis;
        _chassisBrush = new CanvasLinearGradientBrush(sender, Color.FromArgb(255, 24, 29, 34), Color.FromArgb(255, 10, 12, 14))
        {
            StartPoint = new Vector2(chassis.X, chassis.Y),
            EndPoint = new Vector2(chassis.X, chassis.Y + chassis.Height),
        };

        if (_profile.UsesSpecularSheen)
        {
            _coverSheenBrush = new CanvasLinearGradientBrush(sender, Color.FromArgb(15, 255, 255, 255), Color.FromArgb(0, 255, 255, 255))
            {
                StartPoint = new Vector2(chassis.X, chassis.Y),
                EndPoint = new Vector2(chassis.X + chassis.Width * 0.32f, chassis.Y + chassis.Height * 0.58f),
            };
        }

        _textFormats = new CanvasTextFormat[maxDigits];
        float baseSize = 26f * (layout.TileWidth / 74f);
        for (int digits = 1; digits <= maxDigits; digits++)
        {
            float factor = digits switch
            {
                <= 2 => 1f,
                3 => 0.84f,
                4 => 0.72f,
                5 => 0.62f,
                6 => 0.54f,
                7 => 0.47f,
                _ => 0.42f,
            };
            float size = MathF.Max(7.5f, MathF.Round(baseSize * factor));
            _textFormats[digits - 1] = new CanvasTextFormat
            {
                FontFamily = "Bahnschrift",
                FontSize = size,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = CanvasHorizontalAlignment.Center,
                VerticalAlignment = CanvasVerticalAlignment.Center,
                WordWrapping = CanvasWordWrapping.NoWrap,
            };
        }

        _layout = layout;
        _resourceTier = _profile.Tier;
        _resourceMaxDigits = maxDigits;
        _hasResources = true;
    }

    private static Color FaceTopColor(TileFaceStyle style) => style switch
    {
        TileFaceStyle.Selected => Color.FromArgb(255, 245, 242, 235),
        TileFaceStyle.Spent => Color.FromArgb(255, 151, 148, 139),
        _ => Color.FromArgb(255, 59, 67, 75),
    };

    private static Color FaceBottomColor(TileFaceStyle style) => style switch
    {
        TileFaceStyle.Selected => Color.FromArgb(255, 219, 215, 206),
        TileFaceStyle.Spent => Color.FromArgb(255, 118, 115, 106),
        _ => Color.FromArgb(255, 36, 43, 49),
    };

    private static Color BodyTopColor(TileFaceStyle style) => style switch
    {
        TileFaceStyle.Selected => Color.FromArgb(255, 170, 163, 150),
        TileFaceStyle.Spent => Color.FromArgb(255, 92, 89, 82),
        _ => Color.FromArgb(255, 32, 38, 43),
    };

    private static Color BodyBottomColor(TileFaceStyle style) => style switch
    {
        TileFaceStyle.Selected => Color.FromArgb(255, 94, 88, 79),
        TileFaceStyle.Spent => Color.FromArgb(255, 51, 49, 45),
        _ => Color.FromArgb(255, 17, 20, 24),
    };

    private void DisposeBrushes()
    {
        if (_faceBrushes is not null)
        {
            foreach (CanvasLinearGradientBrush? brush in _faceBrushes)
            {
                brush?.Dispose();
            }
        }

        if (_bodyBrushes is not null)
        {
            foreach (CanvasLinearGradientBrush? brush in _bodyBrushes)
            {
                brush?.Dispose();
            }
        }

        _faceBrushes = null;
        _bodyBrushes = null;
        _chassisBrush?.Dispose();
        _chassisBrush = null;
        _coverSheenBrush?.Dispose();
        _coverSheenBrush = null;
        foreach (CanvasTextFormat format in _textFormats)
        {
            format.Dispose();
        }

        _textFormats = Array.Empty<CanvasTextFormat>();
        _hasResources = false;
    }

    public void Dispose()
    {
        DisposeBrushes();
    }
}
