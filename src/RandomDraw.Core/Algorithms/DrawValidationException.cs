using RandomDraw.Core.Models;

namespace RandomDraw.Core.Algorithms;

/// <summary>
/// Thrown when a draw cannot be performed. No values are consumed when this is thrown.
/// </summary>
public sealed class DrawValidationException : ArgumentException
{
    public DrawValidationException(DrawValidationError error)
        : base($"The draw request is not valid: {error.Code}.")
    {
        Error = error ?? throw new ArgumentNullException(nameof(error));
    }

    /// <summary>The structured reason and any useful available count.</summary>
    public DrawValidationError Error { get; }
}
