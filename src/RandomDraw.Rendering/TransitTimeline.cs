namespace RandomDraw.Rendering;

public enum TileFaceStyle
{
    Idle,
    Selected,
    Spent,
}

/// <summary>One tile's presentation at a single animation time. It never owns random state.</summary>
public readonly record struct TileVisual(
    int? Value,
    TileFaceStyle FromStyle,
    TileFaceStyle ToStyle,
    float StyleBlend,
    float FlipScaleY,
    float Lift,
    float TickAlpha);

/// <summary>An abstract diagnostic mark sweeping the plate once (normalised X in 0..1).</summary>
public readonly record struct ScanRule(bool Visible, float X, float Opacity);

/// <summary>
/// Deterministic, interruptible presentation timeline for one already-final draw.
///
/// The constructor only receives values that were produced earlier by the random core. It
/// derives transient faces, flips and timing from a separate cosmetic seed; none of those
/// values can flow back into the result. Time is supplied by the caller so pause, resume,
/// skip and reduced-motion simply evaluate the same pure function at another time.
///
/// Sequence:
///   0–180 ms    retire the previous reveal (lift down, tick fades)
///   220–600 ms  brass scan rule + a wave of single flips to passing candidates
///   860–… ms    only the hit tiles lift and flip twice: candidate, then their fixed value
///               while the face turns to porcelain
///   final +200  settle
/// </summary>
public sealed class TransitTimeline
{
    public const double RetireMs = 180;
    public const double ScanStartMs = 220;
    public const double ScanEndMs = 600;
    public const double FocusStartMs = 860;
    public const double GatherMs = 210;
    public const double FocusStaggerCapMs = 28;
    public const double FirstFlipMs = 150;
    public const double FocusHoldMs = 40;
    public const double FinalFlipMs = 220;
    public const double SettleMs = 200;
    public const int DustMoteCount = 12;

    private const double MicroInLeadMs = 50;
    private const double MicroInEndAfterArrivalMs = 90;
    private const double MicroOutStartAfterArrivalMs = 130;
    private const double MicroOutEndAfterArrivalMs = 240;
    private const double MicroInSwapAfterArrivalMs = 15;
    private const double MicroOutSwapAfterArrivalMs = 185;

    private readonly int _minValue;
    private readonly int _maxValue;
    private readonly int _rangeSize;
    private readonly int _tileCount;
    private readonly int[] _resultValues;
    private readonly int[] _selectedIndices;
    private readonly int[] _selectedRank;
    private readonly int[] _priorSelectedIndices;
    private readonly int[] _priorSpentIndices;
    private readonly bool _allowDuplicates;
    private readonly bool _isSparse;
    private readonly double _staggerMs;
    private readonly double _durationMs;

    public TransitTimeline(
        int minValue,
        int maxValue,
        IReadOnlyList<int> resultValues,
        IReadOnlyList<int> priorSelectedValues,
        IReadOnlyList<int> priorSpentValues,
        bool allowDuplicates,
        int cosmeticSeed)
    {
        ArgumentNullException.ThrowIfNull(resultValues);
        ArgumentNullException.ThrowIfNull(priorSelectedValues);
        ArgumentNullException.ThrowIfNull(priorSpentValues);

        long rangeSize = (long)maxValue - minValue + 1;
        if (minValue > maxValue || rangeSize < 1 || rangeSize > 1_000_000)
        {
            throw new ArgumentOutOfRangeException(nameof(maxValue), "Range must hold 1..1,000,000 values.");
        }

        if (resultValues.Count == 0)
        {
            throw new ArgumentException("A timeline needs at least one final result value.", nameof(resultValues));
        }

        _minValue = minValue;
        _maxValue = maxValue;
        _rangeSize = (int)rangeSize;
        _allowDuplicates = allowDuplicates;
        _isSparse = rangeSize > TileLayout.MaxTileCount;
        _tileCount = Math.Min(_rangeSize, TileLayout.MaxTileCount);
        _resultValues = new int[resultValues.Count];
        var seen = new HashSet<int>();
        var selected = new List<int>(Math.Min(resultValues.Count, _tileCount));

        for (int i = 0; i < resultValues.Count; i++)
        {
            int value = resultValues[i];
            if (value < minValue || value > maxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(resultValues), "Result value lies outside the range.");
            }

            _resultValues[i] = value;

            if (!_isSparse)
            {
                int index = value - minValue;
                if (seen.Add(index))
                {
                    selected.Add(index);
                }
            }
        }

        if (_isSparse)
        {
            // The 44 fixed bays show the first 44 results in result order.
            int shown = Math.Min(resultValues.Count, TileLayout.MaxTileCount);
            selected = Enumerable.Range(0, shown).ToList();
            _priorSelectedIndices = Array.Empty<int>();
            _priorSpentIndices = Array.Empty<int>();
        }
        else
        {
            _priorSelectedIndices = MapUnique(priorSelectedValues);
            _priorSpentIndices = MapUnique(priorSpentValues);
        }

        _selectedIndices = selected.ToArray();
        _selectedRank = new int[_tileCount];
        Array.Fill(_selectedRank, -1);
        for (int rank = 0; rank < _selectedIndices.Length; rank++)
        {
            _selectedRank[_selectedIndices[rank]] = rank;
        }

        _staggerMs = _selectedIndices.Length <= 1
            ? 0
            : Math.Min(FocusStaggerCapMs, GatherMs / (_selectedIndices.Length - 1));
        _durationMs = (_selectedIndices.Length == 0 ? 0 : FocusStartForRank(_selectedIndices.Length - 1) + FocusLengthMs)
                      + SettleMs;
        CosmeticSeed = cosmeticSeed;
    }

    public int CosmeticSeed { get; }
    public int MinValue => _minValue;
    public int MaxValue => _maxValue;
    public int RangeSize => _rangeSize;
    public int TileCount => _tileCount;
    public bool IsSparse => _isSparse;
    public bool AllowDuplicates => _allowDuplicates;
    public int Columns => TileLayout.Columns;
    public int Rows => (TileCount + TileLayout.Columns - 1) / TileLayout.Columns;
    public double DurationMs => _durationMs;
    public double StaggerMs => _staggerMs;
    public IReadOnlyList<int> SelectedIndices => _selectedIndices;
    public int SelectedCount => _selectedIndices.Length;
    public double RevealMs => _durationMs;

    /// <summary>Evaluates one tile at <paramref name="timeMs"/>; times outside the run clamp.</summary>
    public TileVisual GetTileVisual(int index, double timeMs)
    {
        if ((uint)index >= (uint)_tileCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        double t = double.IsNaN(timeMs) ? 0 : Math.Clamp(timeMs, 0, _durationMs);
        int? baselineValue = BaseValue(index);
        TileFaceStyle baselineStyle = BaselineStyle(index);
        TileFaceStyle fromStyle = baselineStyle;
        TileFaceStyle toStyle = baselineStyle;
        float styleBlend = 1f;
        float flip = 1f;
        float lift = 0f;
        float tick = 0f;
        int? value = baselineValue;

        // 1. The previous reveal sinks back before the scan starts.
        if (IsPriorSelected(index) && t < RetireMs)
        {
            float p = (float)(t / RetireMs);
            float eased = (float)EaseInOutCubic(p);
            fromStyle = TileFaceStyle.Selected;
            toStyle = _allowDuplicates ? TileFaceStyle.Idle : TileFaceStyle.Spent;
            styleBlend = eased;
            lift = 1f - eased;
            tick = 1f - eased;
        }
        else if (IsPriorSelected(index))
        {
            baselineStyle = _allowDuplicates ? TileFaceStyle.Idle : TileFaceStyle.Spent;
            fromStyle = toStyle = baselineStyle;
        }

        // 2. The wave: every tile flips once to a passing candidate and back.
        double arrival = ScanArrivalForColumn(index % TileLayout.Columns);
        double microInStart = arrival - MicroInLeadMs;
        double microInEnd = arrival + MicroInEndAfterArrivalMs;
        double microInSwap = arrival + MicroInSwapAfterArrivalMs;
        double microOutStart = arrival + MicroOutStartAfterArrivalMs;
        double microOutSwap = arrival + MicroOutSwapAfterArrivalMs;
        double microOutEnd = arrival + MicroOutEndAfterArrivalMs;

        if (t >= microInStart && t < microInEnd)
        {
            flip = FlipScale((t - microInStart) / (microInEnd - microInStart));
        }
        else if (t >= microOutStart && t < microOutEnd)
        {
            flip = FlipScale((t - microOutStart) / (microOutEnd - microOutStart));
        }

        if (t >= microInSwap && t < microOutSwap)
        {
            value = PassingCandidate(index, salt: 1, baselineValue);
        }

        // 3. Hit tiles lift and make two deliberate flips; the second lands on the fixed value.
        int rank = _selectedRank[index];
        if (rank >= 0)
        {
            double fs = FocusStartForRank(rank);
            double firstSwap = fs + FirstFlipMs * 0.5;
            double secondStart = fs + FirstFlipMs + FocusHoldMs;
            double secondSwap = secondStart + FinalFlipMs * 0.5;
            double secondEnd = secondStart + FinalFlipMs;
            double riseStart = fs + 50;
            double riseEnd = secondSwap + 20;
            double overshootEnd = secondEnd + 40;
            double settleEnd = secondEnd + SettleMs;

            if (t >= fs && t < fs + FirstFlipMs)
            {
                flip = FlipScale((t - fs) / FirstFlipMs);
            }
            else if (t >= secondStart && t < secondEnd)
            {
                flip = FlipScale((t - secondStart) / FinalFlipMs);
            }

            if (t >= firstSwap && t < secondSwap)
            {
                value = PassingCandidate(index, salt: 2, baselineValue);
            }

            if (t >= riseStart)
            {
                if (t < riseEnd)
                {
                    lift = (float)EaseOutCubic((t - riseStart) / (riseEnd - riseStart));
                }
                else if (t < overshootEnd)
                {
                    lift = 1f + 0.035f * (float)EaseOutCubic((t - riseEnd) / (overshootEnd - riseEnd));
                }
                else
                {
                    float p = (float)Math.Clamp((t - overshootEnd) / (settleEnd - overshootEnd), 0, 1);
                    lift = 1.035f - 0.035f * (float)EaseInOutCubic(p);
                }
            }

            if (t >= secondSwap)
            {
                value = FinalValue(index);
                fromStyle = toStyle = TileFaceStyle.Selected;
                styleBlend = 1f;
            }

            if (t >= secondSwap + 40)
            {
                float p = (float)Math.Clamp((t - (secondSwap + 40)) / 180, 0, 1);
                tick = (float)EaseOutCubic(p);
            }
        }

        return new TileVisual(value, fromStyle, toStyle, styleBlend, MathF.Max(0.015f, flip), lift, tick);
    }

    public ScanRule GetScanRule(double timeMs)
    {
        double t = Math.Clamp(timeMs, 0, _durationMs);
        if (t < ScanStartMs || t >= ScanEndMs)
        {
            return new ScanRule(false, 0, 0);
        }

        float x = (float)((t - ScanStartMs) / (ScanEndMs - ScanStartMs));
        float fadeIn = (float)Math.Clamp((t - ScanStartMs) / 70.0, 0, 1);
        float fadeOut = (float)Math.Clamp((ScanEndMs - t) / 90.0, 0, 1);
        return new ScanRule(true, x, MathF.Min(fadeIn, fadeOut));
    }

    /// <summary>
    /// Deterministic dust for Ultra only. Coordinates are normalised to the chassis interior;
    /// callers may ignore these purely decorative points without affecting the reveal.
    /// </summary>
    public bool TryGetDustMote(int index, double timeMs, out float x, out float y, out float radius, out float alpha)
    {
        x = y = radius = alpha = 0;
        if ((uint)index >= DustMoteCount || timeMs < 0 || timeMs > _durationMs)
        {
            return false;
        }

        float p = (float)Math.Clamp(timeMs / _durationMs, 0, 1);
        float envelope = MathF.Sin(MathF.PI * Math.Clamp((p - 0.02f) / 0.96f, 0, 1));
        uint a = Hash(CosmeticSeed, index, 31);
        uint b = Hash(CosmeticSeed, index, 37);
        uint c = Hash(CosmeticSeed, index, 41);
        float xBase = 0.06f + (a % 10_000) / 10_000f * 0.88f;
        float yBase = 0.14f + (b % 10_000) / 10_000f * 0.78f;
        x = Math.Clamp(xBase + 0.018f * MathF.Sin(p * MathF.PI * 2f * (1.2f + (c % 100) / 100f)) + (p - 0.5f) * 0.03f, 0.03f, 0.97f);
        y = Math.Clamp(yBase - p * (0.07f + (c % 50) / 500f) + 0.012f * MathF.Sin(p * MathF.PI * 4f + index), 0.03f, 0.97f);
        radius = 0.75f + (c % 100) / 100f * 0.95f;
        alpha = envelope * (0.16f + (a % 100) / 100f * 0.22f);
        return alpha > 0.001f;
    }

    public double ScanArrivalForColumn(int column)
    {
        if ((uint)column >= TileLayout.Columns)
        {
            throw new ArgumentOutOfRangeException(nameof(column));
        }

        // Arrival is intentionally linear like a clock hand, unlike the eased tile flips.
        return ScanStartMs + (ScanEndMs - ScanStartMs) * column / (TileLayout.Columns - 1.0);
    }

    public double FocusStartForRank(int rank)
    {
        if ((uint)rank >= (uint)_selectedIndices.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(rank));
        }

        return FocusStartMs + rank * _staggerMs;
    }

    public double FocusStartForTile(int index)
    {
        int rank = _selectedRank[index];
        return rank < 0 ? double.NaN : FocusStartForRank(rank);
    }

    private const double FocusLengthMs = FirstFlipMs + FocusHoldMs + FinalFlipMs;

    private int? FinalValue(int index)
    {
        if (!_isSparse)
        {
            return _minValue + index;
        }

        return index < _selectedIndices.Length ? _resultValues[index] : null;
    }

    private int? BaseValue(int index)
    {
        if (!_isSparse)
        {
            return _minValue + index;
        }

        return null;
    }

    private TileFaceStyle BaselineStyle(int index)
    {
        if (IsPriorSpent(index))
        {
            return TileFaceStyle.Spent;
        }

        if (IsPriorSelected(index))
        {
            return _allowDuplicates ? TileFaceStyle.Idle : TileFaceStyle.Spent;
        }

        return TileFaceStyle.Idle;
    }

    private bool IsPriorSelected(int index) => Array.IndexOf(_priorSelectedIndices, index) >= 0;
    private bool IsPriorSpent(int index) => Array.IndexOf(_priorSpentIndices, index) >= 0;

    private int PassingCandidate(int index, int salt, int? forbidden)
    {
        int candidate = _minValue + (int)(Hash(CosmeticSeed, index, salt * 17 + 5) % (uint)_rangeSize);
        if (_rangeSize > 1 && candidate == forbidden)
        {
            candidate = _minValue + ((candidate - _minValue + 1) % _rangeSize);
        }

        return candidate;
    }

    private static int[] MapUnique(IReadOnlyList<int> values)
    {
        var set = new HashSet<int>();
        foreach (int value in values)
        {
            set.Add(value);
        }

        return set.ToArray();
    }

    private int[] MapValuesToIndices(IEnumerable<int> values, bool unique)
    {
        var result = new List<int>();
        var set = new HashSet<int>();
        foreach (int value in values)
        {
            int index = value - _minValue;
            if ((uint)index >= (uint)_tileCount)
            {
                continue;
            }

            if (!unique || set.Add(index))
            {
                result.Add(index);
            }
        }

        return result.ToArray();
    }

    private static uint Hash(int seed, int a, int b)
    {
        uint x = (uint)seed ^ (uint)((a + 1) * 0x9E3779B1) ^ (uint)((b + 1) * 0x85EBCA6B);
        x ^= x >> 16;
        x *= 0x7FEB352D;
        x ^= x >> 15;
        x *= 0x846CA68B;
        x ^= x >> 16;
        return x;
    }

    private static float FlipScale(double progress)
    {
        double p = Math.Clamp(progress, 0, 1);
        return MathF.Max(0.015f, MathF.Abs(MathF.Cos((float)(Math.PI * EaseInOutCubic(p)))));
    }

    private static double EaseInOutCubic(double x)
    {
        x = Math.Clamp(x, 0, 1);
        return x < 0.5 ? 4 * x * x * x : 1 - Math.Pow(-2 * x + 2, 3) / 2;
    }

    private static double EaseOutCubic(double x)
    {
        x = Math.Clamp(x, 0, 1);
        return 1 - Math.Pow(1 - x, 3);
    }
}
