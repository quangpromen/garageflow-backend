using GarageFlow.Domain.Common;

namespace GarageFlow.Domain.Entities;

public sealed class Part : AggregateRoot
{
    public string Sku { get; private set; } = string.Empty;
    public string? OemCode { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public string Unit { get; private set; } = string.Empty;
    public string? ShelfLocation { get; private set; }
    public decimal OnHandQty { get; private set; }
    public decimal ReservedQty { get; private set; }
    public decimal WeightedAvgCost { get; private set; }
    public decimal DefaultSellPrice { get; private set; }
    public decimal DefaultVatRate { get; private set; }
    public decimal MinStock { get; private set; }
    public int DefaultWarrantyMonths { get; private set; }
    public int DefaultWarrantyKm { get; private set; }
    public bool IsActive { get; private set; }
    public uint Version { get; private set; }

    public decimal AvailableQty => OnHandQty - ReservedQty;
    public bool IsLowStock => IsActive && OnHandQty <= MinStock;

    private Part() { }

    public static Part Create(
        string sku,
        string name,
        string category,
        string unit,
        decimal defaultSellPrice,
        decimal defaultVatRate = 10m,
        decimal minStock = 0m,
        int defaultWarrantyMonths = 6,
        int defaultWarrantyKm = 10000,
        string? oemCode = null,
        string? shelfLocation = null)
    {
        if (string.IsNullOrWhiteSpace(sku))
            throw new DomainException(ErrorCodes.ValidationError, "Mã SKU phụ tùng không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(ErrorCodes.ValidationError, "Tên phụ tùng không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(category))
            throw new DomainException(ErrorCodes.ValidationError, "Danh mục phụ tùng không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(unit))
            throw new DomainException(ErrorCodes.ValidationError, "Đơn vị tính không được để trống.", 400);
        if (defaultSellPrice < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Giá bán niêm yết không được âm.", 400);
        if (defaultVatRate is not (0m or 8m or 10m))
            throw new DomainException(ErrorCodes.ValidationError, "Thuế suất VAT mặc định chỉ nhận 0%, 8% hoặc 10%.", 400);
        if (minStock < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Tồn tối thiểu không được âm.", 400);
        if (defaultWarrantyMonths < 0 || defaultWarrantyKm < 0)
            throw new DomainException(ErrorCodes.ValidationError, "Thông số bảo hành mặc định không được âm.", 400);

        return new Part
        {
            Id = UuidV7.NewGuid(),
            Sku = sku.Trim().ToUpperInvariant(),
            OemCode = string.IsNullOrWhiteSpace(oemCode) ? null : oemCode.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Category = category.Trim(),
            Unit = unit.Trim(),
            ShelfLocation = string.IsNullOrWhiteSpace(shelfLocation) ? null : shelfLocation.Trim().ToUpperInvariant(),
            OnHandQty = 0m,
            ReservedQty = 0m,
            WeightedAvgCost = 0m,
            DefaultSellPrice = Math.Round(defaultSellPrice, 2, MidpointRounding.AwayFromZero),
            DefaultVatRate = defaultVatRate,
            MinStock = Math.Round(minStock, 2, MidpointRounding.AwayFromZero),
            DefaultWarrantyMonths = defaultWarrantyMonths,
            DefaultWarrantyKm = defaultWarrantyKm,
            IsActive = true
        };
    }

    public void UpdateCatalog(
        string name,
        string category,
        string unit,
        decimal defaultSellPrice,
        decimal defaultVatRate,
        decimal minStock,
        int defaultWarrantyMonths,
        int defaultWarrantyKm,
        string? oemCode,
        string? shelfLocation,
        bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(ErrorCodes.ValidationError, "Tên phụ tùng không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(category))
            throw new DomainException(ErrorCodes.ValidationError, "Danh mục phụ tùng không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(unit))
            throw new DomainException(ErrorCodes.ValidationError, "Đơn vị tính không được để trống.", 400);
        if (defaultSellPrice < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Giá bán niêm yết không được âm.", 400);
        if (defaultVatRate is not (0m or 8m or 10m))
            throw new DomainException(ErrorCodes.ValidationError, "Thuế suất VAT mặc định chỉ nhận 0%, 8% hoặc 10%.", 400);
        if (minStock < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Tồn tối thiểu không được âm.", 400);
        if (defaultWarrantyMonths < 0 || defaultWarrantyKm < 0)
            throw new DomainException(ErrorCodes.ValidationError, "Thông số bảo hành mặc định không được âm.", 400);

        Name = name.Trim();
        Category = category.Trim();
        Unit = unit.Trim();
        OemCode = string.IsNullOrWhiteSpace(oemCode) ? null : oemCode.Trim().ToUpperInvariant();
        ShelfLocation = string.IsNullOrWhiteSpace(shelfLocation) ? null : shelfLocation.Trim().ToUpperInvariant();
        DefaultSellPrice = Math.Round(defaultSellPrice, 2, MidpointRounding.AwayFromZero);
        DefaultVatRate = defaultVatRate;
        MinStock = Math.Round(minStock, 2, MidpointRounding.AwayFromZero);
        DefaultWarrantyMonths = defaultWarrantyMonths;
        DefaultWarrantyKm = defaultWarrantyKm;
        IsActive = isActive;
    }

    public void ReceivePurchase(decimal importQty, decimal importUnitCost)
    {
        if (importQty <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số lượng nhập kho phải lớn hơn 0.", 400);
        if (importUnitCost < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Đơn giá nhập kho không được âm.", 400);

        decimal totalCurrentValue = OnHandQty * WeightedAvgCost;
        decimal totalImportValue = importQty * importUnitCost;
        decimal newOnHandQty = Math.Round(OnHandQty + importQty, 2, MidpointRounding.AwayFromZero);

        WeightedAvgCost = Math.Round(
            (totalCurrentValue + totalImportValue) / newOnHandQty,
            4,
            MidpointRounding.AwayFromZero);

        OnHandQty = newOnHandQty;
    }

    public void Reserve(decimal qty)
    {
        if (qty <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số lượng giữ chỗ phải lớn hơn 0.", 400);
        if (qty > AvailableQty)
            throw new DomainException(ErrorCodes.InsufficientStockToIssue, $"Tồn khả dụng của phụ tùng '{Sku}' không đủ ({AvailableQty} < {qty}).");

        ReservedQty = Math.Round(ReservedQty + qty, 2, MidpointRounding.AwayFromZero);
    }

    public void ReleaseReservation(decimal qty)
    {
        if (qty <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số lượng giải phóng giữ chỗ phải lớn hơn 0.", 400);
        if (qty > ReservedQty)
            throw new DomainException(ErrorCodes.InvalidDomainOperation, $"Số lượng giải phóng ({qty}) vượt quá đang giữ chỗ ({ReservedQty}).");

        ReservedQty = Math.Round(ReservedQty - qty, 2, MidpointRounding.AwayFromZero);
    }

    public decimal Issue(decimal issueQty, decimal reservedToRelease)
    {
        if (issueQty <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số lượng xuất kho phải lớn hơn 0.", 400);
        if (reservedToRelease < 0m || reservedToRelease > ReservedQty)
            throw new DomainException(ErrorCodes.InvalidDomainOperation, "Số lượng giải tỏa giữ chỗ không hợp lệ.");

        decimal newOnHand = Math.Round(OnHandQty - issueQty, 2, MidpointRounding.AwayFromZero);
        decimal newReserved = Math.Round(ReservedQty - reservedToRelease, 2, MidpointRounding.AwayFromZero);

        if (newOnHand < 0m || newOnHand < newReserved)
            throw new DomainException(ErrorCodes.InsufficientStockToIssue, $"Không đủ tồn kho vật lý để xuất phụ tùng '{Sku}'.");

        OnHandQty = newOnHand;
        ReservedQty = newReserved;
        return WeightedAvgCost;
    }

    public void ReturnFromRo(decimal returnQty, decimal returnUnitCost)
    {
        if (returnQty <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số lượng hoàn kho phải lớn hơn 0.", 400);
        if (returnUnitCost < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Đơn giá hoàn kho không được âm.", 400);

        decimal totalCurrentValue = OnHandQty * WeightedAvgCost;
        decimal totalReturnValue = returnQty * returnUnitCost;
        decimal newOnHand = Math.Round(OnHandQty + returnQty, 2, MidpointRounding.AwayFromZero);

        WeightedAvgCost = Math.Round(
            (totalCurrentValue + totalReturnValue) / newOnHand,
            4,
            MidpointRounding.AwayFromZero);

        OnHandQty = newOnHand;
    }

    public void AdjustStock(decimal delta)
    {
        if (delta == 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Giá trị điều chỉnh tồn kho phải khác 0.", 400);

        decimal newOnHand = Math.Round(OnHandQty + delta, 2, MidpointRounding.AwayFromZero);
        if (newOnHand < 0m || newOnHand < ReservedQty)
            throw new DomainException(ErrorCodes.InvalidDomainOperation, $"Điều chỉnh tồn kho làm vi phạm bất biến tồn thực tế ({newOnHand}) < đang giữ chỗ ({ReservedQty}).");

        OnHandQty = newOnHand;
    }
}
