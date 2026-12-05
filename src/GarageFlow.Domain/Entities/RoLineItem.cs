using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Domain.Entities;

public sealed class RoLineItem : Entity
{
    private readonly List<RoLineItemMedia> _media = [];

    public Guid RepairOrderId { get; private set; }
    public Guid QuoteRevisionId { get; private set; }
    public LineItemType LineItemType { get; private set; }
    public DviRiskLevel DviRiskLevel { get; private set; }
    public bool IsMandatory { get; private set; }
    public bool IsWarrantyRework { get; private set; }
    public ApprovalStatus ApprovalStatus { get; private set; }
    public Guid? PartId { get; private set; }
    public Guid? SupplierId { get; private set; }
    public Guid? TechnicianId { get; private set; }
    public string ItemCode { get; private set; } = string.Empty;
    public string ItemName { get; private set; } = string.Empty;
    public string? DviFindingNote { get; private set; }
    public string Unit { get; private set; } = string.Empty;
    public decimal Quantity { get; private set; }
    public decimal ReservedQty { get; private set; }
    public decimal IssuedQty { get; private set; }
    public decimal EstimatedUnitCost { get; private set; }
    public decimal UnitCostSnapshot { get; private set; }
    public decimal UnitPriceSnapshot { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal NetAmount { get; private set; }
    public decimal VatRate { get; private set; }
    public decimal VatAmount { get; private set; }
    public decimal TotalAmount { get; private set; }
    public decimal CommissionPercentSnapshot { get; private set; }
    public decimal CommissionAmountSnapshot { get; private set; }
    public FulfillmentStatus FulfillmentStatus { get; private set; }
    public LaborTaskStatus LaborTaskStatus { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public int WarrantyMonths { get; private set; }
    public int WarrantyKm { get; private set; }
    public DateOnly? WarrantyExpiresAt { get; private set; }
    public uint Version { get; private set; }

    public RepairOrder? RepairOrder { get; private set; }
    public RoQuoteRevision? QuoteRevision { get; private set; }
    public Part? Part { get; private set; }
    public Supplier? Supplier { get; private set; }
    public IReadOnlyCollection<RoLineItemMedia> Media => _media.AsReadOnly();

    private RoLineItem() { }

    public void AddMedia(RoLineItemMedia media) => _media.Add(media);

    public static RoLineItem SeedHistoricalApprovedPart(
        Guid repairOrderId,
        Guid quoteRevisionId,
        Guid partId,
        string itemCode,
        string itemName,
        string unit,
        decimal quantity,
        decimal unitCostSnapshot,
        decimal unitPriceSnapshot,
        decimal vatRate,
        int warrantyMonths,
        int warrantyKm,
        DateOnly warrantyExpiresAt,
        DateTimeOffset completedAt)
    {
        decimal lineGross = Math.Round(quantity * unitPriceSnapshot, 0, MidpointRounding.AwayFromZero);
        decimal vatAmount = Math.Round(lineGross * (vatRate / 100m), 0, MidpointRounding.AwayFromZero);

        return new RoLineItem
        {
            Id = UuidV7.NewGuid(completedAt),
            RepairOrderId = repairOrderId,
            QuoteRevisionId = quoteRevisionId,
            LineItemType = LineItemType.StockPart,
            DviRiskLevel = DviRiskLevel.Yellow,
            IsMandatory = false,
            IsWarrantyRework = false,
            ApprovalStatus = ApprovalStatus.Approved,
            PartId = partId,
            ItemCode = itemCode,
            ItemName = itemName,
            Unit = unit,
            Quantity = quantity,
            IssuedQty = quantity,
            EstimatedUnitCost = unitCostSnapshot,
            UnitCostSnapshot = unitCostSnapshot,
            UnitPriceSnapshot = unitPriceSnapshot,
            DiscountPercent = 0m,
            DiscountAmount = 0m,
            NetAmount = lineGross,
            VatRate = vatRate,
            VatAmount = vatAmount,
            TotalAmount = lineGross + vatAmount,
            FulfillmentStatus = FulfillmentStatus.Issued,
            LaborTaskStatus = LaborTaskStatus.NotApplicable,
            CompletedAt = completedAt,
            WarrantyMonths = warrantyMonths,
            WarrantyKm = warrantyKm,
            WarrantyExpiresAt = warrantyExpiresAt
        };
    }

    public static RoLineItem CreateStockPart(
        Guid repairOrderId,
        Guid quoteRevisionId,
        Guid partId,
        string sku,
        string itemName,
        string unit,
        decimal quantity,
        decimal estimatedUnitCost,
        decimal unitPrice,
        decimal discountPercent,
        decimal vatRate,
        DviRiskLevel dviRiskLevel,
        bool isMandatory,
        int warrantyMonths,
        int warrantyKm,
        string? dviFindingNote = null,
        DateTimeOffset? createdAt = null)
    {
        if (partId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Phụ tùng kho nội bộ bắt buộc phải có PartId.", 400);

        ValidateCommonInputs(repairOrderId, quoteRevisionId, sku, itemName, unit, quantity, unitPrice, discountPercent, vatRate, warrantyMonths, warrantyKm);
        if (estimatedUnitCost < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Giá vốn ước tính không được âm.", 400);

        var item = new RoLineItem
        {
            Id = UuidV7.NewGuid(createdAt),
            RepairOrderId = repairOrderId,
            QuoteRevisionId = quoteRevisionId,
            LineItemType = LineItemType.StockPart,
            DviRiskLevel = dviRiskLevel,
            IsMandatory = isMandatory,
            IsWarrantyRework = false,
            ApprovalStatus = ApprovalStatus.Pending,
            PartId = partId,
            ItemCode = sku.Trim().ToUpperInvariant(),
            ItemName = itemName.Trim(),
            DviFindingNote = NormalizeOptional(dviFindingNote, 500),
            Unit = unit.Trim(),
            Quantity = Math.Round(quantity, 2, MidpointRounding.AwayFromZero),
            ReservedQty = 0m,
            IssuedQty = 0m,
            EstimatedUnitCost = Math.Round(estimatedUnitCost, 4, MidpointRounding.AwayFromZero),
            UnitCostSnapshot = 0m, // AI-RULE-05: Locked ONLY at IssueToRO
            UnitPriceSnapshot = Math.Round(unitPrice, 2, MidpointRounding.AwayFromZero),
            DiscountPercent = Math.Round(discountPercent, 2, MidpointRounding.AwayFromZero),
            VatRate = vatRate,
            CommissionPercentSnapshot = 0m,
            CommissionAmountSnapshot = 0m,
            FulfillmentStatus = FulfillmentStatus.PendingApproval,
            LaborTaskStatus = LaborTaskStatus.NotApplicable,
            WarrantyMonths = warrantyMonths,
            WarrantyKm = warrantyKm
        };

        item.RecalculateAmounts();
        return item;
    }

    public static RoLineItem CreateBuyInPart(
        Guid repairOrderId,
        Guid quoteRevisionId,
        Guid supplierId,
        string itemCode,
        string itemName,
        string unit,
        decimal quantity,
        decimal estimatedUnitCost,
        decimal unitPrice,
        decimal discountPercent,
        decimal vatRate,
        DviRiskLevel dviRiskLevel,
        bool isMandatory,
        int warrantyMonths,
        int warrantyKm,
        string? dviFindingNote = null,
        DateTimeOffset? createdAt = null)
    {
        if (supplierId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Phụ tùng mua ngoài bắt buộc phải chọn Nhà cung cấp.", 400);

        ValidateCommonInputs(repairOrderId, quoteRevisionId, itemCode, itemName, unit, quantity, unitPrice, discountPercent, vatRate, warrantyMonths, warrantyKm);
        if (estimatedUnitCost < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Giá nhập mua ngoài ước tính không được âm.", 400);

        var item = new RoLineItem
        {
            Id = UuidV7.NewGuid(createdAt),
            RepairOrderId = repairOrderId,
            QuoteRevisionId = quoteRevisionId,
            LineItemType = LineItemType.BuyInPart,
            DviRiskLevel = dviRiskLevel,
            IsMandatory = isMandatory,
            IsWarrantyRework = false,
            ApprovalStatus = ApprovalStatus.Pending,
            SupplierId = supplierId,
            ItemCode = itemCode.Trim().ToUpperInvariant(),
            ItemName = itemName.Trim(),
            DviFindingNote = NormalizeOptional(dviFindingNote, 500),
            Unit = unit.Trim(),
            Quantity = Math.Round(quantity, 2, MidpointRounding.AwayFromZero),
            ReservedQty = 0m,
            IssuedQty = 0m,
            EstimatedUnitCost = Math.Round(estimatedUnitCost, 4, MidpointRounding.AwayFromZero),
            UnitCostSnapshot = 0m, // Locked on ReceiveBuyIn
            UnitPriceSnapshot = Math.Round(unitPrice, 2, MidpointRounding.AwayFromZero),
            DiscountPercent = Math.Round(discountPercent, 2, MidpointRounding.AwayFromZero),
            VatRate = vatRate,
            CommissionPercentSnapshot = 0m,
            CommissionAmountSnapshot = 0m,
            FulfillmentStatus = FulfillmentStatus.PendingApproval,
            LaborTaskStatus = LaborTaskStatus.NotApplicable,
            WarrantyMonths = warrantyMonths,
            WarrantyKm = warrantyKm
        };

        item.RecalculateAmounts();
        return item;
    }

    public static RoLineItem CreateLabor(
        Guid repairOrderId,
        Guid quoteRevisionId,
        Guid? technicianId,
        string itemCode,
        string itemName,
        string unit,
        decimal quantity,
        decimal unitPrice,
        decimal discountPercent,
        decimal vatRate,
        decimal commissionPercent,
        DviRiskLevel dviRiskLevel,
        bool isMandatory,
        bool isWarrantyRework,
        string? dviFindingNote = null,
        DateTimeOffset? createdAt = null)
    {
        ValidateCommonInputs(repairOrderId, quoteRevisionId, itemCode, itemName, unit, quantity, unitPrice, discountPercent, vatRate, 0, 0);
        if (commissionPercent is < 0m or > 100m)
            throw new DomainException(ErrorCodes.ValidationError, "Tỷ lệ hoa hồng kỹ thuật viên phải từ 0 đến 100%.", 400);

        var item = new RoLineItem
        {
            Id = UuidV7.NewGuid(createdAt),
            RepairOrderId = repairOrderId,
            QuoteRevisionId = quoteRevisionId,
            LineItemType = LineItemType.Labor,
            DviRiskLevel = dviRiskLevel,
            IsMandatory = isMandatory,
            IsWarrantyRework = isWarrantyRework,
            ApprovalStatus = ApprovalStatus.Pending,
            TechnicianId = technicianId == Guid.Empty ? null : technicianId,
            ItemCode = itemCode.Trim().ToUpperInvariant(),
            ItemName = itemName.Trim(),
            DviFindingNote = NormalizeOptional(dviFindingNote, 500),
            Unit = unit.Trim(),
            Quantity = Math.Round(quantity, 2, MidpointRounding.AwayFromZero),
            ReservedQty = 0m,
            IssuedQty = 0m,
            EstimatedUnitCost = 0m,
            UnitCostSnapshot = 0m,
            UnitPriceSnapshot = Math.Round(unitPrice, 2, MidpointRounding.AwayFromZero),
            DiscountPercent = Math.Round(discountPercent, 2, MidpointRounding.AwayFromZero),
            VatRate = vatRate,
            CommissionPercentSnapshot = Math.Round(commissionPercent, 2, MidpointRounding.AwayFromZero),
            FulfillmentStatus = FulfillmentStatus.NotApplicable,
            LaborTaskStatus = LaborTaskStatus.NotApplicable,
            WarrantyMonths = 0,
            WarrantyKm = 0
        };

        item.RecalculateAmounts();
        return item;
    }

    public decimal GetGrossAmount()
    {
        if (ApprovalStatus is ApprovalStatus.Declined or ApprovalStatus.Cancelled)
            return 0m;

        return Math.Round(Quantity * UnitPriceSnapshot, 0, MidpointRounding.AwayFromZero);
    }

    public void ApproveStockPart(decimal reservedQty)
    {
        if (LineItemType != LineItemType.StockPart)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Hạng mục không phải phụ tùng kho nội bộ.");
        if (ApprovalStatus != ApprovalStatus.Pending)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Chỉ có thể duyệt hạng mục đang Pending (hiện tại: {ApprovalStatus}).");
        if (reservedQty < 0m || reservedQty > Quantity)
            throw new DomainException(ErrorCodes.ValidationError, "Số lượng giữ chỗ không hợp lệ.", 400);

        ApprovalStatus = ApprovalStatus.Approved;
        ReservedQty = Math.Round(reservedQty, 2, MidpointRounding.AwayFromZero);
        FulfillmentStatus = ReservedQty >= Quantity ? FulfillmentStatus.Reserved : FulfillmentStatus.Shortage;
        RecalculateAmounts();
    }

    public void ApproveBuyInPart()
    {
        if (LineItemType != LineItemType.BuyInPart)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Hạng mục không phải phụ tùng mua ngoài.");
        if (ApprovalStatus != ApprovalStatus.Pending)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Chỉ có thể duyệt hạng mục đang Pending (hiện tại: {ApprovalStatus}).");

        ApprovalStatus = ApprovalStatus.Approved;
        FulfillmentStatus = FulfillmentStatus.OrderedBuyIn;
        RecalculateAmounts();
    }

    public void ApproveLabor()
    {
        if (LineItemType != LineItemType.Labor)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Hạng mục không phải tiền công kỹ thuật.");
        if (ApprovalStatus != ApprovalStatus.Pending)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Chỉ có thể duyệt hạng mục đang Pending (hiện tại: {ApprovalStatus}).");

        ApprovalStatus = ApprovalStatus.Approved;
        LaborTaskStatus = LaborTaskStatus.Assigned;
        RecalculateAmounts();
    }

    public void Decline()
    {
        if (ApprovalStatus != ApprovalStatus.Pending)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Chỉ có thể từ chối hạng mục đang Pending (hiện tại: {ApprovalStatus}).");

        ApprovalStatus = ApprovalStatus.Declined;
        ReservedQty = 0m;
        FulfillmentStatus = FulfillmentStatus.NotApplicable;
        LaborTaskStatus = LaborTaskStatus.NotApplicable;
        ZeroMonetaryAmounts();
    }

    public void CancelOnRoCancel()
    {
        ReservedQty = 0m;
        ApprovalStatus = ApprovalStatus.Cancelled;
        FulfillmentStatus = FulfillmentStatus.NotApplicable;
        LaborTaskStatus = LaborTaskStatus.NotApplicable;
        ZeroMonetaryAmounts();
    }

    public void MarkIssued(decimal issueQty, decimal lockedUnitCost)
    {
        if (LineItemType != LineItemType.StockPart)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ có thể xuất kho cho hạng mục StockPart.");
        if (ApprovalStatus != ApprovalStatus.Approved)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ được xuất kho cho hạng mục đã được duyệt.");
        if (FulfillmentStatus is not (FulfillmentStatus.Reserved or FulfillmentStatus.Shortage))
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Trạng thái cấp phát '{FulfillmentStatus}' không hợp lệ để xuất kho.");
        if (issueQty <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số lượng xuất kho phải lớn hơn 0.", 400);
        if (IssuedQty + issueQty > Quantity)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Số lượng xuất ({IssuedQty + issueQty}) vượt quá số lượng duyệt ({Quantity}).");
        if (lockedUnitCost < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Giá vốn xuất kho không được âm.", 400);

        decimal roundedCost = Math.Round(lockedUnitCost, 4, MidpointRounding.AwayFromZero);
        if (IssuedQty == 0m)
        {
            UnitCostSnapshot = roundedCost;
        }
        else
        {
            decimal totalCostValue = (IssuedQty * UnitCostSnapshot) + (issueQty * roundedCost);
            UnitCostSnapshot = Math.Round(totalCostValue / (IssuedQty + issueQty), 4, MidpointRounding.AwayFromZero);
        }

        decimal reservedReleased = Math.Min(ReservedQty, issueQty);
        IssuedQty = Math.Round(IssuedQty + issueQty, 2, MidpointRounding.AwayFromZero);
        ReservedQty = Math.Round(ReservedQty - reservedReleased, 2, MidpointRounding.AwayFromZero);

        FulfillmentStatus = IssuedQty >= Quantity
            ? FulfillmentStatus.Issued
            : (ReservedQty >= (Quantity - IssuedQty) ? FulfillmentStatus.Reserved : FulfillmentStatus.Shortage);
    }

    public void MarkBuyInReceived(decimal? actualUnitCost = null)
    {
        if (LineItemType != LineItemType.BuyInPart)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Hạng mục không phải phụ tùng mua ngoài (BuyInPart).");
        if (ApprovalStatus != ApprovalStatus.Approved || FulfillmentStatus != FulfillmentStatus.OrderedBuyIn)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Chỉ có thể xác nhận nhận hàng BuyInPart khi đang ở trạng thái OrderedBuyIn (hiện tại: {FulfillmentStatus}).");

        decimal cost = actualUnitCost ?? EstimatedUnitCost;
        if (cost < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Giá nhập mua ngoài thực tế không được âm.", 400);

        UnitCostSnapshot = Math.Round(cost, 4, MidpointRounding.AwayFromZero);
        IssuedQty = Quantity;
        FulfillmentStatus = FulfillmentStatus.ReceivedBuyIn;
    }

    public decimal CancelUnissuedPart()
    {
        if (LineItemType != LineItemType.StockPart)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ áp dụng hủy giữ chỗ cho phụ tùng kho nội bộ.");
        if (ApprovalStatus != ApprovalStatus.Approved || IssuedQty > 0m ||
            FulfillmentStatus is not (FulfillmentStatus.Reserved or FulfillmentStatus.Shortage))
        {
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ được hủy trực tiếp dòng phụ tùng chưa xuất kho.");
        }

        decimal released = ReservedQty;
        ReservedQty = 0m;
        ApprovalStatus = ApprovalStatus.Cancelled;
        FulfillmentStatus = FulfillmentStatus.NotApplicable;
        ZeroMonetaryAmounts();
        return released;
    }

    public void RequestReturn()
    {
        if (LineItemType != LineItemType.StockPart)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ áp dụng trả kho cho phụ tùng kho nội bộ.");
        if (ApprovalStatus != ApprovalStatus.Approved || FulfillmentStatus != FulfillmentStatus.Issued || IssuedQty <= 0m)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ được yêu cầu trả kho cho phụ tùng đã xuất kho (Issued).");

        FulfillmentStatus = FulfillmentStatus.ReturnPending;
    }

    public (decimal ReturnQty, decimal ReturnUnitCost) ConfirmReturn()
    {
        if (LineItemType != LineItemType.StockPart)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ áp dụng hoàn nhập kho cho phụ tùng kho nội bộ.");
        if (FulfillmentStatus != FulfillmentStatus.ReturnPending || IssuedQty <= 0m)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Dòng phụ tùng chưa ở trạng thái chờ hoàn kho (ReturnPending).");

        decimal returnQty = IssuedQty;
        decimal returnUnitCost = UnitCostSnapshot;

        IssuedQty = 0m;
        ReservedQty = 0m;
        FulfillmentStatus = FulfillmentStatus.Returned;
        ApprovalStatus = ApprovalStatus.Cancelled;
        ZeroMonetaryAmounts();

        return (returnQty, returnUnitCost);
    }

    public void StartLaborTask(DateTimeOffset startedAt)
    {
        if (LineItemType != LineItemType.Labor || ApprovalStatus != ApprovalStatus.Approved)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ có thể bắt đầu công việc kỹ thuật đã được duyệt.");
        if (LaborTaskStatus is not (LaborTaskStatus.Assigned or LaborTaskStatus.Rework))
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Không thể bắt đầu công việc từ trạng thái '{LaborTaskStatus}'.");

        LaborTaskStatus = LaborTaskStatus.InProgress;
        StartedAt ??= startedAt;
    }

    public void CompleteLaborTask(DateTimeOffset completedAt)
    {
        if (LineItemType != LineItemType.Labor || ApprovalStatus != ApprovalStatus.Approved)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ có thể hoàn thành công việc kỹ thuật đã được duyệt.");
        if (LaborTaskStatus != LaborTaskStatus.InProgress)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Chỉ có thể hoàn thành công việc đang InProgress (hiện tại: {LaborTaskStatus}).");

        LaborTaskStatus = LaborTaskStatus.Completed;
        CompletedAt = completedAt;
    }

    public void MarkRework()
    {
        if (LineItemType != LineItemType.Labor || ApprovalStatus != ApprovalStatus.Approved)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, "Chỉ áp dụng làm lại (Rework) cho hạng mục công việc đã duyệt.");
        if (LaborTaskStatus is not (LaborTaskStatus.Completed or LaborTaskStatus.QcVerified))
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Không thể chuyển sang Rework từ trạng thái '{LaborTaskStatus}'.");

        LaborTaskStatus = LaborTaskStatus.Rework;
    }

    public void MarkQcVerified()
    {
        if (LineItemType != LineItemType.Labor || ApprovalStatus != ApprovalStatus.Approved)
            return;
        if (LaborTaskStatus != LaborTaskStatus.Completed)
            throw DomainException.BusinessRule(ErrorCodes.InvalidDomainOperation, $"Hạng mục công việc '{ItemName}' chưa hoàn thành để nghiệm thu QC.");

        LaborTaskStatus = LaborTaskStatus.QcVerified;
    }

    public void SetWarrantyExpiry(DateOnly completedDate)
    {
        if (LineItemType is LineItemType.StockPart or LineItemType.BuyInPart &&
            ApprovalStatus == ApprovalStatus.Approved &&
            WarrantyMonths > 0)
        {
            WarrantyExpiresAt = completedDate.AddMonths(WarrantyMonths);
        }
    }

    private void RecalculateAmounts()
    {
        decimal lineGross = Math.Round(Quantity * UnitPriceSnapshot, 0, MidpointRounding.AwayFromZero);
        DiscountAmount = Math.Round(lineGross * (DiscountPercent / 100m), 0, MidpointRounding.AwayFromZero);
        NetAmount = lineGross - DiscountAmount;
        VatAmount = Math.Round(NetAmount * (VatRate / 100m), 0, MidpointRounding.AwayFromZero);
        TotalAmount = NetAmount + VatAmount;

        CommissionAmountSnapshot = LineItemType != LineItemType.Labor || IsWarrantyRework
            ? 0m
            : Math.Round(NetAmount * (CommissionPercentSnapshot / 100m), 0, MidpointRounding.AwayFromZero);
    }

    private void ZeroMonetaryAmounts()
    {
        DiscountAmount = 0m;
        NetAmount = 0m;
        VatAmount = 0m;
        TotalAmount = 0m;
        CommissionAmountSnapshot = 0m;
    }

    private static void ValidateCommonInputs(
        Guid repairOrderId,
        Guid quoteRevisionId,
        string itemCode,
        string itemName,
        string unit,
        decimal quantity,
        decimal unitPrice,
        decimal discountPercent,
        decimal vatRate,
        int warrantyMonths,
        int warrantyKm)
    {
        if (repairOrderId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Mã lệnh sửa chữa không hợp lệ.", 400);
        if (quoteRevisionId == Guid.Empty)
            throw new DomainException(ErrorCodes.ValidationError, "Mã phiên bản báo giá không hợp lệ.", 400);
        if (string.IsNullOrWhiteSpace(itemCode))
            throw new DomainException(ErrorCodes.ValidationError, "Mã hạng mục không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(itemName))
            throw new DomainException(ErrorCodes.ValidationError, "Tên hạng mục không được để trống.", 400);
        if (string.IsNullOrWhiteSpace(unit))
            throw new DomainException(ErrorCodes.ValidationError, "Đơn vị tính không được để trống.", 400);
        if (quantity <= 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Số lượng phải lớn hơn 0.", 400);
        if (unitPrice < 0m)
            throw new DomainException(ErrorCodes.ValidationError, "Đơn giá bán không được âm.", 400);
        if (discountPercent is < 0m or > 100m)
            throw new DomainException(ErrorCodes.ValidationError, "Chiết khấu dòng phải nằm trong khoảng 0 đến 100%.", 400);
        if (vatRate is not (0m or 8m or 10m))
            throw new DomainException(ErrorCodes.ValidationError, "Thuế suất VAT chỉ hỗ trợ 0%, 8% hoặc 10%.", 400);
        if (warrantyMonths < 0 || warrantyKm < 0)
            throw new DomainException(ErrorCodes.ValidationError, "Thông số bảo hành không được âm.", 400);
    }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
