using System.Security.Cryptography;
using RandomDraw.Core.Interfaces;

namespace RandomDraw.Core.Random;

/// <summary>
/// The production source of randomness. <see cref="RandomNumberGenerator.GetInt32(int,int)"/>
/// uses rejection sampling, avoiding modulo bias.
/// </summary>
public sealed class CryptoRandomSource : IRandomSource
{
    public int GetInt32(int fromInclusive, int toExclusive)
        => RandomNumberGenerator.GetInt32(fromInclusive, toExclusive);
}
