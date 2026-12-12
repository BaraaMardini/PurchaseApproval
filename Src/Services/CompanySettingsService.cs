using System.Threading;
using System.Threading.Tasks;

public static class CompanySettingsService
{
public static async Task<ApiResult<CompanySettingsDTO>> GetSettingsAsync(
    int actorUserID,
    CancellationToken cancellationToken = default)
{
    var actor = await UserData.GetUserByIDAsync(actorUserID, cancellationToken);
    if (actor.ErrorType == ErrorType.NotFound)
        return new ApiResult<CompanySettingsDTO>(null, "Unknown user.", ErrorType.Unauthorized);
    if (actor.ErrorType != ErrorType.None)
        return new ApiResult<CompanySettingsDTO>(null, actor.Message, actor.ErrorType);

    return await CompanySettingsData.GetSettingsAsync(cancellationToken);
}

/// <summary>Odoo: the purchase configuration menu is limited to group_purchase_manager (purchase_views.xml:19).</summary>
public static async Task<ApiResult<CompanySettingsDTO>> UpdateSettingsAsync(
    CompanySettingsUpdateDTO dto,
    int actorUserID,
    CancellationToken cancellationToken = default)
{
    if (dto == null)
        return new ApiResult<CompanySettingsDTO>(null, "Invalid settings data.", ErrorType.InvalidId);

    var actor = await UserData.GetUserByIDAsync(actorUserID, cancellationToken);
    if (actor.ErrorType == ErrorType.NotFound)
        return new ApiResult<CompanySettingsDTO>(null, "Unknown user.", ErrorType.Unauthorized);
    if (actor.ErrorType != ErrorType.None)
        return new ApiResult<CompanySettingsDTO>(null, actor.Message, actor.ErrorType);

    if (!actor.Data!.IsActive || !actor.Data.IsManager)
        return new ApiResult<CompanySettingsDTO>(
            null, "Only a purchase manager can change the approval settings.", ErrorType.Forbidden);

    return await CompanySettingsData.UpdateSettingsAsync(dto, actor.Data.ID, cancellationToken);
}
}
