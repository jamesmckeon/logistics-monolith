namespace Throughline.Modules.Ordering.Application.Models;

public sealed record OrderModel(
    Guid OrderId,
    int OwnerId,
    string PurchaseOrderNumber,
    string ReferenceNumber,
    DestinationModel Destination,
    IReadOnlyCollection<OrderLineModel> OrderLines);
