using System.Data;
using ConnectionString;
using Microsoft.Data.SqlClient;

public static class PurchaseLookupsData
{
    public static async Task<ApiResult<PurchaseLookups>> GetAsync(CancellationToken ct)
    {
        var result = new PurchaseLookups(new(), new(), new());
        try
        {
            await using var connection = new SqlConnection(connectionString._connectionString);
            await using var command = new SqlCommand("SP_GetPurchaseLookups", connection) { CommandType = CommandType.StoredProcedure };
            await connection.OpenAsync(ct);
            await using var reader = await command.ExecuteReaderAsync(ct);

            while (await reader.ReadAsync(ct))
                result.Users.Add(UserData.ReadLookup(reader));
            await reader.NextResultAsync(ct);
            while (await reader.ReadAsync(ct))
                result.Vendors.Add(VendorData.ReadLookup(reader));
            await reader.NextResultAsync(ct);
            while (await reader.ReadAsync(ct))
                result.Products.Add(ProductData.ReadLookup(reader));
            return new(result, null, ErrorType.None);
        }
        catch (SqlException)
        {
            return new(null, "Could not load purchase lookups.", ErrorType.DatabaseError);
        }
    }
}
