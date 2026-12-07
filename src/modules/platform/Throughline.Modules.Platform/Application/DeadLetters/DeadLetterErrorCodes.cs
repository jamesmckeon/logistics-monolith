namespace Throughline.Modules.Platform.Application.DeadLetters;

/// <summary>
///     The codes a refused dead-letter request names each refused ID with
/// </summary>
internal static class DeadLetterErrorCodes
{
    public const string DeadLetterNotFound = "DEAD_LETTER_NOT_FOUND";
    public const string AlreadyDiscarded = "ALREADY_DISCARDED";
    public const string ReplayQueued = "REPLAY_QUEUED";
    public const string DiscardNotFound = "DISCARD_NOT_FOUND";
}
