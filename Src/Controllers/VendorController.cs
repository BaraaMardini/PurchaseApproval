using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/vendors")]
public sealed class VendorController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult> GetAll(CancellationToken cancellationToken)
    {
        var result = await VendorService.GetAllVendorsAsync(cancellationToken);
        return ApiResponseHelper.GenerateApiResponse(this, result.ErrorType, result);
    }
}
