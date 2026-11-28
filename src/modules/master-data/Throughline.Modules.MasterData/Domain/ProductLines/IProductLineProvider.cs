namespace Throughline.Modules.MasterData.Domain.ProductLines;

internal interface IProductLineProvider
{
    /// <summary>
    ///     Finds one of the owner's product lines by code, ignoring case and surrounding spaces
    /// </summary>
    /// <returns>The product line's code exactly as stored, or null when the owner has no such product line</returns>
    Task<string?> FindCodeAsync(int ownerId, string productLine, CancellationToken token);
}
