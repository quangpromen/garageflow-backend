using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using GarageFlow.Infrastructure.Jobs;
using GarageFlow.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GarageFlow.IntegrationTests;

[Collection("IntegrationTests")]
public sealed class PdfExportAndHangfireJobsIntegrationTests(GarageFlowWebApplicationFactory factory)
{
    private sealed class MutableTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtcNow;
        public override DateTimeOffset GetUtcNow() => _utcNow;
        public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;
    }

    [Fact]
    public async Task ExportPdf_Quote_JobCard_Invoice_ShouldReturnValidPdfAndEnforceRbac()
    {
        var adminClient = await factory.CreateAuthenticatedClientAsync("admin");
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");
        var techHungClient = await factory.CreateAuthenticatedClientAsync("tech.hung");

        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var vehicle = await db.Vehicles.FirstAsync();
            var part = await db.Parts.FirstAsync(p => p.OnHandQty >= 5m);
            var techHung = await db.Users.FirstAsync(u => u.Username == "tech.hung");
            var bay = await db.ServiceBays.FirstAsync(b => b.Status == BayStatus.Available);
            return new { vehicle.Id, vehicle.LatestOdo, PartId = part.Id, TechHungId = techHung.Id, BayId = bay.Id };
        });

        Guid roId = (await (await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = refs.Id,
            IntakeOdo = refs.LatestOdo + 400,
            FuelLevelPercent = (short)75,
            CustomerSymptoms = "Test QuestPDF 3 mẫu chứng từ tiếng Việt",
            IsMeterResetOverride = false
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var draftResp = await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{roId}/quote-draft", new
        {
            DiagnosticSummary = "Động cơ rung nhẹ, cần bảo dưỡng phanh và thay dầu",
            OrderDiscountPercent = 0m,
            Items = new object[]
            {
                new
                {
                    LineItemType = "StockPart",
                    DviRiskLevel = "Red",
                    IsMandatory = true,
                    IsWarrantyRework = false,
                    PartId = refs.PartId,
                    Quantity = 1m,
                    UnitPrice = 1_150_000m,
                    DiscountPercent = 0m,
                    VatRate = 8m
                },
                new
                {
                    LineItemType = "Labor",
                    DviRiskLevel = "Yellow",
                    IsMandatory = false,
                    IsWarrantyRework = false,
                    TechnicianId = refs.TechHungId,
                    ItemCode = "DV-PDF",
                    ItemName = "Thay dầu & kiểm tra hệ thống phanh",
                    Unit = "Công",
                    Quantity = 1m,
                    UnitPrice = 400_000m,
                    DiscountPercent = 0m,
                    VatRate = 8m
                }
            }
        });
        draftResp.EnsureSuccessStatusCode();
        Guid laborId = (await draftResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("lineItems").EnumerateArray()
            .Single(l => l.GetProperty("lineItemType").GetString() == "Labor")
            .GetProperty("id").GetGuid();

        var sendResp = await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/send-quote", null);
        sendResp.EnsureSuccessStatusCode();
        string rawToken = (await sendResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rawToken").GetString()!;

        // 1. RBAC on Quote PDF: Technician & WarehouseKeeper -> 403; Advisor & Admin -> 200 application/pdf
        (await techHungClient.GetAsync($"/api/v1/repair-orders/{roId}/pdf/quote")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await warehouseClient.GetAsync($"/api/v1/repair-orders/{roId}/pdf/quote")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var quotePdfResp = await advisorClient.GetAsync($"/api/v1/repair-orders/{roId}/pdf/quote?token={Uri.EscapeDataString(rawToken)}");
        quotePdfResp.StatusCode.Should().Be(HttpStatusCode.OK);
        quotePdfResp.Content.Headers.ContentType?.MediaType.Should().Be("application/pdf");
        byte[] quoteBytes = await quotePdfResp.Content.ReadAsByteArrayAsync();
        Encoding.ASCII.GetString(quoteBytes, 0, 5).Should().Be("%PDF-");
        quoteBytes.Length.Should().BeGreaterThan(2_000);

        // Progress to Paid so Job Card and Invoice PDFs have full data
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/approve-by-advisor", new { AdvisorNote = "Khách xác nhận duyệt" })).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/assign-bay-and-start", new { ServiceBayId = refs.BayId })).EnsureSuccessStatusCode();
        (await warehouseClient.PostAsJsonAsync($"/api/v1/inventory/ro/{roId}/issue-parts", new { })).EnsureSuccessStatusCode();
        (await techHungClient.PostAsync($"/api/v1/workshop/tasks/{laborId}/start", null)).EnsureSuccessStatusCode();
        (await techHungClient.PostAsync($"/api/v1/workshop/tasks/{laborId}/complete", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/submit-qc", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/qc-review", new { Passed = true })).EnsureSuccessStatusCode();

        // 2. Job Card PDF: Technician, WarehouseKeeper, Advisor, Admin ALL allowed (200 application/pdf)
        var techJobCardResp = await techHungClient.GetAsync($"/api/v1/repair-orders/{roId}/pdf/job-card");
        techJobCardResp.StatusCode.Should().Be(HttpStatusCode.OK);
        techJobCardResp.Content.Headers.ContentType?.MediaType.Should().Be("application/pdf");
        byte[] jobCardBytes = await techJobCardResp.Content.ReadAsByteArrayAsync();
        Encoding.ASCII.GetString(jobCardBytes, 0, 5).Should().Be("%PDF-");
        jobCardBytes.Length.Should().BeGreaterThan(2_000);

        (await warehouseClient.GetAsync($"/api/v1/repair-orders/{roId}/pdf/job-card")).StatusCode.Should().Be(HttpStatusCode.OK);

        // Invoice PDF before checkout -> 422
        (await advisorClient.GetAsync($"/api/v1/repair-orders/{roId}/pdf/invoice")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Checkout RO
        decimal grandTotal = (await (await advisorClient.GetAsync($"/api/v1/repair-orders/{roId}")).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("grandTotalAmount").GetDecimal();

        (await advisorClient.PostAsJsonAsync($"/api/v1/finance/ro/{roId}/checkout", new
        {
            Allocations = new[]
            {
                new { PayerType = "VehicleOwner", PayerCustomerId = (Guid?)null, PaymentMethod = "Cash", Amount = grandTotal }
            }
        })).EnsureSuccessStatusCode();

        // 3. Invoice PDF: Technician & WarehouseKeeper -> 403; Advisor & Admin -> 200 application/pdf
        (await techHungClient.GetAsync($"/api/v1/repair-orders/{roId}/pdf/invoice")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await warehouseClient.GetAsync($"/api/v1/repair-orders/{roId}/pdf/invoice")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var invoicePdfResp = await adminClient.GetAsync($"/api/v1/repair-orders/{roId}/pdf/invoice");
        invoicePdfResp.StatusCode.Should().Be(HttpStatusCode.OK);
        invoicePdfResp.Content.Headers.ContentType?.MediaType.Should().Be("application/pdf");
        byte[] invoiceBytes = await invoicePdfResp.Content.ReadAsByteArrayAsync();
        Encoding.ASCII.GetString(invoiceBytes, 0, 5).Should().Be("%PDF-");
        invoiceBytes.Length.Should().BeGreaterThan(2_000);

        // Invalid PDF type -> 400
        (await advisorClient.GetAsync($"/api/v1/repair-orders/{roId}/pdf/unknown")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task HangfireJobs_AndDashboard_ShouldExpireStaleQuotesAfter7Days_AndCreateMaintenanceRemindersAfter180Days()
    {
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");

        // Verify Hangfire Dashboard is accessible in Development
        using var dashClient = factory.CreateClient();
        var hangfireDashResp = await dashClient.GetAsync("/hangfire");
        hangfireDashResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var customer = await db.Customers.FirstAsync();
            var advisor = await db.Users.FirstAsync(u => u.Username == "advisor");
            var tech = await db.Users.FirstAsync(u => u.Username == "tech.hung");
            var bay = await db.ServiceBays.FirstAsync(b => b.Status == BayStatus.Available);
            return new { CustomerId = customer.Id, AdvisorId = advisor.Id, TechId = tech.Id, BayId = bay.Id };
        });

        // Create two dedicated vehicles so no pre-existing RO interferes
        Guid vQuoteId = (await (await advisorClient.PostAsJsonAsync("/api/v1/vehicles", new
        {
            CustomerId = refs.CustomerId,
            DisplayPlate = $"30K-Q{Guid.NewGuid():N}"[..9].ToUpperInvariant(),
            Brand = "Honda",
            Model = "CR-V",
            LatestOdo = 20_000
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        Guid vMaintId = (await (await advisorClient.PostAsJsonAsync("/api/v1/vehicles", new
        {
            CustomerId = refs.CustomerId,
            DisplayPlate = $"30K-M{Guid.NewGuid():N}"[..9].ToUpperInvariant(),
            Brand = "Mazda",
            Model = "Mazda3",
            LatestOdo = 40_000
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // 1. Create a Quoted RO (sent now -> expires at now + 7 days)
        Guid quotedRoId = (await (await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = vQuoteId,
            IntakeOdo = 20_100,
            FuelLevelPercent = (short)60,
            CustomerSymptoms = "Test ExpireStaleQuotesJob",
            IsMeterResetOverride = false
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        (await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{quotedRoId}/quote-draft", new
        {
            DiagnosticSummary = "Báo giá chờ duyệt",
            OrderDiscountPercent = 0m,
            Items = new[]
            {
                new
                {
                    LineItemType = "Labor",
                    DviRiskLevel = "Yellow",
                    IsMandatory = false,
                    IsWarrantyRework = false,
                    ItemCode = "DV-EXP",
                    ItemName = "Vệ sinh họng ga",
                    Unit = "Công",
                    Quantity = 1m,
                    UnitPrice = 300_000m,
                    DiscountPercent = 0m,
                    VatRate = 8m
                }
            }
        })).EnsureSuccessStatusCode();
        (await advisorClient.PostAsync($"/api/v1/repair-orders/{quotedRoId}/send-quote", null)).EnsureSuccessStatusCode();

        // 2. Create a Paid RO for vMaintId
        Guid paidRoId = (await (await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = vMaintId,
            IntakeOdo = 40_500,
            FuelLevelPercent = (short)80,
            CustomerSymptoms = "Test MaintenanceReminderScanJob",
            IsMeterResetOverride = false
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var paidDraftResp = await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{paidRoId}/quote-draft", new
        {
            DiagnosticSummary = "Bảo dưỡng 40,000km",
            OrderDiscountPercent = 0m,
            Items = new[]
            {
                new
                {
                    LineItemType = "Labor",
                    DviRiskLevel = "Yellow",
                    IsMandatory = true,
                    IsWarrantyRework = false,
                    TechnicianId = refs.TechId,
                    ItemCode = "DV-MAINT",
                    ItemName = "Bảo dưỡng định kỳ",
                    Unit = "Công",
                    Quantity = 1m,
                    UnitPrice = 500_000m,
                    DiscountPercent = 0m,
                    VatRate = 8m
                }
            }
        });
        paidDraftResp.EnsureSuccessStatusCode();
        Guid paidLaborId = (await paidDraftResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("lineItems")[0].GetProperty("id").GetGuid();

        (await advisorClient.PostAsync($"/api/v1/repair-orders/{paidRoId}/send-quote", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{paidRoId}/approve-by-advisor", new { AdvisorNote = "Khách xác nhận duyệt" })).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{paidRoId}/assign-bay-and-start", new { ServiceBayId = refs.BayId })).EnsureSuccessStatusCode();

        // Also create an InProgress RO with a pending supplemental quote v2 to verify ExpireStaleQuotesJob handles v2 cleanly
        var baysAvailable = await factory.ExecuteDbAsync(async db =>
            await db.ServiceBays.Where(b => b.Status == BayStatus.Available && b.Id != refs.BayId).Select(b => b.Id).FirstAsync());

        Guid supRoId = (await (await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = vQuoteId,
            IntakeOdo = 20_200,
            FuelLevelPercent = (short)70,
            CustomerSymptoms = "Test supplemental quote expiry",
            IsMeterResetOverride = false
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        (await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{supRoId}/quote-draft", new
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
                    ItemCode = "DV-SUP-V1",
                    ItemName = "Công gốc v1",
                    Unit = "Công",
                    Quantity = 1m,
                    UnitPrice = 300_000m,
                    DiscountPercent = 0m,
                    VatRate = 8m
                }
            }
        })).EnsureSuccessStatusCode();
        (await advisorClient.PostAsync($"/api/v1/repair-orders/{supRoId}/send-quote", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{supRoId}/approve-by-advisor", new { AdvisorNote = "Khách duyệt v1" })).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{supRoId}/assign-bay-and-start", new { ServiceBayId = baysAvailable })).EnsureSuccessStatusCode();
        var supV2Resp = await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{supRoId}/supplemental-quotes", new
        {
            Items = new[]
            {
                new
                {
                    LineItemType = "Labor",
                    DviRiskLevel = "Red",
                    IsMandatory = false,
                    IsWarrantyRework = false,
                    ItemCode = "DV-SUP-V2",
                    ItemName = "Phát sinh v2 chờ hết hạn",
                    Unit = "Công",
                    Quantity = 1m,
                    UnitPrice = 400_000m,
                    DiscountPercent = 0m,
                    VatRate = 8m
                }
            }
        });
        supV2Resp.EnsureSuccessStatusCode();
        Guid supRev2Id = (await supV2Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("quoteRevisionId").GetGuid();

        var techClient = await factory.CreateAuthenticatedClientAsync("tech.hung");
        (await techClient.PostAsync($"/api/v1/workshop/tasks/{paidLaborId}/start", null)).EnsureSuccessStatusCode();
        (await techClient.PostAsync($"/api/v1/workshop/tasks/{paidLaborId}/complete", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsync($"/api/v1/repair-orders/{paidRoId}/submit-qc", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{paidRoId}/qc-review", new { Passed = true })).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/finance/ro/{paidRoId}/checkout", new
        {
            Allocations = new[]
            {
                new { PayerType = "VehicleOwner", PayerCustomerId = (Guid?)null, PaymentMethod = "Cash", Amount = 540_000m }
            }
        })).EnsureSuccessStatusCode();

        var baseUtc = DateTimeOffset.UtcNow;
        var fakeTime = new MutableTimeProvider(baseUtc.AddDays(6));

        // 3. Run ExpireStaleQuotesJob at +6 days -> MUST NOT expire quotedRoId
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<ExpireStaleQuotesJob>>();
            var job = new ExpireStaleQuotesJob(db, factory.Notifier, fakeTime, logger);
            await job.ExecuteAsync();
        }

        await factory.ExecuteDbAsync(async db =>
        {
            var ro = await db.RepairOrders.AsNoTracking().FirstAsync(r => r.Id == quotedRoId);
            ro.Status.Should().Be(RepairOrderStatus.Quoted);
        });

        // Advance time to +7 days + 5 minutes -> MUST expire quotedRoId -> Expired / Closed + AuditLog QUOTE_EXPIRED
        fakeTime.SetUtcNow(baseUtc.AddDays(7).AddMinutes(5));
        factory.Notifier.Clear();
        int expiredCount;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<ExpireStaleQuotesJob>>();
            var job = new ExpireStaleQuotesJob(db, factory.Notifier, fakeTime, logger);
            expiredCount = await job.ExecuteAsync();
        }

        expiredCount.Should().BeGreaterThanOrEqualTo(2);
        await factory.ExecuteDbAsync(async db =>
        {
            var ro = await db.RepairOrders.Include(r => r.QuoteRevisions).AsNoTracking().FirstAsync(r => r.Id == quotedRoId);
            ro.Status.Should().Be(RepairOrderStatus.Expired);
            ro.KanbanStage.Should().Be(KanbanStage.Closed);
            ro.QuoteRevisions.Single().Status.Should().Be(QuoteRevisionStatus.Expired);

            var audit = await db.AuditLogs.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Action == "QUOTE_EXPIRED" && a.EntityId == quotedRoId.ToString());
            audit.Should().NotBeNull();

            var supRo = await db.RepairOrders.Include(r => r.QuoteRevisions).AsNoTracking().FirstAsync(r => r.Id == supRoId);
            supRo.Status.Should().Be(RepairOrderStatus.InProgress);
            supRo.KanbanStage.Should().Be(KanbanStage.OnBay);
            supRo.QuoteRevisions.Single(r => r.Id == supRev2Id).Status.Should().Be(QuoteRevisionStatus.Expired);

            var supAudit = await db.AuditLogs.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Action == "QUOTE_EXPIRED" && a.EntityId == supRoId.ToString());
            supAudit.Should().NotBeNull();
        });
        factory.Notifier.KanbanUpdatedEvents.Should().Contain(e => e.RepairOrderId == quotedRoId && e.TriggerAction == "QUOTE_EXPIRED");
        factory.Notifier.KanbanUpdatedEvents.Should().Contain(e => e.RepairOrderId == supRoId && e.TriggerAction == "QUOTE_EXPIRED");

        // 4. Run MaintenanceReminderScanJob at +100 days -> MUST NOT create reminder for vMaintId
        fakeTime.SetUtcNow(baseUtc.AddDays(100));
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<MaintenanceReminderScanJob>>();
            var job = new MaintenanceReminderScanJob(db, fakeTime, logger);
            await job.ExecuteAsync();
        }

        await factory.ExecuteDbAsync(async db =>
        {
            bool exists = await db.MaintenanceReminders.AnyAsync(m => m.VehicleId == vMaintId && m.LastRepairOrderId == paidRoId);
            exists.Should().BeFalse();
        });

        // Advance time to +181 days -> MUST create Pending reminder, and second run must be idempotent
        fakeTime.SetUtcNow(baseUtc.AddDays(181));
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<MaintenanceReminderScanJob>>();
            var job = new MaintenanceReminderScanJob(db, fakeTime, logger);
            int created = await job.ExecuteAsync();
            created.Should().BeGreaterThanOrEqualTo(1);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<MaintenanceReminderScanJob>>();
            var job = new MaintenanceReminderScanJob(db, fakeTime, logger);
            int createdSecondRun = await job.ExecuteAsync();
            createdSecondRun.Should().Be(0);
        }

        // Verify GET /api/v1/reports/maintenance-reminders & PATCH status -> Sent
        var listResp = await advisorClient.GetAsync($"/api/v1/reports/maintenance-reminders?vehicleId={vMaintId}&status=Pending");
        listResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var listJson = await listResp.Content.ReadFromJsonAsync<JsonElement>();
        listJson.GetProperty("totalCount").GetInt32().Should().Be(1);
        Guid reminderId = listJson.GetProperty("items")[0].GetProperty("id").GetGuid();

        var patchResp = await advisorClient.PatchAsJsonAsync($"/api/v1/reports/maintenance-reminders/{reminderId}/status", new
        {
            Status = "Sent"
        });
        patchResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var patchJson = await patchResp.Content.ReadFromJsonAsync<JsonElement>();
        patchJson.GetProperty("status").GetString().Should().Be("Sent");
        patchJson.GetProperty("sentAt").ValueKind.Should().NotBe(JsonValueKind.Null);
    }
}
