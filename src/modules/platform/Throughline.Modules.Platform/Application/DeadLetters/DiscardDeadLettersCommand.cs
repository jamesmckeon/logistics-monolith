using Throughline.Common.Results;

namespace Throughline.Modules.Platform.Application.DeadLetters;

/// <summary>
///     Dead letters to discard, and why. A field left out of the request arrives as null, which
///     <see cref="Validate" /> reports as missing.
/// </summary>
internal sealed record DiscardDeadLettersCommand(IReadOnlyCollection<Guid> DeadLetterIds, string Reason)
{
    // The request's JSON property name, which field errors name so a caller can tell which field is at fault
    public const string ReasonField = "reason";

    public const int MaxReasonLength = 500;

    /// <summary>
    ///     Checks the request's own rules: those of <see cref="DeadLetterIdsRule" />, and a reason that isn't blank
    ///     and is at most <see cref="MaxReasonLength" /> characters. Every rule broken is reported.
    /// </summary>
    /// <returns>Success; or a field error for each rule broken</returns>
    public Result Validate()
    {
        var errors = new List<FieldError>();

        var idsResult = DeadLetterIdsRule.Validate(DeadLetterIds);

        if (!idsResult.Succeeded)
        {
            errors.AddRange(idsResult.Errors);
        }

        if (string.IsNullOrWhiteSpace(Reason))
        {
            errors.Add(FieldError.IsRequired(ReasonField));
        }
        else if (Reason.Length > MaxReasonLength)
        {
            errors.Add(new FieldError(
                $"{ReasonField} must be at most {MaxReasonLength} characters.", ReasonField));
        }

        return errors.Count == 0 ? Result.Success() : Result.Validation(errors);
    }
}
