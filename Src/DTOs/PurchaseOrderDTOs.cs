using System.Collections.Generic;

public enum PurchaseOrderStatus
{
    Draft = 1,       // Odoo: draft      (RFQ)
    Sent = 2,        // Odoo: sent       (RFQ Sent)
    ToApprove = 3,   // Odoo: to approve
    Purchase = 4,    // Odoo: purchase   (approved purchase order)
    Cancelled = 5    // Odoo: cancel
}

public enum UserRole
{
    Buyer = 1,    // Odoo: Purchase / User
    Manager = 2   // Odoo: Purchase / Administrator (group_purchase_manager)
}

// ---------- create ----------
public class PurchaseOrderLineDTO
{
    public int ProductID { get; set; }
    public decimal Quantity { get; set; }
    public decimal? UnitPrice { get; set; }   // null => product catalog price
    public decimal? TaxRate { get; set; }     // percent, null => 0

    public PurchaseOrderLineDTO() { }
}

public class PurchaseOrderDTO
{
    public int ID { get; set; }
    public int VendorID { get; set; }
    public int CreatedByUserID { get; set; }   // always overwritten from the X-User-Id header
    public List<PurchaseOrderLineDTO> Lines { get; set; } = new();

    public PurchaseOrderDTO() { }
}

// ---------- read ----------
public class PurchaseOrderLineViewDTO
{
    public int ID { get; set; }
    public int ProductID { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxRate { get; set; }
    public decimal LineUntaxed { get; set; }
    public decimal LineTax { get; set; }
    public decimal LineTotal { get; set; }
}

public class PurchaseOrderLogDTO
{
    public long ID { get; set; }
    public string? Action { get; set; }
    public string? FromStatusCode { get; set; }
    public string? ToStatusCode { get; set; }
    public int ActorUserID { get; set; }
    public string? ActorUserName { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PurchaseOrderViewDTO
{
    public int ID { get; set; }
    public string? Name { get; set; }
    public int VendorID { get; set; }
    public string? VendorName { get; set; }
    public int CreatedByUserID { get; set; }
    public string? CreatedByUserName { get; set; }
    public int StatusID { get; set; }
    public string? StatusCode { get; set; }
    public string? StatusName { get; set; }
    public decimal AmountUntaxed { get; set; }
    public decimal AmountTax { get; set; }
    public decimal AmountTotal { get; set; }
    public string? CurrencyCode { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public int? ApprovedByUserID { get; set; }
    public string? ApprovedByUserName { get; set; }
    public List<PurchaseOrderLineViewDTO>? Lines { get; set; }      // only in GetByID
    public List<PurchaseOrderLogDTO>? History { get; set; }          // only in GetByID

    public PurchaseOrderViewDTO() { }
}

// ---------- identity dependency (internal) ----------
public class UserDTO
{
    public int ID { get; set; }
    public string? UserName { get; set; }
    public string? FullName { get; set; }
    public int RoleID { get; set; }
    public string? RoleName { get; set; }
    public bool IsActive { get; set; }

    public bool IsManager => RoleID == (int)UserRole.Manager;

    public UserDTO() { }
}

// ---------- settings (Odoo res_company approval fields) ----------
public class CompanySettingsDTO
{
    public string? CurrencyCode { get; set; }
    public string ApprovalMode { get; set; } = "one_step";   // one_step | two_step
    public decimal ApprovalThreshold { get; set; }
    public bool PreventSelfApproval { get; set; }             // NEW rule switch

    public CompanySettingsDTO() { }
}

public class CompanySettingsUpdateDTO
{
    public string? ApprovalMode { get; set; }
    public decimal? ApprovalThreshold { get; set; }
    public bool? PreventSelfApproval { get; set; }

    public CompanySettingsUpdateDTO() { }
}
