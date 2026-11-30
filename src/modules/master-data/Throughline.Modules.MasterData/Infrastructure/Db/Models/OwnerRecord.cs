namespace Throughline.Modules.MasterData.Infrastructure.Db.Models;

/// <summary>
///     A row of the owner master, with the columns Master Data reads
/// </summary>
internal sealed class OwnerRecord
{
    public int Id { get; init; }
    public required string Name { get; init; }
}
