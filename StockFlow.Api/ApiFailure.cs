using StockFlow.Application;

internal static class ApiFailure
{
    public static IResult ToResult(Failure error) => error.Kind switch
    {
        FailureKind.Invalid => Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: error.Detail),
        FailureKind.Missing => error.Detail is null ? Results.NotFound() : Results.Problem(statusCode: StatusCodes.Status404NotFound, detail: error.Detail),
        FailureKind.Conflict => Results.Problem(statusCode: StatusCodes.Status409Conflict, detail: error.Detail),
        FailureKind.Unauthenticated => Results.Unauthorized(),
        _ => throw new ArgumentOutOfRangeException(nameof(error))
    };
}
