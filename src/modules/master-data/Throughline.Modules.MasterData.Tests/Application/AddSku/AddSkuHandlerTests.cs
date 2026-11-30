using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Throughline.Common.Results;
using Throughline.Modules.MasterData.Application.AddSku;
using Throughline.Modules.MasterData.Contracts.Events;
using Throughline.Modules.MasterData.Domain.ProductLines;
using Throughline.Modules.MasterData.Domain.Skus;

namespace Throughline.Modules.MasterData.Tests.Application.AddSku;

[Category("Unit")]
internal sealed class AddSkuHandlerTests
{
    private const int OwnerId = 1;
    private const string StoredCode = "HF-20417";
    private const string StoredProductLine = "OUTERWEAR";

    private static readonly Guid CallerId = new("5d0c6e2a-3f1b-4a7c-8e94-b2a1c3d4e5f6");
    private static readonly CancellationTokenSource TokenSource = new();

    // Lower case with surrounding spaces, to show both are normalized
    private static readonly AddSkuCommand ValidCommand = new(" hf-20417 ", " outerwear ", true, false, 12, 480);

    private Mock<IProductLineProvider> _productLineProvider;
    private Mock<ISkuRepository> _skuRepository;
    private AddSkuHandler _sut;

    private static CancellationToken Token => TokenSource.Token;

    [SetUp]
    public void SetUp()
    {
        _skuRepository = new Mock<ISkuRepository>(MockBehavior.Strict);
        _productLineProvider = new Mock<IProductLineProvider>(MockBehavior.Strict);

        _sut = new AddSkuHandler(
            _skuRepository.Object, _productLineProvider.Object, NullLogger<AddSkuHandler>.Instance);
    }

    #region AddSkuAsync

    [Test]
    public async Task AddSkuAsync_RequiredFieldMissing_ReturnsRequiredErrorWithoutDatabaseChecks()
    {
        var command = ValidCommand with { IsLotTracked = null };

        var actual = await _sut.AddSkuAsync(OwnerId, CallerId, command, Token);

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors,
                Is.EqualTo(new[] { new FieldError("isLotTracked is required.", "isLotTracked") }));
        });
    }

    [Test]
    public async Task AddSkuAsync_CodeAndQuantitiesInvalid_ReturnsEveryErrorWithoutDatabaseChecks()
    {
        var command = ValidCommand with { Code = "HF_20417", CartonQuantity = 0, PalletQuantity = 0 };

        var actual = await _sut.AddSkuAsync(OwnerId, CallerId, command, Token);

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors.Select(e => e.FieldName),
                Is.EquivalentTo(new[] { "code", "cartonQuantity", "palletQuantity" }));
        });
    }

    [Test]
    public async Task AddSkuAsync_NotOneOfOwnersProductLines_ReturnsProductLineError()
    {
        GivenProductLine(null);

        var actual = await _sut.AddSkuAsync(OwnerId, CallerId, ValidCommand, Token);

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors, Is.EqualTo(new[]
            {
                new FieldError("Product line isn't one of this owner's product lines.", "productLine")
            }));
        });
    }

    [Test]
    public async Task AddSkuAsync_OwnerAlreadyHasCode_ReturnsConflictOnCode()
    {
        GivenProductLine(StoredProductLine);
        GivenSkuExists(true);

        var actual = await _sut.AddSkuAsync(OwnerId, CallerId, ValidCommand, Token);

        AssertAlreadyExists(actual);
    }

    [Test]
    public async Task AddSkuAsync_CodeAddedByAnotherRequestFirst_ReturnsConflictOnCode()
    {
        GivenProductLine(StoredProductLine);
        GivenSkuExists(false);
        GivenAdd(false);

        var actual = await _sut.AddSkuAsync(OwnerId, CallerId, ValidCommand, Token);

        AssertAlreadyExists(actual);
    }

    [Test]
    public async Task AddSkuAsync_Valid_ReturnsOwnerAndStoredCode()
    {
        GivenProductLine(StoredProductLine);
        GivenSkuExists(false);
        GivenAdd(true);

        var actual = await _sut.AddSkuAsync(OwnerId, CallerId, ValidCommand, Token);

        Assert.Multiple(() =>
        {
            Assert.That(actual.Succeeded, Is.True);
            Assert.That(actual.Value, Is.EqualTo(new AddSkuResult(OwnerId, StoredCode)));
        });
    }

    [Test]
    public async Task AddSkuAsync_Valid_AddsSkuWithStoredProductLineAndCaller()
    {
        GivenProductLine(StoredProductLine);
        GivenSkuExists(false);
        var added = GivenAdd(true);
        var before = DateTimeOffset.UtcNow;

        await _sut.AddSkuAsync(OwnerId, CallerId, ValidCommand, Token);

        var sku = added.Sku;
        Assert.Multiple(() =>
        {
            Assert.That(sku?.OwnerId, Is.EqualTo(OwnerId));
            Assert.That(sku?.Code.Value, Is.EqualTo(StoredCode));
            Assert.That(sku?.ProductLine, Is.EqualTo(StoredProductLine));
            Assert.That(sku?.IsLotTracked, Is.True);
            Assert.That(sku?.IsExpirationTracked, Is.False);
            Assert.That(sku?.Quantities.CartonQuantity, Is.EqualTo(12));
            Assert.That(sku?.Quantities.PalletQuantity, Is.EqualTo(480));
            Assert.That(sku?.CreatedBy, Is.EqualTo(CallerId));
            Assert.That(sku?.CreatedOn.Value, Is.InRange(before, DateTimeOffset.UtcNow));
        });
    }

    [Test]
    public async Task AddSkuAsync_Valid_AnnouncesTheAddedSku()
    {
        GivenProductLine(StoredProductLine);
        GivenSkuExists(false);
        var added = GivenAdd(true);

        await _sut.AddSkuAsync(OwnerId, CallerId, ValidCommand, Token);

        Assert.That(added.Event, Is.EqualTo(new SkuAddedIntegrationEvent(
            OwnerId, added.Sku?.Id ?? Guid.Empty, StoredCode, true, false, CallerId)));
    }

    #endregion

    private void GivenProductLine(string? storedCode) =>
        _productLineProvider
            .Setup(p => p.FindCodeAsync(OwnerId, " outerwear ", Token))
            .ReturnsAsync(storedCode);

    private void GivenSkuExists(bool exists) =>
        _skuRepository
            .Setup(r => r.ExistsAsync(OwnerId, It.Is<SkuCode>(c => c.Value == StoredCode), Token))
            .ReturnsAsync(exists);

    private Added GivenAdd(bool added)
    {
        var captured = new Added();

        _skuRepository
            .Setup(r => r.AddAsync(
                It.Is<Sku>(s => s.OwnerId == OwnerId && s.Code.Value == StoredCode),
                It.Is<SkuAddedIntegrationEvent>(e => e.OwnerId == OwnerId && e.Code == StoredCode),
                Token))
            .Callback((Sku sku, SkuAddedIntegrationEvent skuAdded, CancellationToken _) =>
            {
                captured.Sku = sku;
                captured.Event = skuAdded;
            })
            .ReturnsAsync(added);

        return captured;
    }

    private static void AssertAlreadyExists(Result<AddSkuResult> actual) =>
        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Conflict));
            Assert.That(actual.Errors,
                Is.EqualTo(new[] { new FieldError($"SKU {StoredCode} already exists.", "code") }));
        });

    private sealed class Added
    {
        public Sku? Sku { get; set; }
        public SkuAddedIntegrationEvent? Event { get; set; }
    }
}
