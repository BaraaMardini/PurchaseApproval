public static class UserService
{
    public static Task<ApiResult<List<PurchaseLookupUser>>> GetAllActiveUsersAsync(CancellationToken cancellationToken = default)
    {
        return UserData.GetAllActiveUsersAsync(cancellationToken);
    }
}
