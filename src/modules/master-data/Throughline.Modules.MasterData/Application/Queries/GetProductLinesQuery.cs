using Microsoft.EntityFrameworkCore;
using Throughline.Common.Results;
using Throughline.Modules.MasterData.Application.Models;
using Throughline.Modules.MasterData.Infrastructure.Db;

namespace Throughline.Modules.MasterData.Application.Queries;

internal sealed class GetProductLinesQuery
{
    private readonly MasterDataDbContext _db;

    public GetProductLinesQuery(MasterDataDbContext db)
    {
        _db = db;
    }

    /// <returns>The owner's product lines, sorted by name</returns>
    public async Task<Result<ProductLineListModel>> GetProductLinesAsync(int ownerId, CancellationToken token)
    {
        var productLines = await _db.ProductLines.AsNoTracking()
            .Where(p => p.OwnerId == ownerId)
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Code)
            .Select(p => new ProductLineModel(p.Code, p.Name))
            .ToListAsync(token);

        return new ProductLineListModel(ownerId, productLines);
    }
}
