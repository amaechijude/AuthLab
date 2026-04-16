namespace AuthLab.Features.ApiResponseFactory;

public static class ApiResponseExtention
{
    public static IResult ToMinimalApiResult<T>(this ApiResponse<T> result)
    {
        if (result.IsSuccess)
        {
            if (result.Data is null)
                return Results.NoContent();

            return Results.Ok(result.Data);
        }

        return Results.Json(result.Error, statusCode: result.Error?.StatusCode);
    }
}
