using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/purchase-lookups")]
public sealed class PurchaseLookupsController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await PurchaseLookupsService.GetAsync(cancellationToken);
        return ApiResponseHelper.GenerateApiResponse(this, result.ErrorType, result);
    }
}
