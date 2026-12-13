public static class ProductService
{
    public static Task<ApiResult<List<PurchaseLookupProduct>>> GetAllProductsAsync(CancellationToken cancellationToken = default)
    {
        return ProductData.GetAllProductsAsync(cancellationToken);
    }
}
