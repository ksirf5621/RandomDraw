using RandomDraw.Core.Models;
using RandomDraw.Core.Random;

namespace RandomDraw.Tests;

/// <summary>
/// Broad-bias smoke checks with thresholds chosen to make a healthy implementation's
/// false-failure probability negligible. These supplement exact mapping tests; they are
/// not a proof of cryptographic quality or a substitute for a cryptographic review.
/// </summary>
public class StatisticalDistributionTests
{
    [Fact]
    public void IndependentFirstPicks_AcrossSixFaces_PassAChiSquareSmokeCheck()
    {
        const int faces = 6;
        const int trials = 60_000;
        int[] counts = new int[faces];
        var session = new RandomDrawSession(new CryptoRandomSource());
        var request = new DrawRequest(1, faces, 1, DrawMode.AllowDuplicates);

        for (int i = 0; i < trials; i++)
        {
            int value = session.Draw(request).Values[0];
            counts[value - 1]++;
        }

        double expected = trials / (double)faces;
        double chiSquare = counts.Sum(observed =>
        {
            double delta = observed - expected;
            return delta * delta / expected;
        });

        Assert.Equal(trials, counts.Sum());
        Assert.All(counts, count => Assert.InRange(count, expected * 0.9, expected * 1.1));
        Assert.InRange(chiSquare, 0, 30.0);
    }

    [Fact]
    public void FullThreeValuePermutations_PassAChiSquareSmokeCheck()
    {
        const int trials = 18_000;
        int[] counts = new int[6];
        var session = new RandomDrawSession(new CryptoRandomSource());

        for (int i = 0; i < trials; i++)
        {
            session.Reset();
            DrawResult result = session.Draw(new DrawRequest(1, 3, 3, DrawMode.WithoutReplacement));
            Assert.Equal(new[] { 1, 2, 3 }, result.Values.OrderBy(value => value));
            int permutation = (result.Values[0] - 1) * 9
                + (result.Values[1] - 1) * 3
                + (result.Values[2] - 1);
            int index = permutation switch
            {
                0 * 9 + 1 * 3 + 2 => 0, // 1,2,3
                0 * 9 + 2 * 3 + 1 => 1, // 1,3,2
                1 * 9 + 0 * 3 + 2 => 2, // 2,1,3
                1 * 9 + 2 * 3 + 0 => 3, // 2,3,1
                2 * 9 + 0 * 3 + 1 => 4, // 3,1,2
                2 * 9 + 1 * 3 + 0 => 5, // 3,2,1
                _ => throw new Xunit.Sdk.XunitException($"Unexpected array {string.Join(',', result.Values)}"),
            };
            counts[index]++;
        }

        double expected = trials / 6.0;
        double chiSquare = counts.Sum(observed =>
        {
            double delta = observed - expected;
            return delta * delta / expected;
        });

        Assert.Equal(trials, counts.Sum());
        Assert.All(counts, count => Assert.InRange(count, expected * 0.87, expected * 1.13));
        Assert.InRange(chiSquare, 0, 30.0);
    }
}
