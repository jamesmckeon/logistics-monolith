using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Throughline.Common.Results;

namespace Throughline.Common.Presentation;

public static class FailedResultResponseMapper
{
    private const string SuccessfulResultMessage = "Cannot map a successful result to a failure response";

    public static IResult ToFailureResponse<T>(this Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.Succeeded)
            throw new InvalidOperationException(SuccessfulResultMessage);

        return ToFailureResponse(result.ErrorType.Value, result.ToProblemDetails());
    }

    public static IResult ToFailureResponse(this Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.Succeeded)
            throw new InvalidOperationException(SuccessfulResultMessage);

        return ToFailureResponse(result.ErrorType.Value, result.ToProblemDetails());
    }

    private static IResult ToFailureResponse(ErrorType errorType, ProblemDetails problem)
    {
        return errorType switch
        {
            ErrorType.Validation => TypedResults.BadRequest(problem),
            ErrorType.Conflict => TypedResults.Conflict(problem),
            ErrorType.NotFound => TypedResults.NotFound(problem),
            _ => throw new UnreachableException($"No status mapping for ErrorType '{errorType}'.")
        };
    }
}
