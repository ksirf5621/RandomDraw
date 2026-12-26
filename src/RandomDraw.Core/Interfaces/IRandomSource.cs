namespace RandomDraw.Core.Interfaces;

/// <summary>
/// Injectable source of unbiased integers, used to keep the sampling algorithms testable.
/// Production code must use <see cref="Random.CryptoRandomSource"/>.
/// </summary>
public interface IRandomSource
{
    /// <summary>Returns an unbiased integer in the half-open range [fromInclusive, toExclusive).</summary>
    int GetInt32(int fromInclusive, int toExclusive);
}
