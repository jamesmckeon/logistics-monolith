using Microsoft.Extensions.Logging;
using Throughline.Common.Models;
using Throughline.Common.Results;
using Throughline.Modules.MasterData.Contracts.Events;
using Throughline.Modules.MasterData.Domain.ProductLines;
using Throughline.Modules.MasterData.Domain.Skus;

namespace Throughline.Modules.MasterData.Application.AddSku;

internal sealed class AddSkuHandler
{
    private readonly ILogger<AddSkuHandler> _logger;
    private readonly IProductLineProvider _productLineProvider;
    private readonly ISkuRepository _skuRepository;

    public AddSkuHandler(
        ISkuRepository skuRepository,
        IProductLineProvider productLineProvider,
        ILogger<AddSkuHandler> logger)
    {
        _skuRepository = skuRepository;
        _productLineProvider = productLineProvider;
        _logger = logger;
    }

    /// <summary>
    ///     Adds a SKU to the owner's item master and announces it to the modules that keep their own copies. The
    ///     request's own content is checked before anything that needs the database, and whether the owner already
    ///     has the code is checked last, once the request is otherwise valid.
    /// </summary>
    /// <param name="callerId">The Entra object ID (<c>oid</c>) of the caller adding the SKU</param>
    /// <returns>
    ///     The owner and the code as stored; a validation failure listing every field error found; or a conflict on
    ///     <c>code</c> when the owner already has the code, ignoring case and surrounding spaces. Nothing is added
    ///     or announced unless the result succeeds.
    /// </returns>
    public async Task<Result<AddSkuResult>> AddSkuAsync(
        int ownerId,
        Guid callerId,
        AddSkuCommand command,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(command);

        var fieldsResult = command.Validate();

        if (!fieldsResult.Succeeded)
        {
            return RejectInvalid(ownerId, fieldsResult.Errors);
        }

        var fields = fieldsResult.Value;

        // Each factory names its parameter as the field at fault, and the parameters are named for the request's
        // properties (code, cartonQuantity, palletQuantity)
        var codeResult = SkuCode.Create(fields.Code);
        var quantitiesResult = CartonAndPalletQuantities.Create(fields.CartonQuantity, fields.PalletQuantity);

        if (!codeResult.Succeeded || !quantitiesResult.Succeeded)
        {
            return RejectInvalid(ownerId, codeResult.Errors.Concat(quantitiesResult.Errors));
        }

        var code = codeResult.Value;

        var productLine = await _productLineProvider.FindCodeAsync(ownerId, fields.ProductLine, token);

        if (productLine is null)
        {
            return RejectInvalid(ownerId,
                [new FieldError("Product line isn't one of this owner's product lines.", AddSkuCommand.ProductLineField)]);
        }

        if (await _skuRepository.ExistsAsync(ownerId, code, token))
        {
            return RejectExisting(ownerId, code);
        }

        var sku = new Sku(
            Guid.CreateVersion7(),
            ownerId,
            code,
            productLine,
            fields.IsLotTracked,
            fields.IsExpirationTracked,
            quantitiesResult.Value,
            AppDateTime.Now,
            callerId);

        var skuAdded = new SkuAddedIntegrationEvent(
            ownerId, sku.Id, code.Value, sku.IsLotTracked, sku.IsExpirationTracked, callerId);

        // Another request can add the same code between the check above and this add; the repository reports it
        if (!await _skuRepository.AddAsync(sku, skuAdded, token))
        {
            return RejectExisting(ownerId, code);
        }

        _logger.LogInformation("Added SKU {SkuCode} ({SkuId}) for owner {OwnerId}", code.Value, sku.Id, ownerId);

        return new AddSkuResult(ownerId, code.Value);
    }

    private Result<AddSkuResult> RejectInvalid(int ownerId, IEnumerable<FieldError> errors)
    {
        var errorArray = errors.ToArray();

        _logger.LogInformation("Refused to add a SKU for owner {OwnerId} as invalid: {Fields}",
            ownerId, string.Join(", ", errorArray.Select(e => e.FieldName).Distinct()));

        return Result<AddSkuResult>.Validation(errorArray);
    }

    private Result<AddSkuResult> RejectExisting(int ownerId, SkuCode code)
    {
        _logger.LogInformation("Refused to add SKU {SkuCode} for owner {OwnerId}: it already exists",
            code.Value, ownerId);

        return Result<AddSkuResult>.FromFailureResult(
            Result.Conflict([new FieldError($"SKU {code.Value} already exists.", AddSkuCommand.CodeField)]));
    }
}
