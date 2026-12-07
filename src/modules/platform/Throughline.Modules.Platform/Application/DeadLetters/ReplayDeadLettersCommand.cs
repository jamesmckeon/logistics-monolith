using Throughline.Common.Results;

namespace Throughline.Modules.Platform.Application.DeadLetters;

/// <summary>
///     Dead letters to replay. The IDs are nullable so that a request without them is reported as missing.
/// </summary>
internal sealed record ReplayDeadLettersCommand(IReadOnlyCollection<Guid>? DeadLetterIds)
{
    /// <summary>
    ///     Checks the request's own rules, those of <see cref="DeadLetterIdsRule" />. Every rule broken is reported.
    /// </summary>
    /// <returns>The IDs; or a field error on <c>deadLetterIds</c> for each rule broken</returns>
    public Result<IReadOnlyCollection<Guid>> Validate() => DeadLetterIdsRule.Validate(DeadLetterIds);
}
