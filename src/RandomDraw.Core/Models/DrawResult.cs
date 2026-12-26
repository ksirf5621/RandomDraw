using System.Collections.Immutable;

namespace RandomDraw.Core.Models;

/// <summary>
/// Immutable snapshot of one completed draw. The random decision is already final here;
/// animation consumes this data and can never change it.
/// </summary>
/// <param name="Request">The request that produced these values.</param>
/// <param name="Values">Drawn values in draw order.</param>
/// <param name="RemainingAfter">
/// Values left in this no-repeat round after the draw, or <c>null</c> when the mode allows duplicates.
/// </param>
public sealed record DrawResult(
    DrawRequest Request,
    ImmutableArray<int> Values,
    int? RemainingAfter);
