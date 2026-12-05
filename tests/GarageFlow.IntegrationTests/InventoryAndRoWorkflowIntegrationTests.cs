using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;
using GarageFlow.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.IntegrationTests;

[Collection("IntegrationTests")]
public sealed class InventoryAndRoWorkflowIntegrationTests(GarageFlowWebApplicationFactory factory)
{
    [Fact]
    public async Task PurchaseReceipt_And_AdminAdjustment_And_LedgerQuery_ShouldStayConsistent()
    {
        var adminClient = await factory.CreateAuthenticatedClientAsync("admin");
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");

        string sku = $"PT-INV-{Guid.NewGuid():N}"[..16].ToUpperInvariant();
        var partRes = await warehouseClient.PostAsJsonAsync("/api/v1/inventory/parts", new
        {
            Sku = sku,
            Name = "Lọc điều hòa than hoạt tính",
            Category = "Điều hòa",
            Unit = "Cái",
            ShelfLocation = "Kệ C2-01",
            DefaultSellPrice = 500_000m,
            DefaultVatRate = 8m,
            MinStock = 2m,
            DefaultWarrantyMonths = 6,
            DefaultWarrantyKm = 10_000
        });
        partRes.EnsureSuccessStatusCode();
        Guid partId = (await partRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var supplier = await factory.ExecuteDbAsync(db => db.Suppliers.AsNoTracking().FirstAsync());
        decimal initialPayable = supplier.CurrentPayableBalance;

        // Import batch 1: 4 @ 200,000 = 800,000
        var pnk1 = await warehouseClient.PostAsJsonAsync("/api/v1/inventory/purchase-receipts", new
        {
            SupplierId = supplier.Id,
            SupplierInvoiceNo = "HD-001",
            Notes = "Nhập lô 1",
            Items = new[] { new { PartId = partId, Quantity = 4m, ImportUnitCost = 200_000m } }
        });
        pnk1.StatusCode.Should().Be(HttpStatusCode.Created);

        // Import batch 2: 6 @ 250,000 = 1,500,000 => WAC = (800,000 + 1,500,000) / 10 = 230,000
        var pnk2 = await warehouseClient.PostAsJsonAsync("/api/v1/inventory/purchase-receipts", new
        {
            SupplierId = supplier.Id,
            SupplierInvoiceNo = "HD-002",
            Notes = "Nhập lô 2",
            Items = new[] { new { PartId = partId, Quantity = 6m, ImportUnitCost = 250_000m } }
        });
        pnk2.StatusCode.Should().Be(HttpStatusCode.Created);

        // WarehouseKeeper cannot adjust stock (AdminOnly)
        var forbiddenAdj = await warehouseClient.PostAsJsonAsync($"/api/v1/inventory/parts/{partId}/adjust", new
        {
            Delta = -1m,
            Reason = "Kiểm kê thiếu"
        });
        forbiddenAdj.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Admin adjusts -1 with mandatory reason
        var adminAdj = await adminClient.PostAsJsonAsync($"/api/v1/inventory/parts/{partId}/adjust", new
        {
            Delta = -1m,
            Reason = "Kiểm kê phát hiện 1 lọc bị rách bao bì"
        });
        adminAdj.StatusCode.Should().Be(HttpStatusCode.OK);

        // Query ledger
        var ledgerRes = await warehouseClient.GetAsync($"/api/v1/inventory/parts/{partId}/ledger");
        ledgerRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var ledgerJson = await ledgerRes.Content.ReadFromJsonAsync<JsonElement>();
        ledgerJson.GetProperty("totalCount").GetInt32().Should().Be(3);

        await factory.ExecuteDbAsync(async db =>
        {
            var part = await db.Parts.AsNoTracking().FirstAsync(p => p.Id == partId);
            part.OnHandQty.Should().Be(9m);
            part.WeightedAvgCost.Should().Be(230_000m);

            var updatedSup = await db.Suppliers.AsNoTracking().FirstAsync(s => s.Id == supplier.Id);
            updatedSup.CurrentPayableBalance.Should().Be(initialPayable + 2_300_000m);

            var adjAudit = await db.AuditLogs.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Action == "STOCK_ADJUSTED" && a.EntityId == partId.ToString());
            adjAudit.Should().NotBeNull();
            adjAudit!.Reason.Should().Contain("rách bao bì");
        });
    }

    [Fact]
    public async Task RoLifecycle_DiscountOverride_CancelApproved_And_PartialReturn_And_BuyInPayable()
    {
        var adminClient = await factory.CreateAuthenticatedClientAsync("admin");
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");

        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var vehicle = await db.Vehicles.FirstAsync();
            var bay = await db.ServiceBays.FirstAsync(b => b.Status == BayStatus.Available);
            var supplier = await db.Suppliers.FirstAsync();
            return new { vehicle.Id, vehicle.LatestOdo, BayId = bay.Id, SupplierId = supplier.Id };
        });

        // Create dedicated part with OnHand = 5
        string sku = $"PT-WF-{Guid.NewGuid():N}"[..16].ToUpperInvariant();
        Guid partId = (await (await warehouseClient.PostAsJsonAsync("/api/v1/inventory/parts", new
        {
            Sku = sku,
            Name = "Má phanh test workflow",
            Category = "Phanh",
            Unit = "Bộ",
            DefaultSellPrice = 1_000_000m,
            DefaultVatRate = 10m,
            MinStock = 1m,
            DefaultWarrantyMonths = 12,
            DefaultWarrantyKm = 20_000
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        (await warehouseClient.PostAsJsonAsync("/api/v1/inventory/purchase-receipts", new
        {
            SupplierId = refs.SupplierId,
            Items = new[] { new { PartId = partId, Quantity = 5m, ImportUnitCost = 600_000m } }
        })).EnsureSuccessStatusCode();

        // 1. Test ODO rollback guard (Advisor blocked, Admin allowed with override)
        var rollbackResp = await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = refs.Id,
            IntakeOdo = Math.Max(0, refs.LatestOdo - 100),
            FuelLevelPercent = (short)50,
            CustomerSymptoms = "Test ODO lùi",
            IsMeterResetOverride = false
        });
        rollbackResp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // 2. Create RO1 -> Quote >5% discount -> Blocked -> Admin Override -> Send -> Approve -> Cancel (auto-release reserve)
        Guid ro1Id = (await (await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = refs.Id,
            IntakeOdo = refs.LatestOdo + 500,
            FuelLevelPercent = (short)60,
            CustomerSymptoms = "Kiểm tra phanh & hủy đơn",
            IsMeterResetOverride = false
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        (await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{ro1Id}/quote-draft", new
        {
            DiagnosticSummary = "Giảm giá 10%",
            OrderDiscountPercent = 10m,
            Items = new[]
            {
                new
                {
                    LineItemType = "StockPart",
                    DviRiskLevel = "Yellow",
                    IsMandatory = false,
                    IsWarrantyRework = false,
                    PartId = partId,
                    Quantity = 2m,
                    DiscountPercent = 0m
                }
            }
        })).EnsureSuccessStatusCode();

        var blockedSend = await advisorClient.PostAsync($"/api/v1/repair-orders/{ro1Id}/send-quote", null);
        blockedSend.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await blockedSend.Content.ReadAsStringAsync()).Should().Contain(ErrorCodes.AdvisorDiscountLimitExceeded);

        (await adminClient.PostAsJsonAsync($"/api/v1/repair-orders/{ro1Id}/approve-discount-override", new
        {
            Reason = "Khách hàng VIP lâu năm"
        })).EnsureSuccessStatusCode();

        var sendOk = await advisorClient.PostAsync($"/api/v1/repair-orders/{ro1Id}/send-quote", null);
        sendOk.EnsureSuccessStatusCode();
        var sendJson = await sendOk.Content.ReadFromJsonAsync<JsonElement>();
        string rawToken = sendJson.GetProperty("rawToken").GetString()!;
        Guid rev1Id = sendJson.GetProperty("quoteRevisionId").GetGuid();

        await factory.ExecuteDbAsync(async db =>
        {
            var rev = await db.RoQuoteRevisions.AsNoTracking().FirstAsync(r => r.Id == rev1Id);
            rev.TokenHash.Should().Be(MagicLinkTokenGenerator.ComputeSha256Hex(rawToken));
            rev.DemoRawToken.Should().BeNull();
        });

        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{ro1Id}/approve-by-advisor", new
        {
            AdvisorNote = "Khách duyệt qua điện thoại"
        })).EnsureSuccessStatusCode();

        // Cancel Approved RO -> must release ReservedQty = 2 back to AvailableQty = 5
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{ro1Id}/cancel", new
        {
            CancelReason = "Khách hủy lịch đột xuất"
        })).EnsureSuccessStatusCode();

        await factory.ExecuteDbAsync(async db =>
        {
            var part = await db.Parts.AsNoTracking().FirstAsync(p => p.Id == partId);
            part.OnHandQty.Should().Be(5m);
            part.ReservedQty.Should().Be(0m);
            part.AvailableQty.Should().Be(5m);

            var releaseLedger = await db.StockLedgers.AsNoTracking()
                .FirstOrDefaultAsync(l => l.PartId == partId && l.ReferenceId == ro1Id && l.MovementType == StockMovementType.ReleaseReserve);
            releaseLedger.Should().NotBeNull();
            releaseLedger!.ReservedDelta.Should().Be(-2m);
        });

        // 3. Create RO2 with StockPart (to partial-return) + BuyInPart (to receive & generate AP) -> InProgress -> Cancel blocked -> QC Pass
        Guid ro2Id = (await (await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = refs.Id,
            IntakeOdo = refs.LatestOdo + 550,
            FuelLevelPercent = (short)80,
            CustomerSymptoms = "Thay phụ tùng + mua ngoài",
            IsMeterResetOverride = false
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        (await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{ro2Id}/quote-draft", new
        {
            DiagnosticSummary = "Thay thế & kiểm tra",
            OrderDiscountPercent = 0m,
            Items = new object[]
            {
                new
                {
                    LineItemType = "StockPart",
                    DviRiskLevel = "Red",
                    IsMandatory = false,
                    IsWarrantyRework = false,
                    PartId = partId,
                    Quantity = 2m,
                    DiscountPercent = 0m
                },
                new
                {
                    LineItemType = "BuyInPart",
                    DviRiskLevel = "Yellow",
                    IsMandatory = false,
                    IsWarrantyRework = false,
                    SupplierId = refs.SupplierId,
                    ItemCode = "BUY-WF-1",
                    ItemName = "Cảm biến mua ngoài",
                    Unit = "Cái",
                    Quantity = 1m,
                    EstimatedUnitCost = 400_000m,
                    UnitPrice = 650_000m,
                    DiscountPercent = 0m,
                    VatRate = 10m
                }
            }
        })).EnsureSuccessStatusCode();

        (await advisorClient.PostAsync($"/api/v1/repair-orders/{ro2Id}/send-quote", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{ro2Id}/approve-by-advisor", new
        {
            AdvisorNote = "Khách duyệt làm ngay"
        })).EnsureSuccessStatusCode();

        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{ro2Id}/assign-bay-and-start", new
        {
            ServiceBayId = refs.BayId
        })).EnsureSuccessStatusCode();

        // Cancel when InProgress -> hard blocked with 422 RO_CANNOT_CANCEL_AFTER_WORK_STARTED
        var cancelInProgress = await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{ro2Id}/cancel", new
        {
            CancelReason = "Thử hủy khi đã lên cầu"
        });
        cancelInProgress.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await cancelInProgress.Content.ReadAsStringAsync()).Should().Contain(ErrorCodes.RoCannotCancelAfterWorkStarted);

        // Issue StockPart & Receive BuyInPart
        (await warehouseClient.PostAsJsonAsync($"/api/v1/inventory/ro/{ro2Id}/issue-parts", new { })).EnsureSuccessStatusCode();

        var lineIds = await factory.ExecuteDbAsync(async db =>
        {
            var items = await db.RoLineItems.AsNoTracking().Where(li => li.RepairOrderId == ro2Id).ToListAsync();
            return new
            {
                StockLineId = items.Single(i => i.LineItemType == LineItemType.StockPart).Id,
                BuyInLineId = items.Single(i => i.LineItemType == LineItemType.BuyInPart).Id
            };
        });

        var receiveBuyInResp = await warehouseClient.PostAsJsonAsync(
            $"/api/v1/inventory/ro/{ro2Id}/receive-buy-in/{lineIds.BuyInLineId}",
            new { ActualUnitCost = 420_000m });
        receiveBuyInResp.EnsureSuccessStatusCode();

        // Request partial return on issued StockPart -> ReturnPending blocks SubmitQC
        (await advisorClient.PostAsJsonAsync(
            $"/api/v1/inventory/ro/{ro2Id}/request-return/{lineIds.StockLineId}",
            new { Reason = "Không cần thay má phanh nữa" })).EnsureSuccessStatusCode();

        var blockedQc = await advisorClient.PostAsync($"/api/v1/repair-orders/{ro2Id}/submit-qc", null);
        blockedQc.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Warehouse confirms return -> OnHandQty back to 5, ReturnFromRO in StockLedger
        (await warehouseClient.PostAsJsonAsync(
            $"/api/v1/inventory/ro/{ro2Id}/confirm-return/{lineIds.StockLineId}",
            new { Notes = "Đã kiểm tra còn nguyên hộp" })).EnsureSuccessStatusCode();

        // Now SubmitQC -> PassQC -> Completed
        (await advisorClient.PostAsync($"/api/v1/repair-orders/{ro2Id}/submit-qc", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{ro2Id}/qc-review", new
        {
            Passed = true,
            QcNote = "Đạt chuẩn"
        })).EnsureSuccessStatusCode();

        await factory.ExecuteDbAsync(async db =>
        {
            var part = await db.Parts.AsNoTracking().FirstAsync(p => p.Id == partId);
            part.OnHandQty.Should().Be(5m);
            part.ReservedQty.Should().Be(0m);

            var buyInAp = await db.AccountsPayables.AsNoTracking()
                .FirstOrDefaultAsync(ap => ap.SourceType == PayableSourceType.BuyInPart && ap.RoLineItemId == lineIds.BuyInLineId);
            buyInAp.Should().NotBeNull();
            buyInAp!.OriginalAmount.Should().Be(420_000m);

            var ro = await db.RepairOrders.AsNoTracking().FirstAsync(r => r.Id == ro2Id);
            ro.Status.Should().Be(RepairOrderStatus.Completed);
            ro.KanbanStage.Should().Be(KanbanStage.ReadyForPickup);
        });
    }
}
