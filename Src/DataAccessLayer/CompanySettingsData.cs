using System;
using System.Data;
using Microsoft.Data.SqlClient;
using System.Threading;
using System.Threading.Tasks;

using ConnectionString;

public static class CompanySettingsData
{
private static CompanySettingsDTO ReadSettings(SqlDataReader reader) => new CompanySettingsDTO
{
    CurrencyCode = reader.GetStringOrNull("CurrencyCode"),
    ApprovalMode = reader.GetStringOrNull("ApprovalMode") ?? "one_step",
    ApprovalThreshold = reader.GetDecimalOrDefault("ApprovalThreshold"),
    PreventSelfApproval = reader.GetBooleanOrDefault("PreventSelfApproval")
};

public static async Task<ApiResult<CompanySettingsDTO>> GetSettingsAsync(
    CancellationToken cancellationToken = default)
{
    var result = new ApiResult<CompanySettingsDTO>();
    CompanySettingsDTO? dto = null;
    try
    {
        await using var connection = new SqlConnection(connectionString._connectionString);
        await using var command = new SqlCommand("SP_GetCompanySettings", connection) { CommandType = CommandType.StoredProcedure };
        var messageParameter = new SqlParameter("@Message", SqlDbType.NVarChar, 250) { Direction = ParameterDirection.Output };
        var errorTypeParameter = new SqlParameter("@ErrorType", SqlDbType.Int) { Direction = ParameterDirection.Output };
        command.Parameters.Add(messageParameter);
        command.Parameters.Add(errorTypeParameter);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                dto = ReadSettings(reader);
        }
        result.ErrorType = ErrorTypeMapper.GetErrorType(Convert.ToInt32(errorTypeParameter.Value));
        result.Message = messageParameter.Value?.ToString();
        result.Data = result.ErrorType == ErrorType.None ? dto : null;
    }
    catch (Exception ex)
    {
        result.Data = null;
        result.Message = "Database error occurred while fetching the settings.";
        result.ErrorType = ErrorType.DatabaseError;
    }
    return result;
}

public static async Task<ApiResult<CompanySettingsDTO>> UpdateSettingsAsync(
    CompanySettingsUpdateDTO update,
    int updatedByUserID,
    CancellationToken cancellationToken = default)
{
    var result = new ApiResult<CompanySettingsDTO>();
    CompanySettingsDTO? dto = null;
    try
    {
        await using var connection = new SqlConnection(connectionString._connectionString);
        await using var command = new SqlCommand("SP_UpdateCompanySettings", connection) { CommandType = CommandType.StoredProcedure };
        command.Parameters.Add("@ApprovalMode", SqlDbType.VarChar, 10).Value = (object?)update.ApprovalMode ?? DBNull.Value;
        command.Parameters.Add("@ApprovalThreshold", SqlDbType.Decimal).Value = (object?)update.ApprovalThreshold ?? DBNull.Value;
        command.Parameters["@ApprovalThreshold"].Precision = 18;
        command.Parameters["@ApprovalThreshold"].Scale = 2;
        command.Parameters.Add("@PreventSelfApproval", SqlDbType.Bit).Value = (object?)update.PreventSelfApproval ?? DBNull.Value;
        command.Parameters.Add("@UpdatedByUserID", SqlDbType.Int).Value = updatedByUserID;
        var outputMsg = new SqlParameter("@Message", SqlDbType.NVarChar, 250) { Direction = ParameterDirection.Output };
        var outputErrorType = new SqlParameter("@ErrorType", SqlDbType.Int) { Direction = ParameterDirection.Output };
        command.Parameters.Add(outputMsg);
        command.Parameters.Add(outputErrorType);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                dto = ReadSettings(reader);
        }
        result.ErrorType = ErrorTypeMapper.GetErrorType(Convert.ToInt32(outputErrorType.Value));
        result.Message = outputMsg.Value?.ToString();
        result.Data = result.ErrorType == ErrorType.None ? dto : null;
    }
    catch (Exception ex)
    {
        result.Data = null;
        result.Message = "Database error occurred while updating the settings.";
        result.ErrorType = ErrorType.DatabaseError;
    }
    return result;
}
}
