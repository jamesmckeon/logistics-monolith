using Microsoft.EntityFrameworkCore;
using Throughline.Common.Results;
using Throughline.Modules.MasterData.Application.Models;
using Throughline.Modules.MasterData.Infrastructure.Db;

namespace Throughline.Modules.MasterData.Application.Queries;

internal sealed class GetOwnersQuery
{
    private readonly MasterDataDbContext _db;

    public GetOwnersQuery(MasterDataDbContext db)
    {
        _db = db;
    }

    /// <param name="callerHoldsOwner">Whether the caller holds the role of the owner with the given ID</param>
    /// <returns>
    ///     The owners in the owner master whose role the caller holds, sorted by name; none when the caller holds no
    ///     owner's role
    /// </returns>
    public async Task<Result<OwnerListModel>> GetOwnersAsync(Func<int, bool> callerHoldsOwner, CancellationToken token)
    {
        // Every owner is read and filtered here: the owner master is small, and the caller's owners are role claims,
        // which the database can't see
        var owners = await _db.Owners.AsNoTracking()
            .OrderBy(o => o.Name)
            .ThenBy(o => o.Id)
            .Select(o => new OwnerModel(o.Id, o.Name))
            .ToListAsync(token);

        return new OwnerListModel(owners.Where(o => callerHoldsOwner(o.OwnerId)).ToList());
    }
}
