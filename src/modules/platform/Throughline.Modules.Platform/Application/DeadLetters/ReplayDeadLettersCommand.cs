using Throughline.Common.Results;

namespace Throughline.Modules.Platform.Application.DeadLetters;

/// <summary>
///     Dead letters to replay. The IDs are nullable so that a request without them is reported as missing.
/// </summary>
internal sealed record ReplayDeadLettersCommand(IReadOnlyCollection<Guid>? DeadLetterIds)
{
    // The request's JSON property name, which field errors name so a caller can tell which field is at fault
    public const string DeadLetterIdsField = "deadLetterIds";

    public const int MaxDeadLetterIds = 100;

    /// <summary>
    ///     Checks the request's own rules: the IDs are present, there are 1 to <see cref="MaxDeadLetterIds" /> of
    ///     them, and none is sent twice. Every rule broken is reported.
    /// </summary>
    /// <returns>The IDs; or a field error on <c>deadLetterIds</c> for each rule broken</returns>
    public Result<IReadOnlyCollection<Guid>> Validate()
    {
        if (DeadLetterIds is null)
        {
            return Result<IReadOnlyCollection<Guid>>.Validation(FieldError.IsRequired(DeadLetterIdsField));
        }

        var errors = new List<FieldError>();

        if (DeadLetterIds.Count is 0 or > MaxDeadLetterIds)
        {
            errors.Add(new FieldError(
                $"{DeadLetterIdsField} must contain from 1 to {MaxDeadLetterIds} IDs.", DeadLetterIdsField));
        }

        var duplicates = DeadLetterIds
            .GroupBy(id => id)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToArray();

        if (duplicates.Length > 0)
        {
            errors.Add(new FieldError(
                $"{DeadLetterIdsField} contains these IDs more than once: {string.Join(", ", duplicates)}.",
                DeadLetterIdsField));
        }

        return errors.Count == 0
            ? Result<IReadOnlyCollection<Guid>>.Success(DeadLetterIds)
            : Result<IReadOnlyCollection<Guid>>.Validation(errors);
    }
}
