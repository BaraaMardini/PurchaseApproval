using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using System.Threading;
using System.Threading.Tasks;

using ConnectionString;

public static class PurchaseOrderData
{
private static PurchaseOrderViewDTO ReadHeader(SqlDataReader reader) => new PurchaseOrderViewDTO
{
    ID = reader.GetInt32OrDefault("ID"),
    Name = reader.GetStringOrNull("Name"),
    VendorID = reader.GetInt32OrDefault("VendorID"),
    VendorName = reader.GetStringOrNull("VendorName"),
    CreatedByUserID = reader.GetInt32OrDefault("CreatedByUserID"),
    CreatedByUserName = reader.GetStringOrNull("CreatedByUserName"),
    StatusID = reader.GetInt32OrDefault("StatusID"),
    StatusCode = reader.GetStringOrNull("StatusCode"),
    StatusName = reader.GetStringOrNull("StatusName"),
    AmountUntaxed = reader.GetDecimalOrDefault("AmountUntaxed"),
    AmountTax = reader.GetDecimalOrDefault("AmountTax"),
    AmountTotal = reader.GetDecimalOrDefault("AmountTotal"),
    CurrencyCode = reader.GetStringOrNull("CurrencyCode"),
    CreatedAt = reader.GetDateTimeOrDefault("CreatedAt"),
    ApprovedAt = reader.GetDateTimeOrNull("ApprovedAt"),
    ApprovedByUserID = reader.GetInt32OrNull("ApprovedByUserID"),
    ApprovedByUserName = reader.GetStringOrNull("ApprovedByUserName")
};

public static async Task<ApiResult<List<PurchaseOrderViewDTO>>> GetAllPurchaseOrdersAsync(
    string? status,
    CancellationToken cancellationToken = default)
{
    var result = new ApiResult<List<PurchaseOrderViewDTO>>();
    var list = new List<PurchaseOrderViewDTO>();
    try
    {
        await using var connection = new SqlConnection(connectionString._connectionString);
        await using var command = new SqlCommand("SP_GetAllPurchaseOrders", connection) { CommandType = CommandType.StoredProcedure };
        command.Parameters.Add("@Status", SqlDbType.VarChar, 20).Value = (object?)status ?? DBNull.Value;
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            list.Add(ReadHeader(reader));
        result.Data = list;
    }
    catch (Exception ex)
    {
        result.Data = null;
        result.Message = "Database error occurred while fetching data.";
        result.ErrorType = ErrorType.DatabaseError;
    }
    return result;
}

public static async Task<ApiResult<PurchaseOrderDTO>> AddPurchaseOrderAsync(
    PurchaseOrderDTO order,
    CancellationToken cancellationToken = default)
{
    var result = new ApiResult<PurchaseOrderDTO>();
    try
    {
        var linesJson = JsonSerializer.Serialize(order.Lines.Select(l => new
        {
            productID = l.ProductID,
            quantity = l.Quantity,
            unitPrice = l.UnitPrice,
            taxRate = l.TaxRate
        }));

        await using var connection = new SqlConnection(connectionString._connectionString);
        await using var command = new SqlCommand("SP_AddPurchaseOrder", connection) { CommandType = CommandType.StoredProcedure };
        command.Parameters.Add("@VendorID", SqlDbType.Int).Value = order.VendorID;
        command.Parameters.Add("@CreatedByUserID", SqlDbType.Int).Value = order.CreatedByUserID;
        command.Parameters.Add("@LinesJson", SqlDbType.NVarChar, -1).Value = linesJson;
        var outputID = new SqlParameter("@NewID", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var outputMsg = new SqlParameter("@Message", SqlDbType.NVarChar, 250) { Direction = ParameterDirection.Output };
        var outputErrorType = new SqlParameter("@ErrorType", SqlDbType.Int) { Direction = ParameterDirection.Output };
        command.Parameters.Add(outputID);
        command.Parameters.Add(outputMsg);
        command.Parameters.Add(outputErrorType);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        order.ID = Convert.ToInt32(outputID.Value);
        result.Message = outputMsg.Value?.ToString();
        result.ErrorType = ErrorTypeMapper.GetErrorType(Convert.ToInt32(outputErrorType.Value));
        result.Data = result.ErrorType == ErrorType.None ? order : null;
    }
    catch (Exception ex)
    {
        result.Data = null;
        result.Message = "Database error occurred while adding the purchase order.";
        result.ErrorType = ErrorType.DatabaseError;
    }
    return result;
}

public static async Task<ApiResult<PurchaseOrderViewDTO>> GetPurchaseOrderByIDAsync(
    int ID,
    CancellationToken cancellationToken = default)
{
    var result = new ApiResult<PurchaseOrderViewDTO>();
    PurchaseOrderViewDTO? dto = null;
    try
    {
        await using var connection = new SqlConnection(connectionString._connectionString);
        await using var command = new SqlCommand("SP_GetPurchaseOrderByID", connection) { CommandType = CommandType.StoredProcedure };
        command.Parameters.Add("@ID", SqlDbType.Int).Value = ID;
        var messageParameter = new SqlParameter("@Message", SqlDbType.NVarChar, 250) { Direction = ParameterDirection.Output };
        var errorTypeParameter = new SqlParameter("@ErrorType", SqlDbType.Int) { Direction = ParameterDirection.Output };
        command.Parameters.Add(messageParameter);
        command.Parameters.Add(errorTypeParameter);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            // result set 1: header
            if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                dto = ReadHeader(reader);
                dto.Lines = new List<PurchaseOrderLineViewDTO>();
                dto.History = new List<PurchaseOrderLogDTO>();

                // result set 2: lines
                await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    dto.Lines.Add(new PurchaseOrderLineViewDTO
                    {
                        ID = reader.GetInt32OrDefault("ID"),
                        ProductID = reader.GetInt32OrDefault("ProductID"),
                        ProductCode = reader.GetStringOrNull("ProductCode"),
                        ProductName = reader.GetStringOrNull("ProductName"),
                        Quantity = reader.GetDecimalOrDefault("Quantity"),
                        UnitPrice = reader.GetDecimalOrDefault("UnitPrice"),
                        TaxRate = reader.GetDecimalOrDefault("TaxRate"),
                        LineUntaxed = reader.GetDecimalOrDefault("LineUntaxed"),
                        LineTax = reader.GetDecimalOrDefault("LineTax"),
                        LineTotal = reader.GetDecimalOrDefault("LineTotal")
                    });
                }

                // result set 3: history
                await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    dto.History.Add(new PurchaseOrderLogDTO
                    {
                        ID = reader.GetInt64OrDefault("ID"),
                        Action = reader.GetStringOrNull("Action"),
                        FromStatusCode = reader.GetStringOrNull("FromStatusCode"),
                        ToStatusCode = reader.GetStringOrNull("ToStatusCode"),
                        ActorUserID = reader.GetInt32OrDefault("ActorUserID"),
                        ActorUserName = reader.GetStringOrNull("ActorUserName"),
                        CreatedAt = reader.GetDateTimeOrDefault("CreatedAt")
                    });
                }
            }
        }
        // output parameters are only available after the reader is closed
        result.ErrorType = ErrorTypeMapper.GetErrorType(Convert.ToInt32(errorTypeParameter.Value));
        result.Message = messageParameter.Value?.ToString();
        result.Data = result.ErrorType == ErrorType.None ? dto : null;
    }
    catch (Exception ex)
    {
        result.Data = null;
        result.Message = "Database error occurred while fetching the purchase order.";
        result.ErrorType = ErrorType.DatabaseError;
    }
    return result;
}

/// <summary>
/// Persists one status change. Fails with InvalidState if the order is no longer in
/// <paramref name="expected"/> (concurrency guard inside the stored procedure).
/// </summary>
public static async Task<ApiResult<bool>> TransitionAsync(
    int id,
    PurchaseOrderStatus expected,
    PurchaseOrderStatus next,
    string action,
    int actorUserID,
    int? approvedByUserID,
    CancellationToken cancellationToken = default)
{
    var result = new ApiResult<bool>();
    try
    {
        await using var connection = new SqlConnection(connectionString._connectionString);
        await using var command = new SqlCommand("SP_TransitionPurchaseOrder", connection) { CommandType = CommandType.StoredProcedure };
        command.Parameters.Add("@ID", SqlDbType.Int).Value = id;
        command.Parameters.Add("@ExpectedStatusID", SqlDbType.Int).Value = (int)expected;
        command.Parameters.Add("@NewStatusID", SqlDbType.Int).Value = (int)next;
        command.Parameters.Add("@Action", SqlDbType.VarChar, 20).Value = action;
        command.Parameters.Add("@ActorUserID", SqlDbType.Int).Value = actorUserID;
        command.Parameters.Add("@ApprovedByUserID", SqlDbType.Int).Value = (object?)approvedByUserID ?? DBNull.Value;
        var outputMsg = new SqlParameter("@Message", SqlDbType.NVarChar, 250) { Direction = ParameterDirection.Output };
        var outputErrorType = new SqlParameter("@ErrorType", SqlDbType.Int) { Direction = ParameterDirection.Output };
        command.Parameters.Add(outputMsg);
        command.Parameters.Add(outputErrorType);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        result.Message = outputMsg.Value?.ToString();
        result.ErrorType = ErrorTypeMapper.GetErrorType(Convert.ToInt32(outputErrorType.Value));
        result.Data = result.ErrorType == ErrorType.None;
    }
    catch (Exception ex)
    {
        result.Data = false;
        result.Message = "Database error occurred while changing the purchase order status.";
        result.ErrorType = ErrorType.DatabaseError;
    }
    return result;
}
}
