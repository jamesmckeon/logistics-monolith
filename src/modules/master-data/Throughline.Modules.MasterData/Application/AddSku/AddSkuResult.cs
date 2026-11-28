namespace Throughline.Modules.MasterData.Application.AddSku;

/// <param name="Code">The SKU code as stored: upper case, without surrounding spaces</param>
internal sealed record AddSkuResult(int OwnerId, string Code);
