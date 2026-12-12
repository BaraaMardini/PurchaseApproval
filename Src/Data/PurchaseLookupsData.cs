using ConnectionString;
using Microsoft.Data.SqlClient;

public sealed record PurchaseLookupUser(int Id, string Name, bool IsManager);
public sealed record PurchaseLookupVendor(int Id, string Name);
public sealed record PurchaseLookupProduct(int Id, string Code, string Name, decimal UnitPrice);
public sealed record PurchaseLookups(
    List<PurchaseLookupUser> Users, List<PurchaseLookupVendor> Vendors, List<PurchaseLookupProduct> Products);

public static class PurchaseLookupsData
{
    public static async Task<ApiResult<PurchaseLookups>> GetAsync(CancellationToken ct)
    {
        var result = new PurchaseLookups(new(), new(), new());
        try
        {
            await using var connection = new SqlConnection(connectionString._connectionString);
            await using var command = new SqlCommand("""
                SELECT ID, FullName, RoleID FROM dbo.Users WHERE IsActive = 1 ORDER BY ID;
                SELECT ID, Name FROM dbo.Vendors ORDER BY Name;
                SELECT ID, Code, Name, UnitPrice FROM dbo.Products ORDER BY Name;
                """, connection);
            await connection.OpenAsync(ct);
            await using var reader = await command.ExecuteReaderAsync(ct);

            while (await reader.ReadAsync(ct))
                result.Users.Add(new(reader.GetInt32(0), reader.GetString(1),
                    reader.GetInt32(2) == (int)UserRole.Manager));
            await reader.NextResultAsync(ct);
            while (await reader.ReadAsync(ct))
                result.Vendors.Add(new(reader.GetInt32(0), reader.GetString(1)));
            await reader.NextResultAsync(ct);
            while (await reader.ReadAsync(ct))
                result.Products.Add(new(reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetDecimal(3)));
            return new(result, null, ErrorType.None);
        }
        catch (SqlException)
        {
            return new(null, "Could not load purchase lookups.", ErrorType.DatabaseError);
        }
    }
}
