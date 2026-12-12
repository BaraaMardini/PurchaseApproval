/// <summary>
/// Pure business rules (no database, no HTTP) - unit-testable.
///
/// Odoo original (purchase/models/purchase_order.py : _approval_allowed, line 1332):
///     one_step
///     OR (two_step AND amount_total < po_double_validation_amount)
///     OR user.has_group('purchase.group_purchase_manager')
///
/// Rewritten as:  allowed = !RequiresApproval  OR  isManager      (same truth table)
///
/// NEW RULE (PreventSelfApproval): when an approval is required, the manager who
/// created the order cannot be the one who approves it.
/// </summary>
public static class ApprovalPolicy
{
    public const string OneStep = "one_step";
    public const string TwoStep = "two_step";

    /// <summary>True when a human approval is needed (two_step and amount at or above the limit).</summary>
    public static bool RequiresApproval(decimal amountTotal, CompanySettingsDTO settings) =>
        settings.ApprovalMode == TwoStep && amountTotal >= settings.ApprovalThreshold;

    /// <summary>May <paramref name="actor"/> move this order straight to 'purchase'?</summary>
    public static bool IsApprovalAllowed(
        decimal amountTotal, UserDTO actor, int createdByUserID, CompanySettingsDTO settings)
    {
        if (!RequiresApproval(amountTotal, settings))
            return true;                                   // one_step, or two_step below the limit

        if (!actor.IsManager)
            return false;                                  // Odoo: group_purchase_manager

        if (settings.PreventSelfApproval && actor.ID == createdByUserID)
            return false;                                  // NEW RULE

        return true;
    }
}
