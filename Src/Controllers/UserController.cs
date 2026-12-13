using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/users")]
public sealed class UserController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult> GetAll(CancellationToken cancellationToken)
    {
        var result = await UserService.GetAllActiveUsersAsync(cancellationToken);
        return ApiResponseHelper.GenerateApiResponse(this, result.ErrorType, result);
    }
}
