using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

public static class PurchaseOrderService
{
// ------------------------------------------------------------------ helpers
private static ApiResult<T> Fail<T>(string message, ErrorType errorType) =>
    new ApiResult<T>(default, message, errorType);

private static ApiResult<TOut> Propagate<TOut, TIn>(ApiResult<TIn> r) =>
    new ApiResult<TOut>(default, r.Message, r.ErrorType);

/// <summary>Identity dependency: resolves the acting user (401 unknown, 403 inactive).</summary>
private static async Task<ApiResult<UserDTO>> LoadActorAsync(int userId, CancellationToken ct)
{
    var r = await UserData.GetUserByIDAsync(userId, ct);
    if (r.ErrorType == ErrorType.NotFound)
        return Fail<UserDTO>("Unknown user.", ErrorType.Unauthorized);
    if (r.ErrorType != ErrorType.None || r.Data == null)
        return r;
    if (!r.Data.IsActive)
        return Fail<UserDTO>("User is inactive.", ErrorType.Forbidden);
    return r;
}

private static async Task<ApiResult<PurchaseOrderViewDTO>> ReloadAsync(int id, string message, CancellationToken ct)
{
    var r = await PurchaseOrderData.GetPurchaseOrderByIDAsync(id, ct);
    if (r.ErrorType == ErrorType.None) r.Message = message;
    return r;
}

// ------------------------------------------------------------------ queries
public static async Task<ApiResult<List<PurchaseOrderViewDTO>>> GetAllPurchaseOrdersAsync(
    string? status,
    CancellationToken cancellationToken = default)
{
    var result = await PurchaseOrderData.GetAllPurchaseOrdersAsync(status, cancellationToken);

    if (result.ErrorType != ErrorType.None)
        return result;

    if (result.Data == null || result.Data.Count == 0)
    {
        return new ApiResult<List<PurchaseOrderViewDTO>>(
            null,
            "No purchase orders found.",
            ErrorType.NotFound
        );
    }

    return new ApiResult<List<PurchaseOrderViewDTO>>(
        result.Data,
        "Purchase orders retrieved successfully.",
        ErrorType.None
    );
}

public static async Task<ApiResult<PurchaseOrderViewDTO>> GetPurchaseOrderByIDAsync(
    int ID,
    CancellationToken cancellationToken = default)
{
    return await PurchaseOrderData.GetPurchaseOrderByIDAsync(ID, cancellationToken);
}

// ------------------------------------------------------------------ commands
/// <summary>Start of the process: any active user creates a draft order (Odoo: RFQ).</summary>
public static async Task<ApiResult<PurchaseOrderDTO>> AddPurchaseOrderAsync(
    PurchaseOrderDTO dto,
    int actorUserID,
    CancellationToken cancellationToken = default)
{
    if (dto == null)
        return Fail<PurchaseOrderDTO>("Purchase order cannot be null.", ErrorType.InvalidId);

    var actor = await LoadActorAsync(actorUserID, cancellationToken);
    if (actor.ErrorType != ErrorType.None)
        return Propagate<PurchaseOrderDTO, UserDTO>(actor);

    if (dto.VendorID <= 0)
        return Fail<PurchaseOrderDTO>("VendorID is required.", ErrorType.ValidationError);
    if (dto.Lines == null || dto.Lines.Count == 0)
        return Fail<PurchaseOrderDTO>("At least one order line is required.", ErrorType.ValidationError);
    if (dto.Lines.Any(l => l.ProductID <= 0 || l.Quantity <= 0
                           || (l.UnitPrice.HasValue && l.UnitPrice.Value < 0)
                           || (l.TaxRate.HasValue && (l.TaxRate.Value < 0 || l.TaxRate.Value > 100))))
        return Fail<PurchaseOrderDTO>(
            "Invalid line: product required, quantity > 0, price >= 0, tax rate between 0 and 100.",
            ErrorType.ValidationError);

    dto.CreatedByUserID = actor.Data!.ID;          // never trust the body
    return await PurchaseOrderData.AddPurchaseOrderAsync(dto, cancellationToken);
}

/// <summary>draft -> sent  (Odoo: action_rfq_send / _mark_rfqs_as_sent).</summary>
public static async Task<ApiResult<PurchaseOrderViewDTO>> SendAsync(
    int id, int actorUserID, CancellationToken cancellationToken = default)
{
    var actor = await LoadActorAsync(actorUserID, cancellationToken);
    if (actor.ErrorType != ErrorType.None)
        return Propagate<PurchaseOrderViewDTO, UserDTO>(actor);

    var orderRes = await PurchaseOrderData.GetPurchaseOrderByIDAsync(id, cancellationToken);
    if (orderRes.ErrorType != ErrorType.None)
        return orderRes;

    var current = (PurchaseOrderStatus)orderRes.Data!.StatusID;
    if (current != PurchaseOrderStatus.Draft)
        return Fail<PurchaseOrderViewDTO>(
            $"Only a draft order can be sent (current status: {orderRes.Data.StatusCode}).", ErrorType.InvalidState);

    var t = await PurchaseOrderData.TransitionAsync(
        id, current, PurchaseOrderStatus.Sent, "send", actor.Data!.ID, null, cancellationToken);
    if (t.ErrorType != ErrorType.None)
        return Propagate<PurchaseOrderViewDTO, bool>(t);

    return await ReloadAsync(id, "Purchase order marked as sent.", cancellationToken);
}

/// <summary>
/// draft|sent -> purchase  or  to approve.   Odoo: button_confirm (purchase_order.py:708).
/// The decision is ApprovalPolicy.IsApprovalAllowed (Odoo: _approval_allowed).
/// </summary>
public static async Task<ApiResult<PurchaseOrderViewDTO>> ConfirmAsync(
    int id, int actorUserID, CancellationToken cancellationToken = default)
{
    var actorRes = await LoadActorAsync(actorUserID, cancellationToken);
    if (actorRes.ErrorType != ErrorType.None)
        return Propagate<PurchaseOrderViewDTO, UserDTO>(actorRes);
    var actor = actorRes.Data!;

    var orderRes = await PurchaseOrderData.GetPurchaseOrderByIDAsync(id, cancellationToken);
    if (orderRes.ErrorType != ErrorType.None)
        return orderRes;
    var order = orderRes.Data!;

    // Odoo silently skips orders not in draft/sent; here the invalid transition is rejected explicitly.
    var current = (PurchaseOrderStatus)order.StatusID;
    if (current != PurchaseOrderStatus.Draft && current != PurchaseOrderStatus.Sent)
        return Fail<PurchaseOrderViewDTO>(
            $"Only a draft or sent order can be confirmed (current status: {order.StatusCode}).", ErrorType.InvalidState);

    var settingsRes = await CompanySettingsData.GetSettingsAsync(cancellationToken);
    if (settingsRes.ErrorType != ErrorType.None)
        return Propagate<PurchaseOrderViewDTO, CompanySettingsDTO>(settingsRes);
    var settings = settingsRes.Data!;

    bool allowed = ApprovalPolicy.IsApprovalAllowed(order.AmountTotal, actor, order.CreatedByUserID, settings);
    var next = allowed ? PurchaseOrderStatus.Purchase : PurchaseOrderStatus.ToApprove;

    // automatic approval (below the limit / one_step) has no approver; a manager's approval does
    int? approvedBy = (allowed && ApprovalPolicy.RequiresApproval(order.AmountTotal, settings)) ? actor.ID : null;

    var t = await PurchaseOrderData.TransitionAsync(
        id, current, next, "confirm", actor.ID, approvedBy, cancellationToken);
    if (t.ErrorType != ErrorType.None)
        return Propagate<PurchaseOrderViewDTO, bool>(t);

    return await ReloadAsync(id,
        allowed ? "Purchase order confirmed and approved." : "Purchase order is waiting for manager approval.",
        cancellationToken);
}

/// <summary>
/// to approve -> purchase.   Odoo: button_approve (purchase_order.py:698) + the button
/// restricted with groups="purchase.group_purchase_manager" (purchase_views.xml:117).
/// Odoo hides the button in the UI only; here the server enforces it.
/// </summary>
public static async Task<ApiResult<PurchaseOrderViewDTO>> ApproveAsync(
    int id, int actorUserID, CancellationToken cancellationToken = default)
{
    var actorRes = await LoadActorAsync(actorUserID, cancellationToken);
    if (actorRes.ErrorType != ErrorType.None)
        return Propagate<PurchaseOrderViewDTO, UserDTO>(actorRes);
    var actor = actorRes.Data!;

    // 1) permission
    if (!actor.IsManager)
        return Fail<PurchaseOrderViewDTO>("Only a purchase manager can approve an order.", ErrorType.Forbidden);

    // 2) record exists
    var orderRes = await PurchaseOrderData.GetPurchaseOrderByIDAsync(id, cancellationToken);
    if (orderRes.ErrorType != ErrorType.None)
        return orderRes;
    var order = orderRes.Data!;

    // 3) valid state transition
    var current = (PurchaseOrderStatus)order.StatusID;
    if (current != PurchaseOrderStatus.ToApprove)
        return Fail<PurchaseOrderViewDTO>(
            $"Only an order waiting for approval can be approved (current status: {order.StatusCode}).",
            ErrorType.InvalidState);

    // 4) NEW RULE: no self-approval
    var settingsRes = await CompanySettingsData.GetSettingsAsync(cancellationToken);
    if (settingsRes.ErrorType != ErrorType.None)
        return Propagate<PurchaseOrderViewDTO, CompanySettingsDTO>(settingsRes);

    if (!ApprovalPolicy.IsApprovalAllowed(order.AmountTotal, actor, order.CreatedByUserID, settingsRes.Data!))
        return Fail<PurchaseOrderViewDTO>(
            "You cannot approve a purchase order that you created yourself.", ErrorType.Forbidden);

    var t = await PurchaseOrderData.TransitionAsync(
        id, current, PurchaseOrderStatus.Purchase, "approve", actor.ID, actor.ID, cancellationToken);
    if (t.ErrorType != ErrorType.None)
        return Propagate<PurchaseOrderViewDTO, bool>(t);

    return await ReloadAsync(id, "Purchase order approved.", cancellationToken);
}

/// <summary>draft|sent|to approve -> cancel.  Odoo: button_cancel (invoice/lock checks are out of scope).</summary>
public static async Task<ApiResult<PurchaseOrderViewDTO>> CancelAsync(
    int id, int actorUserID, CancellationToken cancellationToken = default)
{
    var actor = await LoadActorAsync(actorUserID, cancellationToken);
    if (actor.ErrorType != ErrorType.None)
        return Propagate<PurchaseOrderViewDTO, UserDTO>(actor);

    var orderRes = await PurchaseOrderData.GetPurchaseOrderByIDAsync(id, cancellationToken);
    if (orderRes.ErrorType != ErrorType.None)
        return orderRes;

    var current = (PurchaseOrderStatus)orderRes.Data!.StatusID;
    if (current == PurchaseOrderStatus.Purchase || current == PurchaseOrderStatus.Cancelled)
        return Fail<PurchaseOrderViewDTO>(
            $"An order in status '{orderRes.Data.StatusCode}' cannot be cancelled here.", ErrorType.InvalidState);

    var t = await PurchaseOrderData.TransitionAsync(
        id, current, PurchaseOrderStatus.Cancelled, "cancel", actor.Data!.ID, null, cancellationToken);
    if (t.ErrorType != ErrorType.None)
        return Propagate<PurchaseOrderViewDTO, bool>(t);

    return await ReloadAsync(id, "Purchase order cancelled.", cancellationToken);
}
}
