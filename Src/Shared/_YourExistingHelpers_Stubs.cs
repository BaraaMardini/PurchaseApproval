// =====================================================================
// STUBS ONLY - so this folder compiles standalone.
// In your real project DELETE this file and keep your own versions of:
//   ApiResult<T>, ErrorType, ErrorTypeMapper, ApiResponseHelper, connectionString
// but ADD these 4 members to your ErrorType enum + mapper + ApiResponseHelper:
//   Unauthorized = 6 (401), Forbidden = 7 (403), InvalidState = 8 (409), ValidationError = 9 (400)
// (numbers 8 and 9 are also returned by the stored procedures - keep them in sync).
// =====================================================================
using Microsoft.AspNetCore.Mvc;

namespace ConnectionString
{
    public static class connectionString
    {
        // must be settable (tests / Program.cs assign it)
        public static string _connectionString { get; set; } = "";
    }
}

public enum ErrorType
{
    None = 0,
    InvalidId = 1,
    NotFound = 2,
    BadRequest = 3,
    Conflict = 4,
    DatabaseError = 5,
    Unauthorized = 6,     // NEW
    Forbidden = 7,        // NEW
    InvalidState = 8,     // NEW
    ValidationError = 9   // NEW
}

public static class ErrorTypeMapper
{
    public static ErrorType GetErrorType(int code) =>
        Enum.IsDefined(typeof(ErrorType), code) ? (ErrorType)code : ErrorType.DatabaseError;
}

public class ApiResult<T>
{
    public T? Data { get; set; }
    public string? Message { get; set; }
    public ErrorType ErrorType { get; set; } = ErrorType.None;

    public ApiResult() { }
    public ApiResult(T? data, string? message, ErrorType errorType)
    {
        Data = data;
        Message = message;
        ErrorType = errorType;
    }
}

public static class ApiResponseHelper
{
    public static ActionResult GenerateApiResponse<T>(
        ControllerBase controller, ErrorType errorType, ApiResult<T> result,
        int? newID = null, string? routeName = null, string? routeParamName = null)
    {
        switch (errorType)
        {
            case ErrorType.None:
                if (newID.HasValue && routeName != null)
                    return controller.CreatedAtRoute(routeName, new Dictionary<string, object?> { [routeParamName ?? "id"] = newID.Value }, result);
                return controller.Ok(result);
            case ErrorType.NotFound:        return controller.NotFound(result);
            case ErrorType.InvalidId:
            case ErrorType.BadRequest:
            case ErrorType.ValidationError: return controller.BadRequest(result);
            case ErrorType.Unauthorized:    return controller.StatusCode(StatusCodes.Status401Unauthorized, result);
            case ErrorType.Forbidden:       return controller.StatusCode(StatusCodes.Status403Forbidden, result);
            case ErrorType.Conflict:
            case ErrorType.InvalidState:    return controller.Conflict(result);
            default:                        return controller.StatusCode(StatusCodes.Status500InternalServerError, result);
        }
    }
}
