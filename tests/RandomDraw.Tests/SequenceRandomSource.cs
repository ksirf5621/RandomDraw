using RandomDraw.Core.Interfaces;

namespace RandomDraw.Tests;

/// <summary>
/// Returns scripted offsets and fails if the production code asks for more or asks outside
/// the requested half-open interval. This makes Fisher-Yates index math deterministic to test.
/// </summary>
internal sealed class SequenceRandomSource : IRandomSource
{
    private readonly Queue<int> _offsets;

    public SequenceRandomSource(params int[] offsets)
    {
        _offsets = new Queue<int>(offsets);
    }

    public int CallCount { get; private set; }

    public int GetInt32(int fromInclusive, int toExclusive)
    {
        CallCount++;
        if (_offsets.Count == 0)
        {
            throw new InvalidOperationException("The test script ran out of random offsets.");
        }

        int offset = _offsets.Dequeue();
        if (offset < fromInclusive || offset >= toExclusive)
        {
            throw new InvalidOperationException(
                $"Scripted offset {offset} is outside [{fromInclusive}, {toExclusive}).");
        }

        return offset;
    }
}

/// <summary>Deliberately violates the IRandomSource contract to test defensive checks.</summary>
internal sealed class OutOfRangeRandomSource : IRandomSource
{
    public int GetInt32(int fromInclusive, int toExclusive) => toExclusive + 7;
}
