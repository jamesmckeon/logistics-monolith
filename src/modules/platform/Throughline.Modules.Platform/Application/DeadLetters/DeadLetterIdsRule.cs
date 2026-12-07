using Throughline.Common.Results;

namespace Throughline.Modules.Platform.Application.DeadLetters;

/// <summary>
///     The rule every request that acts on dead letters by ID follows, such as a replay or a discard
/// </summary>
internal static class DeadLetterIdsRule
{
    // The request's JSON property name, which field errors name so a caller can tell which field is at fault
    public const string FieldName = "deadLetterIds";

    public const int MaxIds = 100;

    /// <summary>
    ///     Checks that the IDs are present, that there are 1 to <see cref="MaxIds" /> of them, and that none is sent
    ///     twice. Every rule broken is reported.
    /// </summary>
    /// <returns>The IDs; or a field error on <c>deadLetterIds</c> for each rule broken</returns>
    public static Result<IReadOnlyCollection<Guid>> Validate(IReadOnlyCollection<Guid>? deadLetterIds)
    {
        if (deadLetterIds is null)
        {
            return Result<IReadOnlyCollection<Guid>>.Validation(FieldError.IsRequired(FieldName));
        }

        var errors = new List<FieldError>();

        if (deadLetterIds.Count is 0 or > MaxIds)
        {
            errors.Add(new FieldError($"{FieldName} must contain from 1 to {MaxIds} IDs.", FieldName));
        }

        var duplicates = deadLetterIds
            .GroupBy(id => id)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToArray();

        if (duplicates.Length > 0)
        {
            errors.Add(new FieldError(
                $"{FieldName} contains these IDs more than once: {string.Join(", ", duplicates)}.", FieldName));
        }

        return errors.Count == 0
            ? Result<IReadOnlyCollection<Guid>>.Success(deadLetterIds)
            : Result<IReadOnlyCollection<Guid>>.Validation(errors);
    }
}
