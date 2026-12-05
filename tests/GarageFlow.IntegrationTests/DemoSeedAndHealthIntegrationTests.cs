using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Enums;
using GarageFlow.Infrastructure.Jobs;
using GarageFlow.Infrastructure.Persistence;
using GarageFlow.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GarageFlow.IntegrationTests;

public sealed class DemoSeedAndHealthIntegrationTests(GarageFlowWebApplicationFactory factory)
    : IClassFixture<GarageFlowWebApplicationFactory>
{
    [Fact]
    public async Task HealthEndpoint_Anonymous_ShouldReturn200Healthy()
    {
        using var anonClient = factory.CreateClient();
        var response = await anonClient.GetAsync("/health");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        json.GetProperty("status").GetString().Should().Be("Healthy");
        json.GetProperty("service").GetString().Should().Be("garageflow-api");
        json.GetProperty("database").GetString().Should().Be("Connected");
    }

    [Fact]
    public async Task InitialDataSeeder_ShouldPopulateFullDemoDataset_MatchLedger_ExposeDemoMagicLink_AndTriggerMaintenanceJob()
    {
        var adminClient = await factory.CreateAuthenticatedClientAsync("admin");
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");

        Guid roQuotedId = Guid.Empty;
        Guid roSuppInProgressId = Guid.Empty;
        Guid roOldPaidId = Guid.Empty;

        await factory.ExecuteDbAsync(async db =>
        {
            // 1. Users (4 1-click demo + 2 technicians)
            var users = await db.Users.AsNoTracking().ToListAsync();
            users.Should().HaveCount(6);
            users.Count(u => u.IsDemoAccount).Should().Be(4);
            users.Select(u => u.Username).Should().Contain(["admin", "advisor", "warehouse", "tech.hung", "tech.tuan", "tech.minh"]);

            // 2. Customers (10 Individual, 3 Corporate, 2 Insurance)
            var customers = await db.Customers.AsNoTracking().ToListAsync();
            customers.Should().HaveCount(15);
            customers.Count(c => c.CustomerType == CustomerType.Individual).Should().Be(10);
            customers.Count(c => c.CustomerType == CustomerType.Corporate).Should().Be(3);
            customers.Count(c => c.CustomerType == CustomerType.Insurance).Should().Be(2);
            customers.Where(c => c.CustomerType == CustomerType.Corporate)
                .Should().OnlyContain(c => !string.IsNullOrWhiteSpace(c.TaxCode) && c.CreditLimit > 0m);

            // 3. Vehicles (18)
            var vehicles = await db.Vehicles.AsNoTracking().ToListAsync();
            vehicles.Should().HaveCount(18);

            // 4. ServiceBays (6 total: 2 Occupied, 4 Available)
            var bays = await db.ServiceBays.AsNoTracking().ToListAsync();
            bays.Should().HaveCount(6);
            bays.Count(b => b.Status == BayStatus.Occupied).Should().Be(2);
            bays.Count(b => b.Status == BayStatus.Available).Should().Be(4);

            // 5. Suppliers (5) & Parts (50) with >=4 low stock & PT-SUS-SHK01 AvailableQty = 1
            var suppliers = await db.Suppliers.AsNoTracking().ToListAsync();
            suppliers.Should().HaveCount(5);

            var parts = await db.Parts.AsNoTracking().ToListAsync();
            parts.Should().HaveCount(50);
            parts.Count(p => p.OnHandQty < p.MinStock).Should().BeGreaterThanOrEqualTo(4);

            var contentionPart = parts.Single(p => p.Sku == "PT-SUS-SHK01");
            contentionPart.OnHandQty.Should().Be(1m);
            contentionPart.ReservedQty.Should().Be(0m);
            contentionPart.AvailableQty.Should().Be(1m);

            // 6. StockLedger 100% reconciliation across ALL 50 parts
            var ledgerSums = await db.StockLedgers
                .AsNoTracking()
                .GroupBy(l => l.PartId)
                .Select(g => new
                {
                    PartId = g.Key,
                    OnHandSum = g.Sum(x => x.OnHandDelta),
                    ReservedSum = g.Sum(x => x.ReservedDelta)
                })
                .ToDictionaryAsync(x => x.PartId);

            foreach (var part in parts)
            {
                ledgerSums.Should().ContainKey(part.Id);
                ledgerSums[part.Id].OnHandSum.Should().Be(part.OnHandQty, $"SKU {part.Sku} OnHandQty must match StockLedger");
                ledgerSums[part.Id].ReservedSum.Should().Be(part.ReservedQty, $"SKU {part.Sku} ReservedQty must match StockLedger");
            }

            // 7. 12 Repair Orders distributed across all required statuses
            var orders = await db.RepairOrders
                .AsNoTracking()
                .Include(r => r.QuoteRevisions)
                .Include(r => r.LineItems)
                .ToListAsync();

            orders.Should().HaveCount(12);
            orders.Count(r => r.Status == RepairOrderStatus.Received).Should().Be(2);
            orders.Count(r => r.Status == RepairOrderStatus.Quoted).Should().Be(2);
            orders.Count(r => r.Status == RepairOrderStatus.Approved).Should().Be(2);
            orders.Count(r => r.Status == RepairOrderStatus.InProgress).Should().Be(2);
            orders.Count(r => r.Status == RepairOrderStatus.QC).Should().Be(1);
            orders.Count(r => r.Status == RepairOrderStatus.Completed).Should().Be(1);
            orders.Count(r => r.Status == RepairOrderStatus.Paid).Should().Be(2);

            orders.Where(r => r.Status == RepairOrderStatus.Approved).Should().OnlyContain(r =>
                r.KanbanStage == KanbanStage.WaitingParts &&
                r.LineItems.Any(li => li.LineItemType == LineItemType.StockPart && li.FulfillmentStatus == FulfillmentStatus.Reserved) &&
                r.LineItems.Any(li => li.LineItemType == LineItemType.BuyInPart && li.FulfillmentStatus == FulfillmentStatus.OrderedBuyIn));

            roQuotedId = orders.Single(r => r.RoNumber == "RO-DEMO-0003").Id;
            roSuppInProgressId = orders.Single(r => r.RoNumber == "RO-DEMO-0008").Id;

            var roSupp = orders.Single(r => r.Id == roSuppInProgressId);
            roSupp.QuoteRevisions.Should().Contain(q => q.IsSupplemental && q.RevisionNumber == 2 && q.Status == QuoteRevisionStatus.Sent && q.DemoRawToken != null);

            var oldPaidRo = orders.Single(r => r.RoNumber == "RO-DEMO-0012");
            roOldPaidId = oldPaidRo.Id;
            oldPaidRo.PaidAt.Should().BeBefore(DateTimeOffset.UtcNow.AddDays(-180));

            var existingReminders = await db.MaintenanceReminders.CountAsync();
            existingReminders.Should().Be(0);

            var invoices = await db.Invoices.Include(i => i.PaymentAllocations).AsNoTracking().ToListAsync();
            invoices.Should().HaveCount(2);
            invoices.Should().OnlyContain(i =>
                i.Status == InvoiceStatus.Issued &&
                i.NetProfitSnapshot > 0m &&
                i.PaymentAllocations.Sum(a => a.Amount) == i.GrandTotalInclVat);
        });

        // 8. DemoMagicLinkPath exposed on RoQuoteRevisionSummaryDto ONLY for Admin & ServiceAdvisor
        var adminRoJson = await (await adminClient.GetAsync($"/api/v1/repair-orders/{roQuotedId}")).Content.ReadFromJsonAsync<JsonElement>();
        adminRoJson.GetProperty("quoteRevisions")[0].GetProperty("demoMagicLinkPath").GetString()
            .Should().Be("/quote/demo-quote-cx5-51k88215-v1");

        var advisorRoJson = await (await advisorClient.GetAsync($"/api/v1/repair-orders/{roQuotedId}")).Content.ReadFromJsonAsync<JsonElement>();
        advisorRoJson.GetProperty("quoteRevisions")[0].GetProperty("demoMagicLinkPath").GetString()
            .Should().Be("/quote/demo-quote-cx5-51k88215-v1");

        var suppRoJson = await (await advisorClient.GetAsync($"/api/v1/repair-orders/{roSuppInProgressId}")).Content.ReadFromJsonAsync<JsonElement>();
        var rev2 = suppRoJson.GetProperty("quoteRevisions").EnumerateArray().Single(r => r.GetProperty("revisionNumber").GetInt32() == 2);
        rev2.GetProperty("demoMagicLinkPath").GetString().Should().Be("/quote/demo-supp-c300-51h33988-v2");

        string warehouseRoRaw = await (await warehouseClient.GetAsync($"/api/v1/repair-orders/{roQuotedId}")).Content.ReadAsStringAsync();
        warehouseRoRaw.Should().NotContainEquivalentOf("demoMagicLinkPath");

        // 9. Anonymous DVI portal works immediately with seeded demo raw token & includes sample media
        using var anonClient = factory.CreateClient();
        var dviResp = await anonClient.GetAsync("/api/v1/dvi-portal/demo-quote-cx5-51k88215-v1");
        dviResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var dviJson = await dviResp.Content.ReadFromJsonAsync<JsonElement>();
        dviJson.GetProperty("canRespond").GetBoolean().Should().BeTrue();
        dviJson.GetProperty("intakeMedia").GetArrayLength().Should().BeGreaterThanOrEqualTo(4);
        dviJson.GetProperty("groups").GetProperty("red").EnumerateArray()
            .Single(item => item.GetProperty("itemCode").GetString() == "PT-BRK-FR01")
            .GetProperty("media").GetArrayLength().Should().BeGreaterThanOrEqualTo(1);
        dviJson.GetProperty("groups").GetProperty("yellow").EnumerateArray()
            .Single(item => item.GetProperty("itemCode").GetString() == "PT-FLT-AIR02")
            .GetProperty("media").GetArrayLength().Should().BeGreaterThanOrEqualTo(1);

        // 10. Verify sample PNGs uploaded cleanly to object storage (valid PNG magic bytes)
        var fakeStorage = factory.Services.GetRequiredService<IObjectStorageService>() as FakeObjectStorageService;
        fakeStorage.Should().NotBeNull();
        fakeStorage!.UploadedObjects.Count.Should().BeGreaterThanOrEqualTo(9);
        foreach (var (_, entry) in fakeStorage.UploadedObjects)
        {
            entry.ContentType.Should().Be("image/png");
            entry.Content.Take(8).Should().Equal(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A);
        }

        // 11. Triggering MaintenanceReminderScanJob generates reminder for the 185-day-old Paid RO
        using (var scope = factory.Services.CreateScope())
        {
            var job = scope.ServiceProvider.GetRequiredService<MaintenanceReminderScanJob>();
            int created = await job.ExecuteAsync();
            created.Should().BeGreaterThanOrEqualTo(1);
        }

        await factory.ExecuteDbAsync(async db =>
        {
            var reminder = await db.MaintenanceReminders.AsNoTracking()
                .FirstOrDefaultAsync(m => m.LastRepairOrderId == roOldPaidId);
            reminder.Should().NotBeNull();
            reminder!.Status.Should().Be(ReminderStatus.Pending);
        });

        // 12. Idempotency check: re-running SeedAsync must not duplicate any records
        using (var scope = factory.Services.CreateScope())
        {
            var seeder = scope.ServiceProvider.GetRequiredService<InitialDataSeeder>();
            await seeder.SeedAsync();
        }

        await factory.ExecuteDbAsync(async db =>
        {
            (await db.Users.CountAsync()).Should().Be(6);
            (await db.Customers.CountAsync()).Should().Be(15);
            (await db.Vehicles.CountAsync()).Should().Be(18);
            (await db.Parts.CountAsync()).Should().Be(50);
            (await db.RepairOrders.CountAsync()).Should().Be(12);
        });
    }
}
