namespace Throughline.Modules.MasterData.Application.Models;

/// <summary>
///     The owner list, wrapped in an object so that adding paging later doesn't change the response's shape
/// </summary>
internal sealed record OwnerListModel(IReadOnlyCollection<OwnerModel> Owners);
