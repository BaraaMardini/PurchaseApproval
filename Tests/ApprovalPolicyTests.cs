using Xunit;

/// <summary>Pure rule tests - no database needed.</summary>
public class ApprovalPolicyTests
{
    private static CompanySettingsDTO Settings(string mode = "two_step", decimal limit = 5000m, bool noSelf = false) =>
        new() { ApprovalMode = mode, ApprovalThreshold = limit, PreventSelfApproval = noSelf, CurrencyCode = "USD" };

    private static UserDTO Buyer(int id = 1) => new() { ID = id, RoleID = (int)UserRole.Buyer, IsActive = true };
    private static UserDTO Manager(int id = 2) => new() { ID = id, RoleID = (int)UserRole.Manager, IsActive = true };

    // ---- baseline: same truth table as Odoo _approval_allowed ----
    [Theory]
    [InlineData("one_step", 1_000_000, false, true)]   // one step: always allowed
    [InlineData("two_step", 1035, false, true)]        // below limit: allowed for a buyer
    [InlineData("two_step", 4999.99, false, true)]
    [InlineData("two_step", 5000, false, false)]       // exactly the limit: needs approval (Odoo uses strict <)
    [InlineData("two_step", 55200, false, false)]      // above the limit, buyer: not allowed
    [InlineData("two_step", 5000, true, true)]         // manager: allowed
    [InlineData("two_step", 270825, true, true)]
    public void Baseline_TruthTable(string mode, double amount, bool isManager, bool expected)
    {
        var actor = isManager ? Manager() : Buyer();
        var allowed = ApprovalPolicy.IsApprovalAllowed((decimal)amount, actor, createdByUserID: 1, Settings(mode));
        Assert.Equal(expected, allowed);
    }

    // ---- new rule: before / after ----
    [Fact]
    public void ManagerOwnLargeOrder_BeforeRule_IsAllowed()
    {
        var admin = Manager(2);
        Assert.True(ApprovalPolicy.IsApprovalAllowed(9936m, admin, createdByUserID: 2, Settings(noSelf: false)));
    }

    [Fact]
    public void ManagerOwnLargeOrder_AfterRule_IsNotAllowed()
    {
        var admin = Manager(2);
        Assert.False(ApprovalPolicy.IsApprovalAllowed(9936m, admin, createdByUserID: 2, Settings(noSelf: true)));
    }

    [Fact]
    public void AnotherManager_AfterRule_IsAllowed()
    {
        var other = Manager(3);
        Assert.True(ApprovalPolicy.IsApprovalAllowed(9936m, other, createdByUserID: 2, Settings(noSelf: true)));
    }

    [Fact]
    public void ManagerOwnSmallOrder_AfterRule_StillAllowed()      // rule only applies when approval is required
    {
        var admin = Manager(2);
        Assert.True(ApprovalPolicy.IsApprovalAllowed(322m, admin, createdByUserID: 2, Settings(noSelf: true)));
    }

    [Fact]
    public void OneStep_AfterRule_Unaffected()
    {
        var admin = Manager(2);
        Assert.True(ApprovalPolicy.IsApprovalAllowed(9936m, admin, createdByUserID: 2, Settings("one_step", noSelf: true)));
    }
}
