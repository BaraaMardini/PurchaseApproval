using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System.Threading;
using System.Threading.Tasks;

[Route("api/purchase-settings")]
[ApiController]
public class PurchaseSettingsController : ControllerBase
{
private ActionResult MissingUser() =>
    ApiResponseHelper.GenerateApiResponse(
        this, ErrorType.Unauthorized,
        new ApiResult<object>(null, "Header X-User-Id is required.", ErrorType.Unauthorized));

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
[HttpGet(Name = "GetPurchaseSettings")]
public async Task<ActionResult> GetPurchaseSettings(
    [FromHeader(Name = "X-User-Id")] int? userId,
    CancellationToken cancellationToken)
{
    if (userId == null) return MissingUser();
    var result = await CompanySettingsService.GetSettingsAsync(userId.Value, cancellationToken);
    return ApiResponseHelper.GenerateApiResponse(this, result.ErrorType, result);
}

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
[HttpPut(Name = "UpdatePurchaseSettings")]
public async Task<ActionResult> UpdatePurchaseSettings(
    [FromBody] CompanySettingsUpdateDTO dto,
    [FromHeader(Name = "X-User-Id")] int? userId,
    CancellationToken cancellationToken)
{
    if (userId == null) return MissingUser();
    var result = await CompanySettingsService.UpdateSettingsAsync(dto, userId.Value, cancellationToken);
    return ApiResponseHelper.GenerateApiResponse(this, result.ErrorType, result);
}
}
