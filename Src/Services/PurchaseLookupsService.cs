public static class PurchaseLookupsService
{
    public static Task<ApiResult<PurchaseLookups>> GetAsync(CancellationToken cancellationToken = default)
    {
        return PurchaseLookupsData.GetAsync(cancellationToken);
    }
}
