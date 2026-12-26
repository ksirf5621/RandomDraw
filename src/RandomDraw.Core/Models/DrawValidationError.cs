namespace RandomDraw.Core.Models;

/// <summary>
/// Result of validating a draw request against the rules.
/// </summary>
/// <param name="Code">Machine-readable reason.</param>
/// <param name="Available">
/// When relevant: remaining values for <see cref="DrawErrorCode.InsufficientRemaining"/>,
/// range size for <see cref="DrawErrorCode.CountExceedsRange"/>, or the count cap for
/// <see cref="DrawErrorCode.CountTooLarge"/>.
/// </param>
public sealed record DrawValidationError(DrawErrorCode Code, int? Available = null);
