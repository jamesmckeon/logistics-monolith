namespace Throughline.Modules.MasterData.Application.Models;

/// <summary>
///     An owner's product lines, wrapped in an object so that adding paging later doesn't change the response's shape
/// </summary>
internal sealed record ProductLineListModel(int OwnerId, IReadOnlyCollection<ProductLineModel> ProductLines);
