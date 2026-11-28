namespace Throughline.Modules.MasterData.Application.AddSku;

/// <summary>
///     An <see cref="AddSkuCommand" /> with every required field present, as <see cref="AddSkuCommand.Validate" />
///     returns it
/// </summary>
internal sealed record AddSkuFields(
    string Code,
    string ProductLine,
    bool IsLotTracked,
    bool IsExpirationTracked,
    int CartonQuantity,
    int PalletQuantity);
