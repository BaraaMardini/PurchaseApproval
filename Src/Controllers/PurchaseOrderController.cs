using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System.Threading;
using System.Threading.Tasks;

// Identity: the acting user comes from the X-User-Id header (stand-in for real authentication,
// see README). 1 = buyer, 2 = admin (manager), 3 = manager2.
[Route("api/purchase-orders")]
[ApiController]
public class PurchaseOrderController : ControllerBase
{
private ActionResult MissingUser() =>
    ApiResponseHelper.GenerateApiResponse(
        this, ErrorType.Unauthorized,
        new ApiResult<object>(null, "Header X-User-Id is required.", ErrorType.Unauthorized));

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
[HttpGet("all", Name = "GetAllPurchaseOrders")]
public async Task<ActionResult> GetAllPurchaseOrders(
    [FromQuery] string? status,
    CancellationToken cancellationToken)
{
    var result = await PurchaseOrderService.GetAllPurchaseOrdersAsync(status, cancellationToken);
    return ApiResponseHelper.GenerateApiResponse(this, result.ErrorType, result);
}

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
[HttpGet("{id}", Name = "GetPurchaseOrderByID")]
public async Task<ActionResult> GetPurchaseOrderByID(
    int id,
    CancellationToken cancellationToken)
{
    var result = await PurchaseOrderService.GetPurchaseOrderByIDAsync(id, cancellationToken);
    return ApiResponseHelper.GenerateApiResponse(this, result.ErrorType, result);
}

    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
[HttpPost(Name = "AddPurchaseOrder")]
public async Task<ActionResult> AddPurchaseOrder(
    [FromBody] PurchaseOrderDTO dto,
    [FromHeader(Name = "X-User-Id")] int? userId,
    CancellationToken cancellationToken)
{
    if (userId == null) return MissingUser();

    var result = await PurchaseOrderService.AddPurchaseOrderAsync(dto, userId.Value, cancellationToken);

    return ApiResponseHelper.GenerateApiResponse(
        this,
        result.ErrorType,
        result,
        newID: result.Data?.ID,
        routeName: nameof(GetPurchaseOrderByID), routeParamName: "id");
}

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
[HttpPost("{id}/send", Name = "SendPurchaseOrder")]
public async Task<ActionResult> SendPurchaseOrder(
    int id,
    [FromHeader(Name = "X-User-Id")] int? userId,
    CancellationToken cancellationToken)
{
    if (userId == null) return MissingUser();
    var result = await PurchaseOrderService.SendAsync(id, userId.Value, cancellationToken);
    return ApiResponseHelper.GenerateApiResponse(this, result.ErrorType, result);
}

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
[HttpPost("{id}/confirm", Name = "ConfirmPurchaseOrder")]
public async Task<ActionResult> ConfirmPurchaseOrder(
    int id,
    [FromHeader(Name = "X-User-Id")] int? userId,
    CancellationToken cancellationToken)
{
    if (userId == null) return MissingUser();
    var result = await PurchaseOrderService.ConfirmAsync(id, userId.Value, cancellationToken);
    return ApiResponseHelper.GenerateApiResponse(this, result.ErrorType, result);
}

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
[HttpPost("{id}/approve", Name = "ApprovePurchaseOrder")]
public async Task<ActionResult> ApprovePurchaseOrder(
    int id,
    [FromHeader(Name = "X-User-Id")] int? userId,
    CancellationToken cancellationToken)
{
    if (userId == null) return MissingUser();
    var result = await PurchaseOrderService.ApproveAsync(id, userId.Value, cancellationToken);
    return ApiResponseHelper.GenerateApiResponse(this, result.ErrorType, result);
}

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
[HttpPost("{id}/cancel", Name = "CancelPurchaseOrder")]
public async Task<ActionResult> CancelPurchaseOrder(
    int id,
    [FromHeader(Name = "X-User-Id")] int? userId,
    CancellationToken cancellationToken)
{
    if (userId == null) return MissingUser();
    var result = await PurchaseOrderService.CancelAsync(id, userId.Value, cancellationToken);
    return ApiResponseHelper.GenerateApiResponse(this, result.ErrorType, result);
}
}
