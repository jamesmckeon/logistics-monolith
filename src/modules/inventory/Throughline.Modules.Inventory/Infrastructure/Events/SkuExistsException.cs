namespace Throughline.Modules.Inventory.Infrastructure.Events;

/// <summary>
///     Thrown when an integration event results in a sku being written more than once
/// </summary>
internal sealed class SkuExistsException : Exception
{
    public SkuExistsException(string message) : base(message)
    {
    }
}
