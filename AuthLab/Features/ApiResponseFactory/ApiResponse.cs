namespace AuthLab.Features.ApiResponseFactory;

public class ApiResponse<T>
{
    public bool IsSuccess { get; }
    public T? Data { get; }
    public ApiError? Error { get; }

    private ApiResponse(T data)
    {
        IsSuccess = true;
        Data = data;
    }

    private ApiResponse(ApiError error)
    {
        IsSuccess = false;
        Error = error;
    }

    private ApiResponse()
    {
        IsSuccess = true;
    }

    public static ApiResponse<T> Success(T data) => new(data);

    public static ApiResponse<T> NoContent() => new();

    // Failure
    private static ApiResponse<T> Failure(ApiError error) => new(error);

    public static ApiResponse<T> BadRequest(string message) =>
        Failure(new ApiError("Bad Request", message, 400));

    public static ApiResponse<T> Validation(
        List<FluentValidation.Results.ValidationFailure> validationFailures
    )
    {
        var errorFields = validationFailures
            .GroupBy(e => e.PropertyName)
            .ToDictionary(e => e.Key, e => e.Select(m => m.ErrorMessage).ToArray());
        return Failure(
            new ApiError("Validation Error", "One Or more validation Failed", 422, errorFields)
        );
    }

    public static ApiResponse<T> Forbidden(
        string message = "You do not have permission to view this resource"
    ) => Failure(new ApiError("forbidden", message, 403));

    public static ApiResponse<T> NotFound(string message) =>
        Failure(new ApiError("forbidden", message, 404));

    public static ApiResponse<T> TooManyRequest(string message) =>
        Failure(new ApiError("Too Many Request", message, 429));
}

public sealed record ApiError(
    string Code,
    string Message,
    int StatusCode,
    Dictionary<string, string[]>? Fields = null
);
