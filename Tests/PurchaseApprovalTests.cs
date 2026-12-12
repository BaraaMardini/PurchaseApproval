using Microsoft.Data.SqlClient;
using Xunit;
using ConnectionString;

// Integration tests: they run the REAL service + data + stored procedures against SQL Server
// and verify the PERSISTED state by querying the tables directly.
// Set the environment variable PURCHASE_TEST_CONNECTION to a connection string of PurchaseApprovalDb
// (run Database/01..03 first). WARNING: every test wipes the orders tables.

public sealed class SqlFactAttribute : FactAttribute
{
    public SqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PURCHASE_TEST_CONNECTION")))
            Skip = "Set PURCHASE_TEST_CONNECTION to run database tests.";
    }
}

public sealed class SqlTheoryAttribute : TheoryAttribute
{
    public SqlTheoryAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PURCHASE_TEST_CONNECTION")))
            Skip = "Set PURCHASE_TEST_CONNECTION to run database tests.";
    }
}

public class PurchaseApprovalTests
{
    private const int Buyer = 1, Admin = 2, Manager2 = 3;        // seeded users
    private const int Vendor = 1;
    private const int WasteBasket = 1, StorageBox = 2, Heater = 3; // seeded products

    // ------------------------------------------------------------- helpers
    private static string Conn => Environment.GetEnvironmentVariable("PURCHASE_TEST_CONNECTION") ?? "";

    private static async Task ResetAsync(bool preventSelfApproval)
    {
        connectionString._connectionString = Conn;
        await using var c = new SqlConnection(Conn);
        await c.OpenAsync();
        await using var cmd = new SqlCommand(@"
            DELETE FROM dbo.PurchaseOrderLog;
            DELETE FROM dbo.PurchaseOrderLines;
            DELETE FROM dbo.PurchaseOrders;
            ALTER SEQUENCE dbo.PurchaseOrderNumberSeq RESTART WITH 1;
            UPDATE dbo.CompanySettings
               SET ApprovalMode = 'two_step', ApprovalThreshold = 5000, PreventSelfApproval = @rule
             WHERE ID = 1;", c);
        cmd.Parameters.AddWithValue("@rule", preventSelfApproval);
        await cmd.ExecuteNonQueryAsync();
    }

    private record Persisted(int StatusID, DateTime? ApprovedAt, int? ApprovedBy, decimal Total, int LogRows);

    private static async Task<Persisted> ReadAsync(int orderId)
    {
        await using var c = new SqlConnection(Conn);
        await c.OpenAsync();
        await using var cmd = new SqlCommand(@"
            SELECT StatusID, ApprovedAt, ApprovedByUserID, AmountTotal,
                   (SELECT COUNT(*) FROM dbo.PurchaseOrderLog WHERE PurchaseOrderID = @id)
            FROM dbo.PurchaseOrders WHERE ID = @id", c);
        cmd.Parameters.AddWithValue("@id", orderId);
        await using var r = await cmd.ExecuteReaderAsync();
        Assert.True(await r.ReadAsync());
        return new Persisted(
            r.GetInt32(0),
            r.IsDBNull(1) ? null : r.GetDateTime(1),
            r.IsDBNull(2) ? null : r.GetInt32(2),
            r.GetDecimal(3),
            r.GetInt32(4));
    }

    private static async Task<int> CreateAsync(int userId, int productId, decimal qty, decimal price, decimal tax)
    {
        var res = await PurchaseOrderService.AddPurchaseOrderAsync(new PurchaseOrderDTO
        {
            VendorID = Vendor,
            Lines = { new PurchaseOrderLineDTO { ProductID = productId, Quantity = qty, UnitPrice = price, TaxRate = tax } }
        }, userId);
        Assert.Equal(ErrorType.None, res.ErrorType);
        return res.Data!.ID;
    }

    // amounts from the Odoo trial
    private static Task<int> SmallOrder(int user) => CreateAsync(user, WasteBasket, 90, 10.00m, 15);     // 1,035.00 (P00013)
    private static Task<int> LargeOrder(int user) => CreateAsync(user, Heater, 60, 800.00m, 15);         // 55,200.00 (P00016)
    private static Task<int> MediumOrder(int user) => CreateAsync(user, StorageBox, 600, 14.40m, 15);    // 9,936.00 (P00017)

    private const int Draft = 1, ToApprove = 3, Purchase = 4;

    // ============================================================ BASELINE (must pass with the rule OFF and ON)

    [SqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Totals_AreComputedAndPersisted(bool rule)
    {
        await ResetAsync(rule);
        var id = await SmallOrder(Buyer);
        var p = await ReadAsync(id);
        Assert.Equal(1035.00m, p.Total);
        Assert.Equal(Draft, p.StatusID);
        Assert.Equal(1, p.LogRows);
    }

    [SqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SuccessPath_SmallOrder_IsApprovedAutomatically(bool rule)
    {
        await ResetAsync(rule);
        var id = await SmallOrder(Buyer);

        var res = await PurchaseOrderService.ConfirmAsync(id, Buyer);

        Assert.Equal(ErrorType.None, res.ErrorType);
        var p = await ReadAsync(id);
        Assert.Equal(Purchase, p.StatusID);
        Assert.NotNull(p.ApprovedAt);
        Assert.Null(p.ApprovedBy);               // automatic approval has no approver
        Assert.Equal(2, p.LogRows);
    }

    [SqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SuccessPath_LargeOrder_WaitsThenManagerApproves(bool rule)
    {
        await ResetAsync(rule);
        var id = await LargeOrder(Buyer);

        var confirm = await PurchaseOrderService.ConfirmAsync(id, Buyer);
        Assert.Equal(ErrorType.None, confirm.ErrorType);
        var waiting = await ReadAsync(id);
        Assert.Equal(ToApprove, waiting.StatusID);
        Assert.Null(waiting.ApprovedAt);

        var approve = await PurchaseOrderService.ApproveAsync(id, Admin);
        Assert.Equal(ErrorType.None, approve.ErrorType);
        var done = await ReadAsync(id);
        Assert.Equal(Purchase, done.StatusID);
        Assert.NotNull(done.ApprovedAt);
        Assert.Equal(Admin, done.ApprovedBy);
        Assert.Equal(3, done.LogRows);
    }

    [SqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rejection_Buyer_CannotApprove_StateUnchanged(bool rule)
    {
        await ResetAsync(rule);
        var id = await LargeOrder(Buyer);
        await PurchaseOrderService.ConfirmAsync(id, Buyer);
        var before = await ReadAsync(id);

        var res = await PurchaseOrderService.ApproveAsync(id, Buyer);

        Assert.Equal(ErrorType.Forbidden, res.ErrorType);
        Assert.Equal(before, await ReadAsync(id));      // nothing changed in the database
    }

    [SqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidTransition_ApproveAlreadyApproved_IsRejected(bool rule)
    {
        await ResetAsync(rule);
        var id = await LargeOrder(Buyer);
        await PurchaseOrderService.ConfirmAsync(id, Buyer);
        await PurchaseOrderService.ApproveAsync(id, Admin);
        var before = await ReadAsync(id);

        var res = await PurchaseOrderService.ApproveAsync(id, Manager2);

        Assert.Equal(ErrorType.InvalidState, res.ErrorType);
        Assert.Equal(before, await ReadAsync(id));      // approver/date not overwritten
    }

    [SqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidTransition_ConfirmAlreadyApproved_IsRejected(bool rule)
    {
        await ResetAsync(rule);
        var id = await SmallOrder(Buyer);
        await PurchaseOrderService.ConfirmAsync(id, Buyer);
        var before = await ReadAsync(id);

        var res = await PurchaseOrderService.ConfirmAsync(id, Admin);

        Assert.Equal(ErrorType.InvalidState, res.ErrorType);
        Assert.Equal(before, await ReadAsync(id));
    }

    [SqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidTransition_ApproveDraft_IsRejected(bool rule)
    {
        await ResetAsync(rule);
        var id = await LargeOrder(Buyer);                // still draft

        var res = await PurchaseOrderService.ApproveAsync(id, Admin);

        Assert.Equal(ErrorType.InvalidState, res.ErrorType);
        Assert.Equal(Draft, (await ReadAsync(id)).StatusID);
    }

    [SqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Boundary_AmountEqualToLimit_RequiresApproval(bool rule)
    {
        await ResetAsync(rule);
        var id = await CreateAsync(Buyer, StorageBox, 1, 5000.00m, 0);   // total = 5,000.00

        await PurchaseOrderService.ConfirmAsync(id, Buyer);

        Assert.Equal(ToApprove, (await ReadAsync(id)).StatusID);
    }

    [SqlFact]
    public async Task UnknownUser_IsRejected_NothingCreated()
    {
        await ResetAsync(false);
        var res = await PurchaseOrderService.AddPurchaseOrderAsync(new PurchaseOrderDTO
        {
            VendorID = Vendor,
            Lines = { new PurchaseOrderLineDTO { ProductID = WasteBasket, Quantity = 1 } }
        }, actorUserID: 999);
        Assert.Equal(ErrorType.Unauthorized, res.ErrorType);
    }

    // ============================================================ NEW RULE: before / after

    [SqlFact]
    public async Task NewRule_Before_ManagerApprovesOwnLargeOrder_Immediately()      // Odoo P00017
    {
        await ResetAsync(preventSelfApproval: false);
        var id = await MediumOrder(Admin);

        var res = await PurchaseOrderService.ConfirmAsync(id, Admin);

        Assert.Equal(ErrorType.None, res.ErrorType);
        var p = await ReadAsync(id);
        Assert.Equal(Purchase, p.StatusID);              // went straight to purchase
        Assert.Equal(Admin, p.ApprovedBy);               // approved by the creator himself
    }

    [SqlFact]
    public async Task NewRule_After_ManagerOwnLargeOrder_WaitsForAnotherManager()
    {
        await ResetAsync(preventSelfApproval: true);
        var id = await MediumOrder(Admin);

        // confirm by the creator -> must wait
        var confirm = await PurchaseOrderService.ConfirmAsync(id, Admin);
        Assert.Equal(ErrorType.None, confirm.ErrorType);
        var waiting = await ReadAsync(id);
        Assert.Equal(ToApprove, waiting.StatusID);
        Assert.Null(waiting.ApprovedAt);

        // creator tries to approve -> rejected, still waiting
        var self = await PurchaseOrderService.ApproveAsync(id, Admin);
        Assert.Equal(ErrorType.Forbidden, self.ErrorType);
        Assert.Equal(waiting, await ReadAsync(id));

        // a different manager approves -> ok
        var other = await PurchaseOrderService.ApproveAsync(id, Manager2);
        Assert.Equal(ErrorType.None, other.ErrorType);
        var done = await ReadAsync(id);
        Assert.Equal(Purchase, done.StatusID);
        Assert.Equal(Manager2, done.ApprovedBy);
    }

    [SqlFact]
    public async Task NewRule_After_ManagerOwnSmallOrder_StillAutoApproved()
    {
        await ResetAsync(preventSelfApproval: true);
        var id = await SmallOrder(Admin);

        await PurchaseOrderService.ConfirmAsync(id, Admin);

        Assert.Equal(Purchase, (await ReadAsync(id)).StatusID);
    }

    [SqlFact]
    public async Task NewRule_Switch_OnlyManagerCanChange()
    {
        await ResetAsync(preventSelfApproval: false);

        var byBuyer = await CompanySettingsService.UpdateSettingsAsync(
            new CompanySettingsUpdateDTO { PreventSelfApproval = true }, Buyer);
        Assert.Equal(ErrorType.Forbidden, byBuyer.ErrorType);
        Assert.False((await CompanySettingsService.GetSettingsAsync(Admin)).Data!.PreventSelfApproval);

        var byAdmin = await CompanySettingsService.UpdateSettingsAsync(
            new CompanySettingsUpdateDTO { PreventSelfApproval = true }, Admin);
        Assert.Equal(ErrorType.None, byAdmin.ErrorType);
        Assert.True((await CompanySettingsService.GetSettingsAsync(Admin)).Data!.PreventSelfApproval);
    }
}
