public sealed record PurchaseLookupUser(int Id, string Name, bool IsManager);
public sealed record PurchaseLookupVendor(int Id, string Name);
public sealed record PurchaseLookupProduct(int Id, string Code, string Name, decimal UnitPrice);

public sealed record PurchaseLookups(
    List<PurchaseLookupUser> Users,
    List<PurchaseLookupVendor> Vendors,
    List<PurchaseLookupProduct> Products);
