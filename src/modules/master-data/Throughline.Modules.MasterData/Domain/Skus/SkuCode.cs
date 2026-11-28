using System.Text.RegularExpressions;
using Throughline.Common.Models;
using Throughline.Common.Results;

namespace Throughline.Modules.MasterData.Domain.Skus;

/// <summary>
///     An owner's code for a SKU: upper case, without surrounding spaces, so two codes that differ only in case or
///     surrounding spaces are the same code
/// </summary>
internal sealed partial class SkuCode : ValueObject
{
    public const int MaxLength = 50;

    private SkuCode(string value)
    {
        Value = value;
    }

    public string Value { get; }

    /// <summary>
    ///     Creates a SKU code from what was entered: surrounding spaces are removed and letters are upper-cased
    /// </summary>
    /// <returns>
    ///     The code; or every failure found, each naming <paramref name="code" /> as its field
    /// </returns>
    public static Result<SkuCode> Create(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        var trimmed = code.Trim();
        var errors = new List<FieldError>();

        if (trimmed.Length > MaxLength)
        {
            errors.Add(new($"SKU code must be {MaxLength} characters or fewer.", nameof(code)));
        }

        if (!AllowedCharacters().IsMatch(trimmed))
        {
            errors.Add(new("SKU code may contain only letters, digits and hyphens.", nameof(code)));
        }

        return errors.Count > 0 ? Result<SkuCode>.Validation(errors) : new SkuCode(trimmed.ToUpperInvariant());
    }

    protected override IEnumerable<object?> GetAtomicValues()
    {
        yield return Value;
    }

    // Checked before upper-casing: some letters outside A-Z upper-case into it, such as the dotless i into I
    [GeneratedRegex("^[A-Za-z0-9-]+$")]
    private static partial Regex AllowedCharacters();
}
