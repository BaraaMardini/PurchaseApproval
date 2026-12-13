using Microsoft.AspNetCore.Mvc;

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
