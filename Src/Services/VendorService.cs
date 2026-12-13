public static class VendorService
{
    public static Task<ApiResult<List<PurchaseLookupVendor>>> GetAllVendorsAsync(CancellationToken cancellationToken = default)
    {
        return VendorData.GetAllVendorsAsync(cancellationToken);
    }
}
