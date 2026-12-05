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
public sealed class FinanceSplitPaymentAndReportsIntegrationTests(GarageFlowWebApplicationFactory factory)
{
    [Fact]
    public async Task EndToEnd_SplitPayment_CreditLimit_WriteOff_NetProfit_Payables_DashboardAndAudit_ShouldWorkExactly()
    {
        var adminClient = await factory.CreateAuthenticatedClientAsync("admin");
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");
        var techHungClient = await factory.CreateAuthenticatedClientAsync("tech.hung");

        // 1. Create dedicated Insurance partner with tight CreditLimit = 1,500,000đ to test CREDIT_LIMIT_EXCEEDED
        string suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var createInsResp = await adminClient.PostAsJsonAsync("/api/v1/customers", new
        {
            Code = $"INS-{suffix}",
            CustomerType = "Insurance",
            FullName = $"Bảo hiểm Test PVI {suffix}",
            Phone = "1900545499",
            TaxCode = $"0109{suffix}",
            CreditLimit = 1_500_000m,
            PaymentTermDays = 30
        });
        createInsResp.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid insuranceId = (await createInsResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // 2. Create dedicated Part & import at 400,000đ (Qty 5 -> AP = 2,000,000đ)
        Guid partId = (await (await warehouseClient.PostAsJsonAsync("/api/v1/inventory/parts", new
        {
            Sku = $"PT-FIN-{suffix}",
            Name = "Má phanh gốm Finance Test",
            Category = "Phanh",
            Unit = "Bộ",
            DefaultSellPrice = 600_000m,
            DefaultVatRate = 10m,
            MinStock = 1m,
            DefaultWarrantyMonths = 12,
            DefaultWarrantyKm = 20_000
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var supplier = await db.Suppliers.FirstAsync();
            var vehicle = await db.Vehicles.Include(v => v.Customer).FirstAsync();
            var techHung = await db.Users.FirstAsync(u => u.Username == "tech.hung");
            var bay = await db.ServiceBays.FirstAsync(b => b.Status == BayStatus.Available);
            return new
            {
                SupplierId = supplier.Id,
                VehicleId = vehicle.Id,
                CustomerId = vehicle.CustomerId,
                vehicle.LatestOdo,
                TechHungId = techHung.Id,
                BayId = bay.Id
            };
        });

        (await warehouseClient.PostAsJsonAsync("/api/v1/inventory/purchase-receipts", new
        {
            SupplierId = refs.SupplierId,
            SupplierInvoiceNo = $"HD-FIN-{suffix}",
            Items = new[] { new { PartId = partId, Quantity = 5m, ImportUnitCost = 400_000m } }
        })).EnsureSuccessStatusCode();

        // 3. Create RO -> Draft -> Send Quote -> Approve -> AssignBay -> IssueParts -> ReceiveBuyIn -> Tech Complete -> QC Pass
        Guid roId = (await (await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = refs.VehicleId,
            IntakeOdo = refs.LatestOdo + 200,
            FuelLevelPercent = (short)80,
            CustomerSymptoms = "Test Split Payment & NetProfit End-to-End",
            IsMeterResetOverride = false
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Totals:
        // StockPart: 2 * 600,000 = 1,200,000 + 10% VAT (120,000) = 1,320,000; Cost = 2 * 400,000 = 800,000
        // BuyInPart: 1 * 900,000 =   900,000 + 10% VAT ( 90,000) =   990,000; ActualCost = 550,000
        // Labor:     1 * 1,000,000 = 1,000,000 + 8% VAT ( 80,000) = 1,080,000; Comm 12% = 120,000
        // NetRevenueExclVat = 3,100,000; VatTotal = 290,000; GrandTotal = 3,390,000
        // Expected Initial NetProfitSnapshot = 3,100,000 - (800,000 + 550,000) - 120,000 = 1,630,000
        var draftResp = await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{roId}/quote-draft", new
        {
            DiagnosticSummary = "Thay phanh + cảm biến ABS + công",
            OrderDiscountPercent = 0m,
            Items = new object[]
            {
                new
                {
                    LineItemType = "StockPart",
                    DviRiskLevel = "Red",
                    IsMandatory = true,
                    IsWarrantyRework = false,
                    PartId = partId,
                    Quantity = 2m,
                    UnitPrice = 600_000m,
                    DiscountPercent = 0m,
                    VatRate = 10m
                },
                new
                {
                    LineItemType = "BuyInPart",
                    DviRiskLevel = "Red",
                    IsMandatory = true,
                    IsWarrantyRework = false,
                    SupplierId = refs.SupplierId,
                    ItemCode = $"BUY-FIN-{suffix}",
                    ItemName = "Cảm biến ABS mua ngoài",
                    Unit = "Cái",
                    Quantity = 1m,
                    EstimatedUnitCost = 500_000m,
                    UnitPrice = 900_000m,
                    DiscountPercent = 0m,
                    VatRate = 10m,
                    WarrantyMonths = 12,
                    WarrantyKm = 20_000
                },
                new
                {
                    LineItemType = "Labor",
                    DviRiskLevel = "Yellow",
                    IsMandatory = false,
                    IsWarrantyRework = false,
                    TechnicianId = refs.TechHungId,
                    ItemCode = $"DV-FIN-{suffix}",
                    ItemName = "Công thay phanh & cảm biến ABS",
                    Unit = "Công",
                    Quantity = 1m,
                    UnitPrice = 1_000_000m,
                    DiscountPercent = 0m,
                    VatRate = 8m
                }
            }
        });
        draftResp.EnsureSuccessStatusCode();
        var draftLines = (await draftResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lineItems").EnumerateArray().ToList();
        Guid buyInLineId = draftLines.Single(l => l.GetProperty("lineItemType").GetString() == "BuyInPart").GetProperty("id").GetGuid();
        Guid laborLineId = draftLines.Single(l => l.GetProperty("lineItemType").GetString() == "Labor").GetProperty("id").GetGuid();

        (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/send-quote", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/approve-by-advisor", new
        {
            AdvisorNote = "Khách và PVI đồng ý sửa chữa"
        })).EnsureSuccessStatusCode();

        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/assign-bay-and-start", new { ServiceBayId = refs.BayId })).EnsureSuccessStatusCode();
        (await warehouseClient.PostAsJsonAsync($"/api/v1/inventory/ro/{roId}/issue-parts", new { })).EnsureSuccessStatusCode();
        var receiveBuyInResp = await warehouseClient.PostAsJsonAsync($"/api/v1/inventory/ro/{roId}/receive-buy-in/{buyInLineId}", new
        {
            ActualUnitCost = 550_000m
        });
        receiveBuyInResp.EnsureSuccessStatusCode();
        Guid buyInApId = (await receiveBuyInResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accountsPayableId").GetGuid();

        (await techHungClient.PostAsync($"/api/v1/workshop/tasks/{laborLineId}/start", null)).EnsureSuccessStatusCode();
        (await techHungClient.PostAsync($"/api/v1/workshop/tasks/{laborLineId}/complete", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/submit-qc", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/qc-review", new { Passed = true, QcNote = "Đạt 100%" })).EnsureSuccessStatusCode();

        // 4a. Guard: Unbalanced split payment -> 422
        var unbalancedResp = await advisorClient.PostAsJsonAsync($"/api/v1/finance/ro/{roId}/checkout", new
        {
            Allocations = new[]
            {
                new { PayerType = "VehicleOwner", PayerCustomerId = (Guid?)null, PaymentMethod = "Cash", Amount = 3_000_000m, TransactionRef = (string?)null }
            }
        });
        unbalancedResp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // 4b. Guard: Exceeding Insurance CreditLimit (1,600,000 > 1,500,000) -> 422 CREDIT_LIMIT_EXCEEDED
        var overLimitResp = await advisorClient.PostAsJsonAsync($"/api/v1/finance/ro/{roId}/checkout", new
        {
            Allocations = new object[]
            {
                new { PayerType = "VehicleOwner", PayerCustomerId = (Guid?)null, PaymentMethod = "Cash", Amount = 1_790_000m },
                new { PayerType = "InsuranceCompany", PayerCustomerId = (Guid?)insuranceId, PaymentMethod = "ReceivableCredit", Amount = 1_600_000m }
            }
        });
        overLimitResp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await overLimitResp.Content.ReadAsStringAsync()).Should().Contain(ErrorCodes.CreditLimitExceeded);

        // 4c. Valid Split Payment Checkout as ServiceAdvisor: Cash (1,000,000) + BankTransfer (890,000) + Insurance AR (1,500,000)
        factory.Notifier.Clear();
        var checkoutResp = await advisorClient.PostAsJsonAsync($"/api/v1/finance/ro/{roId}/checkout", new
        {
            Allocations = new object[]
            {
                new { PayerType = "VehicleOwner", PayerCustomerId = (Guid?)null, PaymentMethod = "Cash", Amount = 1_000_000m, TransactionRef = "PT-CASH-01" },
                new { PayerType = "VehicleOwner", PayerCustomerId = (Guid?)null, PaymentMethod = "BankTransfer", Amount = 890_000m, TransactionRef = "VCB-889900" },
                new { PayerType = "InsuranceCompany", PayerCustomerId = (Guid?)insuranceId, PaymentMethod = "ReceivableCredit", Amount = 1_500_000m, TransactionRef = "HSBT-PVI-01" }
            }
        });
        checkoutResp.StatusCode.Should().Be(HttpStatusCode.Created);
        string advisorInvoiceRaw = await checkoutResp.Content.ReadAsStringAsync();

        // AI-RULE-06: ServiceAdvisor MUST NOT see cost/commission/netProfitSnapshot
        advisorInvoiceRaw.Should().NotContainEquivalentOf("netProfitSnapshot");
        advisorInvoiceRaw.Should().NotContainEquivalentOf("stockPartsCostTotal");
        advisorInvoiceRaw.Should().NotContainEquivalentOf("buyInPartsCostTotal");
        advisorInvoiceRaw.Should().NotContainEquivalentOf("technicianCommissionTotal");

        var advisorInvoiceJson = JsonDocument.Parse(advisorInvoiceRaw).RootElement;
        Guid invoiceId = advisorInvoiceJson.GetProperty("id").GetGuid();
        Guid arId = advisorInvoiceJson.GetProperty("paymentAllocations").EnumerateArray()
            .Single(a => a.GetProperty("paymentMethod").GetString() == "ReceivableCredit")
            .GetProperty("receivableId").GetGuid();

        // Verify post-commit SignalR KanbanUpdated (RO_PAID)
        factory.Notifier.KanbanUpdatedEvents.Should().Contain(e =>
            e.RepairOrderId == roId &&
            e.Status == RepairOrderStatus.Paid &&
            e.KanbanStage == KanbanStage.Closed &&
            e.TriggerAction == "RO_PAID");

        // Verify Admin sees exact NetProfitSnapshot = 1,630,000 & Vehicle maintenance schedule updated
        var adminInvoiceJson = await (await adminClient.GetAsync($"/api/v1/finance/invoices/{invoiceId}")).Content.ReadFromJsonAsync<JsonElement>();
        adminInvoiceJson.GetProperty("netRevenueExclVat").GetDecimal().Should().Be(3_100_000m);
        adminInvoiceJson.GetProperty("vatTotal").GetDecimal().Should().Be(290_000m);
        adminInvoiceJson.GetProperty("grandTotalInclVat").GetDecimal().Should().Be(3_390_000m);
        adminInvoiceJson.GetProperty("stockPartsCostTotal").GetDecimal().Should().Be(800_000m);
        adminInvoiceJson.GetProperty("buyInPartsCostTotal").GetDecimal().Should().Be(550_000m);
        adminInvoiceJson.GetProperty("technicianCommissionTotal").GetDecimal().Should().Be(120_000m);
        adminInvoiceJson.GetProperty("netProfitSnapshot").GetDecimal().Should().Be(1_630_000m);

        await factory.ExecuteDbAsync(async db =>
        {
            var vehicle = await db.Vehicles.AsNoTracking().FirstAsync(v => v.Id == refs.VehicleId);
            vehicle.LastServicePaidAt.Should().NotBeNull();
            vehicle.NextMaintenanceDueDate.Should().NotBeNull();
            vehicle.NextMaintenanceOdo.Should().Be(refs.LatestOdo + 200 + 5_000);

            var ins = await db.Customers.AsNoTracking().FirstAsync(c => c.Id == insuranceId);
            ins.CurrentReceivableBalance.Should().Be(1_500_000m);
        });

        // 5. Partial AR Collection (400,000đ) -> Partial
        var collect1Resp = await advisorClient.PostAsJsonAsync($"/api/v1/finance/receivables/{arId}/collect", new
        {
            Amount = 400_000m,
            PaymentMethod = "BankTransfer",
            ReferenceNo = "UNC-PVI-01",
            Notes = "Thu đợt 1"
        });
        collect1Resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var collect1Json = await collect1Resp.Content.ReadFromJsonAsync<JsonElement>();
        collect1Json.GetProperty("status").GetString().Should().Be("Partial");
        collect1Json.GetProperty("remainingAmount").GetDecimal().Should().Be(1_100_000m);
        collect1Json.GetProperty("customerCurrentReceivableBalance").GetDecimal().Should().Be(1_100_000m);

        // 6. Admin Write-off 500,000đ (ServiceAdvisor forbidden -> 403)
        var advisorWriteOff = await advisorClient.PostAsJsonAsync($"/api/v1/finance/receivables/{arId}/write-off", new
        {
            Amount = 500_000m,
            Reason = "Cố vấn không được phép duyệt chế tài"
        });
        advisorWriteOff.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var adminWriteOff = await adminClient.PostAsJsonAsync($"/api/v1/finance/receivables/{arId}/write-off", new
        {
            Amount = 500_000m,
            Reason = "Chế tài bảo hiểm PVI trừ khấu hao 500,000đ",
            ReferenceNo = "CT-PVI-500K"
        });
        adminWriteOff.StatusCode.Should().Be(HttpStatusCode.OK);
        var writeOffJson = await adminWriteOff.Content.ReadFromJsonAsync<JsonElement>();
        writeOffJson.GetProperty("receivableRemainingAmount").GetDecimal().Should().Be(600_000m);
        writeOffJson.GetProperty("customerCurrentReceivableBalance").GetDecimal().Should().Be(600_000m);
        writeOffJson.GetProperty("invoiceClaimAdjustmentAmount").GetDecimal().Should().Be(500_000m);
        // NetProfitSnapshot MUST decrease by exact 500,000đ: 1,630,000 - 500,000 = 1,130,000đ
        writeOffJson.GetProperty("invoiceNetProfitSnapshot").GetDecimal().Should().Be(1_130_000m);

        // Collect remaining 600,000đ -> Paid
        var collect2Resp = await advisorClient.PostAsJsonAsync($"/api/v1/finance/receivables/{arId}/collect", new
        {
            Amount = 600_000m,
            PaymentMethod = "BankTransfer",
            ReferenceNo = "UNC-PVI-02"
        });
        collect2Resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var collect2Json = await collect2Resp.Content.ReadFromJsonAsync<JsonElement>();
        collect2Json.GetProperty("status").GetString().Should().Be("Paid");
        collect2Json.GetProperty("remainingAmount").GetDecimal().Should().Be(0m);
        collect2Json.GetProperty("customerCurrentReceivableBalance").GetDecimal().Should().Be(0m);

        // 7. Accounts Payable: ServiceAdvisor cannot view payables (AI-RULE-06), Warehouse can view but only Admin can pay
        (await advisorClient.GetAsync("/api/v1/finance/payables")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await warehouseClient.GetAsync("/api/v1/finance/payables")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await warehouseClient.PostAsJsonAsync($"/api/v1/finance/payables/{buyInApId}/pay", new
        {
            Amount = 550_000m,
            PaymentMethod = "BankTransfer"
        })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var payApResp = await adminClient.PostAsJsonAsync($"/api/v1/finance/payables/{buyInApId}/pay", new
        {
            Amount = 550_000m,
            PaymentMethod = "BankTransfer",
            ReferenceNo = "CHI-NCC-01"
        });
        payApResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await payApResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString().Should().Be("Paid");

        // 8. Executive Dashboard & Audit Logs (AdminOnly)
        (await advisorClient.GetAsync("/api/v1/reports/dashboard")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await advisorClient.GetAsync("/api/v1/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var dashResp = await adminClient.GetAsync("/api/v1/reports/dashboard?groupBy=day");
        dashResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var dashJson = await dashResp.Content.ReadFromJsonAsync<JsonElement>();
        dashJson.GetProperty("summary").GetProperty("netProfitTotal").GetDecimal().Should().BeGreaterThanOrEqualTo(1_130_000m);
        dashJson.GetProperty("technicianPerformance").GetArrayLength().Should().BeGreaterThanOrEqualTo(1);
        dashJson.GetProperty("lowStockParts").GetArrayLength().Should().BeGreaterThanOrEqualTo(1);

        var auditResp = await adminClient.GetAsync($"/api/v1/audit-logs?action=AR_WRITEOFF&entityName=AccountsReceivable&entityId={arId}");
        auditResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var auditJson = await auditResp.Content.ReadFromJsonAsync<JsonElement>();
        auditJson.GetProperty("totalCount").GetInt32().Should().Be(1);
        auditJson.GetProperty("items")[0].GetProperty("reason").GetString().Should().Contain("PVI");
    }

    [Fact]
    public async Task VoidInvoice_AdminOnly_ShouldReverseUntouchedAr_ReopenRoToCompleted_AndBlockIfArHasCollections()
    {
        var adminClient = await factory.CreateAuthenticatedClientAsync("admin");
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var techHungClient = await factory.CreateAuthenticatedClientAsync("tech.hung");

        string suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        Guid corpId = (await (await adminClient.PostAsJsonAsync("/api/v1/customers", new
        {
            Code = $"CORP-V-{suffix}",
            CustomerType = "Corporate",
            FullName = $"Công ty Void Test {suffix}",
            Phone = "0243888111",
            TaxCode = $"0107{suffix}",
            CreditLimit = 10_000_000m,
            PaymentTermDays = 30
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        Guid vehicleId = (await (await advisorClient.PostAsJsonAsync("/api/v1/vehicles", new
        {
            CustomerId = corpId,
            DisplayPlate = $"30K-7{suffix[..4]}",
            Brand = "Toyota",
            Model = "Innova",
            LatestOdo = 15_000
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var techHung = await db.Users.FirstAsync(u => u.Username == "tech.hung");
            var bay = await db.ServiceBays.FirstAsync(b => b.Status == BayStatus.Available);
            return new { TechHungId = techHung.Id, BayId = bay.Id };
        });

        Guid roId = (await (await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = vehicleId,
            IntakeOdo = 15_100,
            FuelLevelPercent = (short)50,
            CustomerSymptoms = "Test Void Invoice",
            IsMeterResetOverride = false
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var draftResp = await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{roId}/quote-draft", new
        {
            DiagnosticSummary = "Kiểm tra tổng quát",
            OrderDiscountPercent = 0m,
            Items = new[]
            {
                new
                {
                    LineItemType = "Labor",
                    DviRiskLevel = "Yellow",
                    IsMandatory = true,
                    IsWarrantyRework = false,
                    TechnicianId = refs.TechHungId,
                    ItemCode = "DV-VOID",
                    ItemName = "Bảo dưỡng phanh",
                    Unit = "Công",
                    Quantity = 1m,
                    UnitPrice = 1_000_000m,
                    DiscountPercent = 0m,
                    VatRate = 8m
                }
            }
        });
        draftResp.EnsureSuccessStatusCode();
        Guid laborId = (await draftResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("lineItems")[0].GetProperty("id").GetGuid();

        (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/send-quote", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/approve-by-advisor", new { AdvisorNote = "Khách xác nhận duyệt" })).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/assign-bay-and-start", new { ServiceBayId = refs.BayId })).EnsureSuccessStatusCode();
        (await techHungClient.PostAsync($"/api/v1/workshop/tasks/{laborId}/start", null)).EnsureSuccessStatusCode();
        (await techHungClient.PostAsync($"/api/v1/workshop/tasks/{laborId}/complete", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/submit-qc", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/qc-review", new { Passed = true })).EnsureSuccessStatusCode();

        // Checkout full amount on Corporate ReceivableCredit (1,080,000đ)
        var checkout1 = await advisorClient.PostAsJsonAsync($"/api/v1/finance/ro/{roId}/checkout", new
        {
            Allocations = new[]
            {
                new { PayerType = "CorporateAccount", PayerCustomerId = (Guid?)corpId, PaymentMethod = "ReceivableCredit", Amount = 1_080_000m }
            }
        });
        checkout1.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid invoice1Id = (await checkout1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Advisor cannot void -> 403
        (await advisorClient.PostAsJsonAsync($"/api/v1/finance/invoices/{invoice1Id}/void", new
        {
            Reason = "Cố vấn không được hủy"
        })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Admin voids invoice -> AR removed, balance = 0, RO reopened to Completed (ReadyForPickup), AuditLog INVOICE_VOIDED
        factory.Notifier.Clear();
        var voidResp = await adminClient.PostAsJsonAsync($"/api/v1/finance/invoices/{invoice1Id}/void", new
        {
            Reason = "Khách đổi từ ghi nợ sang chuyển khoản ngay"
        });
        voidResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await voidResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString().Should().Be("Voided");

        await factory.ExecuteDbAsync(async db =>
        {
            var ro = await db.RepairOrders.AsNoTracking().FirstAsync(r => r.Id == roId);
            ro.Status.Should().Be(RepairOrderStatus.Completed);
            ro.KanbanStage.Should().Be(KanbanStage.ReadyForPickup);
            ro.PaidAt.Should().BeNull();

            var corp = await db.Customers.AsNoTracking().FirstAsync(c => c.Id == corpId);
            corp.CurrentReceivableBalance.Should().Be(0m);

            var arExists = await db.AccountsReceivables.AnyAsync(a => a.InvoiceId == invoice1Id);
            arExists.Should().BeFalse();

            var audit = await db.AuditLogs.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Action == "INVOICE_VOIDED" && a.EntityId == invoice1Id.ToString());
            audit.Should().NotBeNull();
            audit!.Reason.Should().Contain("chuyển khoản ngay");
        });

        factory.Notifier.KanbanUpdatedEvents.Should().Contain(e =>
            e.RepairOrderId == roId &&
            e.Status == RepairOrderStatus.Completed &&
            e.TriggerAction == "INVOICE_VOIDED");

        // Re-checkout reopened RO -> collect partial AR -> Void MUST now be blocked 422!
        var checkout2 = await advisorClient.PostAsJsonAsync($"/api/v1/finance/ro/{roId}/checkout", new
        {
            Allocations = new[]
            {
                new { PayerType = "CorporateAccount", PayerCustomerId = (Guid?)corpId, PaymentMethod = "ReceivableCredit", Amount = 1_080_000m }
            }
        });
        checkout2.StatusCode.Should().Be(HttpStatusCode.Created);
        var checkout2Json = await checkout2.Content.ReadFromJsonAsync<JsonElement>();
        Guid invoice2Id = checkout2Json.GetProperty("id").GetGuid();
        Guid ar2Id = checkout2Json.GetProperty("paymentAllocations")[0].GetProperty("receivableId").GetGuid();

        (await advisorClient.PostAsJsonAsync($"/api/v1/finance/receivables/{ar2Id}/collect", new
        {
            Amount = 200_000m,
            PaymentMethod = "Cash"
        })).EnsureSuccessStatusCode();

        var blockedVoid = await adminClient.PostAsJsonAsync($"/api/v1/finance/invoices/{invoice2Id}/void", new
        {
            Reason = "Thử hủy khi đã thu một phần nợ"
        });
        blockedVoid.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task SupplementalQuote_DviPortalGet_ShouldReturnRevisionTotalsInsteadOfRoV1Totals()
    {
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var vehicle = await db.Vehicles.FirstAsync();
            return new { vehicle.Id, vehicle.LatestOdo };
        });

        Guid roId = (await (await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = refs.Id,
            IntakeOdo = refs.LatestOdo + 300,
            FuelLevelPercent = (short)70,
            CustomerSymptoms = "Test supplemental totals",
            IsMeterResetOverride = false
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // v1: 1,000,000 + 8% VAT = 1,080,000
        (await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{roId}/quote-draft", new
        {
            DiagnosticSummary = "V1",
            OrderDiscountPercent = 0m,
            Items = new[]
            {
                new
                {
                    LineItemType = "Labor",
                    DviRiskLevel = "Yellow",
                    IsMandatory = true,
                    IsWarrantyRework = false,
                    ItemCode = "DV-V1",
                    ItemName = "Công v1",
                    Unit = "Công",
                    Quantity = 1m,
                    UnitPrice = 1_000_000m,
                    DiscountPercent = 0m,
                    VatRate = 8m
                }
            }
        })).EnsureSuccessStatusCode();
        (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/send-quote", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/approve-by-advisor", new { AdvisorNote = "OK v1" })).EnsureSuccessStatusCode();

        Guid bayId = await factory.ExecuteDbAsync(async db =>
            (await db.ServiceBays.FirstAsync(b => b.Status == BayStatus.Available)).Id);
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/assign-bay-and-start", new { ServiceBayId = bayId })).EnsureSuccessStatusCode();

        // v2 supplemental: 500,000 + 10% VAT = 550,000
        var supResp = await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/supplemental-quotes", new
        {
            Items = new[]
            {
                new
                {
                    LineItemType = "Labor",
                    DviRiskLevel = "Red",
                    IsMandatory = false,
                    IsWarrantyRework = false,
                    ItemCode = "DV-V2",
                    ItemName = "Công phát sinh v2",
                    Unit = "Công",
                    Quantity = 1m,
                    UnitPrice = 500_000m,
                    DiscountPercent = 0m,
                    VatRate = 10m
                }
            }
        });
        supResp.EnsureSuccessStatusCode();
        string v2Token = (await supResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rawToken").GetString()!;

        using var anonClient = factory.CreateClient();
        var dviV2Resp = await anonClient.GetAsync($"/api/v1/dvi-portal/{v2Token}");
        dviV2Resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var dviV2Json = await dviV2Resp.Content.ReadFromJsonAsync<JsonElement>();
        dviV2Json.GetProperty("isSupplemental").GetBoolean().Should().BeTrue();
        dviV2Json.GetProperty("subtotalAmount").GetDecimal().Should().Be(500_000m);
        dviV2Json.GetProperty("vatAmount").GetDecimal().Should().Be(50_000m);
        dviV2Json.GetProperty("grandTotalAmount").GetDecimal().Should().Be(550_000m);
    }
}
