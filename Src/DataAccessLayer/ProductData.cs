using System.Data;
using ConnectionString;
using Microsoft.Data.SqlClient;

public static class ProductData
{
    public static async Task<ApiResult<List<PurchaseLookupProduct>>> GetAllProductsAsync(CancellationToken cancellationToken = default)
    {
        var items = new List<PurchaseLookupProduct>();
        try
        {
            await using var connection = new SqlConnection(connectionString._connectionString);
            await using var command = new SqlCommand("SP_GetAllProducts", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            await connection.OpenAsync(cancellationToken);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(ReadLookup(reader));
            }

            return new(items, null, ErrorType.None);
        }
        catch (SqlException)
        {
            return new(null, "Could not load purchase lookups.", ErrorType.DatabaseError);
        }
    }

    internal static PurchaseLookupProduct ReadLookup(SqlDataReader reader)
    {
        return new(reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetDecimal(3));
    }
}
