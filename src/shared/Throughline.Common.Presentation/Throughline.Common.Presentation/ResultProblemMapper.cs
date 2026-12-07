using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Throughline.Common.Results;

namespace Throughline.Common.Presentation;

public static class ResultProblemMapper
{
    private const string ConflictType = "https://tools.ietf.org/html/rfc9110#section-15.5.10";
    private const string BadRequestType = "https://tools.ietf.org/html/rfc9110#section-15.5.1";
    private const string NotFoundType = "https://tools.ietf.org/html/rfc9110#section-15.5.5";

    private const string SuccessfulResultMessage =
        "A ProblemDetails instance cannot be constructed from a successful result";

    /// <summary>
    ///     Maps a <b>failed</b> <see cref="Result{T}" /> to an RFC 7807 <see cref="ProblemDetails" />.
    /// </summary>
    /// <typeparam name="T">The success value type of the result (unused on the failure path).</typeparam>
    /// <param name="result">The failed result to map. Must not be null.</param>
    /// <returns>
    ///     A <see cref="ProblemDetails" /> whose <c>Title</c>, <c>Status</c>, optional <c>Detail</c>, and
    ///     optional <c>invalid-params</c> extension are populated as described above.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="result" /> is null.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="result" /> is a success.</exception>
    /// <exception cref="UnreachableException">
    ///     The result's <see cref="ErrorType" /> has no Title/Status mapping.
    /// </exception>
    public static ProblemDetails ToProblemDetails<T>(this Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.Succeeded)
            throw new InvalidOperationException(SuccessfulResultMessage);

        return ToProblemDetails(result.ErrorType.Value, result.Errors);
    }

    /// <summary>
    ///     Maps a <b>failed</b> <see cref="Result" /> to an RFC 7807 <see cref="ProblemDetails" />, the same way as
    ///     <see cref="ToProblemDetails{T}(Result{T})" />.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="result" /> is null.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="result" /> is a success.</exception>
    public static ProblemDetails ToProblemDetails(this Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.Succeeded)
            throw new InvalidOperationException(SuccessfulResultMessage);

        return ToProblemDetails(result.ErrorType.Value, result.Errors);
    }

    private static ProblemDetails ToProblemDetails(ErrorType errorType, FieldError[] errors)
    {
        var title = TitleFor(errorType);
        var status = StatusFor(errorType);

        if (errors.All(a => a.FieldName != null))
            return new ValidationProblemDetails(
                errors
                    .GroupBy(e => e.FieldName!)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()))
            {
                Title = title,
                Status = status
            };

        return new ProblemDetails
        {
            Title = title,
            Status = status,
            Detail = DetailFor(errors),
            Type = TypeFor(errorType)
        };
    }

    private static int StatusFor(ErrorType type)
    {
        return type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            _ => throw new UnreachableException($"No status mapping for ErrorType '{type}'.")
        };
    }

    private static string TitleFor(ErrorType type)
    {
        return type switch
        {
            ErrorType.Validation => "One or more validation errors occurred",
            ErrorType.Conflict => "A conflict occurred",
            ErrorType.NotFound => "The resource was not found",
            _ => throw new UnreachableException($"No title mapping for ErrorType '{type}'.")
        };
    }

    private static string TypeFor(ErrorType type)
    {
        return type switch
        {
            ErrorType.Validation => BadRequestType,
            ErrorType.Conflict => ConflictType,
            ErrorType.NotFound => NotFoundType,
            _ => throw new UnreachableException($"No type mapping for ErrorType '{type}'.")
        };
    }


    private static string DetailFor(FieldError[] errors)
    {
        var fieldErrors = errors.Where(e => e.FieldName != null)
            .Select(f => new { name = f.FieldName, reason = f.Description })
            .ToArray();

        var nonFieldErrors = errors.Where(e => e.FieldName == null)
            .Select(e => e.Description)
            .ToArray();

        if (!fieldErrors.Any())
            return string.Join("; ", nonFieldErrors);

        var all = new[]
        {
            "One or more fields are invalid"
        }.Concat(nonFieldErrors);

        return string.Join("; ", all);
    }
}