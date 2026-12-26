using System.Collections.Immutable;
using RandomDraw.Core.Algorithms;
using RandomDraw.Core.Interfaces;
using RandomDraw.Core.Models;

namespace RandomDraw.Core.Random;

/// <summary>
/// Stateful, thread-safe random draw session.
///
/// Without replacement, a fresh ascending pool is lazily created for the requested range and a
/// Fisher-Yates shuffle is run in place, one step per drawn value. The prefix of a Fisher-Yates
/// shuffle is a uniformly random ordered subset, so continuing the cursor across draws never
/// repeats a value until <see cref="Reset"/> or a range change starts a new round.
///
/// With duplicates allowed, each value is selected independently from the full range.
/// The result is always produced before this class returns; presentation code cannot alter it.
/// </summary>
public sealed class RandomDrawSession
{
    private readonly IRandomSource _random;
    private readonly Lock _gate = new();

    private int[]? _pool;
    private int _poolMin;
    private int _poolMax;
    private int _cursor;

    public RandomDrawSession()
        : this(new CryptoRandomSource())
    {
    }

    /// <summary>Creates a session with an explicit random source (used by deterministic tests).</summary>
    public RandomDrawSession(IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(random);
        _random = random;
    }

    /// <summary>
    /// Draws <see cref="DrawRequest.Count"/> values using the session's current no-repeat pool.
    /// Invalid requests and exhausted rounds throw <see cref="DrawValidationException"/>
    /// without consuming values.
    /// </summary>
    public DrawResult Draw(DrawRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        DrawValidationError? error = DrawRules.Validate(request);
        if (error is not null)
        {
            throw new DrawValidationException(error);
        }

        lock (_gate)
        {
            int rangeSize = (int)DrawRules.GetRangeSize(request.MinValue, request.MaxValue);

            if (request.Mode == DrawMode.AllowDuplicates)
            {
                // Independent draws do not share a round. Dropping a stale pool also makes
                // a later switch back to no-repeat start a fresh round rather than revive it.
                ClearPool();

                var repeated = ImmutableArray.CreateBuilder<int>(request.Count);
                for (int i = 0; i < request.Count; i++)
                {
                    repeated.Add(request.MinValue + NextOffset(rangeSize));
                }

                return new DrawResult(request, repeated.MoveToImmutable(), RemainingAfter: null);
            }

            if (_pool is null || _poolMin != request.MinValue || _poolMax != request.MaxValue)
            {
                InitializePool(request.MinValue, request.MaxValue);
            }

            int[] pool = _pool!;
            int remaining = pool.Length - _cursor;
            if (request.Count > remaining)
            {
                throw new DrawValidationException(
                    new DrawValidationError(DrawErrorCode.InsufficientRemaining, remaining));
            }

            var values = ImmutableArray.CreateBuilder<int>(request.Count);
            int cursor = _cursor;
            for (int i = 0; i < request.Count; i++, cursor++)
            {
                // Draw the shuffle partner uniformly from [cursor, pool.Length).
                int partner = cursor + NextOffset(pool.Length - cursor);
                (pool[cursor], pool[partner]) = (pool[partner], pool[cursor]);
                values.Add(pool[cursor]);
            }

            _cursor = cursor;
            return new DrawResult(request, values.MoveToImmutable(), RemainingAfter: remaining - request.Count);
        }
    }

    /// <summary>
    /// Discards the current no-repeat round. The next draw rebuilds the full range.
    /// Duplicate-allowed draws are stateless, so reset does not affect them.
    /// </summary>
    public void Reset()
    {
        lock (_gate)
        {
            ClearPool();
        }
    }

    /// <summary>
    /// Values left in the current round for <paramref name="request"/>.
    /// Returns <c>null</c> for duplicate-allowed requests. A different range reports its full
    /// size because the current pool will be replaced on the next no-repeat draw.
    /// </summary>
    public int? GetRemaining(DrawRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        DrawValidationError? error = DrawRules.Validate(request);
        if (error is not null)
        {
            throw new DrawValidationException(error);
        }

        if (request.Mode == DrawMode.AllowDuplicates)
        {
            return null;
        }

        lock (_gate)
        {
            if (_pool is not null && _poolMin == request.MinValue && _poolMax == request.MaxValue)
            {
                return _pool.Length - _cursor;
            }

            return (int)DrawRules.GetRangeSize(request.MinValue, request.MaxValue);
        }
    }

    private void InitializePool(int minValue, int maxValue)
    {
        int size = (int)DrawRules.GetRangeSize(minValue, maxValue);
        int[] pool = new int[size];
        for (int i = 0; i < size; i++)
        {
            pool[i] = minValue + i;
        }

        _pool = pool;
        _poolMin = minValue;
        _poolMax = maxValue;
        _cursor = 0;
    }

    private void ClearPool()
    {
        _pool = null;
        _poolMin = 0;
        _poolMax = 0;
        _cursor = 0;
    }

    private int NextOffset(int maxExclusive)
    {
        int offset = _random.GetInt32(0, maxExclusive);
        if ((uint)offset >= (uint)maxExclusive)
        {
            throw new InvalidOperationException(
                $"Random source returned {offset}, outside the requested range [0, {maxExclusive}).");
        }

        return offset;
    }
}
