namespace Throughline.Modules.MasterData.Infrastructure.Db.Models;

/// <summary>
///     A row of an owner's product lines
/// </summary>
internal sealed class ProductLineRecord
{
    public int OwnerId { get; init; }
    public required string Code { get; init; }
    public required string Name { get; init; }
}
