namespace Throughline.Modules.Platform.Application.Models;

/// <summary>
///     A list in a response, wrapped in an object so that adding paging later doesn't change the response's shape
/// </summary>
internal sealed record ListModel<T>(IReadOnlyCollection<T> Items);
