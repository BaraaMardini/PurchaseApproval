using System;
using System.Data;
using Microsoft.Data.SqlClient;
using System.Threading;
using System.Threading.Tasks;

using ConnectionString;

// Identity dependency: in a real system this would call the identity module.
// Here it reads the sample Users/Roles tables (see README).
public static class UserData
{
public static async Task<ApiResult<UserDTO>> GetUserByIDAsync(
    int ID,
    CancellationToken cancellationToken = default)
{
    var result = new ApiResult<UserDTO>();
    var dto = new UserDTO();
    try
    {
        await using var connection = new SqlConnection(connectionString._connectionString);
        await using var command = new SqlCommand("SP_GetUserByID", connection) { CommandType = CommandType.StoredProcedure };
        command.Parameters.Add("@ID", SqlDbType.Int).Value = ID;
        var messageParameter = new SqlParameter("@Message", SqlDbType.NVarChar, 250) { Direction = ParameterDirection.Output };
        var errorTypeParameter = new SqlParameter("@ErrorType", SqlDbType.Int) { Direction = ParameterDirection.Output };
        command.Parameters.Add(messageParameter);
        command.Parameters.Add(errorTypeParameter);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        bool found = false;
        using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                found = true;
                dto.ID = reader.GetInt32OrDefault("ID");
                dto.UserName = reader.GetStringOrNull("UserName");
                dto.FullName = reader.GetStringOrNull("FullName");
                dto.RoleID = reader.GetInt32OrDefault("RoleID");
                dto.RoleName = reader.GetStringOrNull("RoleName");
                dto.IsActive = reader.GetBooleanOrDefault("IsActive");
            }
        }
        result.ErrorType = ErrorTypeMapper.GetErrorType(Convert.ToInt32(errorTypeParameter.Value));
        result.Message = messageParameter.Value?.ToString();
        result.Data = (found && result.ErrorType == ErrorType.None) ? dto : null;
    }
    catch (Exception ex)
    {
        result.Data = null;
        result.Message = "Database error occurred while fetching the user.";
        result.ErrorType = ErrorType.DatabaseError;
    }
    return result;
}

    public static async Task<ApiResult<List<PurchaseLookupUser>>> GetAllActiveUsersAsync(CancellationToken cancellationToken = default)
    {
        var items = new List<PurchaseLookupUser>();
        try
        {
            await using var connection = new SqlConnection(connectionString._connectionString);
            await using var command = new SqlCommand("SP_GetAllActiveUsers", connection)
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

    internal static PurchaseLookupUser ReadLookup(SqlDataReader reader)
    {
        return new(reader.GetInt32(0), reader.GetString(1), reader.GetInt32(2) == (int)UserRole.Manager);
    }
}
