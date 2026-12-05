using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using GarageFlow.Application.Features.Inventory.Dtos;
using GarageFlow.Domain.Enums;
using GarageFlow.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.IntegrationTests;

[Collection("IntegrationTests")]
public sealed class ConcurrencyRaceConditionTests(GarageFlowWebApplicationFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task ApproveByAdvisor_10ParallelRequestsForLast1Part_ShouldAllowOnly1ReservationWithoutNegativeStock()
    {
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");

        string uniqueSku = $"PT-RACE-RES-{Guid.NewGuid():N}"[..20].ToUpperInvariant();
        var createPartResp = await warehouseClient.PostAsJsonAsync("/api/v1/inventory/parts", new
        {
            Sku = uniqueSku,
            OemCode = "RACE-OEM-1",
            Name = "Phụ tùng tranh chấp giữ chỗ cuối cùng",
            Category = "Hệ thống Treo",
            Unit = "Cái",
            ShelfLocation = "Kệ Z1-01",
            DefaultSellPrice = 2_500_000m,
            DefaultVatRate = 10m,
            MinStock = 1m,
            DefaultWarrantyMonths = 12,
            DefaultWarrantyKm = 20_000
        });
        createPartResp.EnsureSuccessStatusCode();
        var partJson = await createPartResp.Content.ReadFromJsonAsync<JsonElement>();
        Guid partId = partJson.GetProperty("id").GetGuid();

        Guid supplierId = await factory.ExecuteDbAsync(db => db.Suppliers.Select(s => s.Id).FirstAsync());

        // Import exact Quantity = 1 => OnHandQty = 1, ReservedQty = 0
        var receiptResp = await warehouseClient.PostAsJsonAsync("/api/v1/inventory/purchase-receipts", new
        {
            SupplierId = supplierId,
            SupplierInvoiceNo = "HD-RACE-RES",
            Notes = "Nhập đúng 1 cái phục vụ test concurrency",
            Items = new[]
            {
                new { PartId = partId, Quantity = 1m, ImportUnitCost = 1_500_000m }
            }
        });
        receiptResp.EnsureSuccessStatusCode();

        Guid vehicleId = await factory.ExecuteDbAsync(db => db.Vehicles.Select(v => v.Id).FirstAsync());
        int baseOdo = await factory.ExecuteDbAsync(db => db.Vehicles.Where(v => v.Id == vehicleId).Select(v => v.LatestOdo).FirstAsync());

        // Prepare 10 Quoted ROs each requesting Quantity = 1 of this last unit
        var roIds = new List<Guid>(10);
        for (int i = 0; i < 10; i++)
        {
            var createRoResp = await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
            {
                VehicleId = vehicleId,
                IntakeOdo = baseOdo + i + 1,
                FuelLevelPercent = (short)50,
                CustomerSymptoms = $"Test concurrency reserve #{i + 1}",
                IsMeterResetOverride = false
            });
            createRoResp.EnsureSuccessStatusCode();
            Guid roId = (await createRoResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

            var draftResp = await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{roId}/quote-draft", new
            {
                DiagnosticSummary = "Cần thay phụ tùng cuối cùng",
                OrderDiscountPercent = 0m,
                Items = new[]
                {
                    new
                    {
                        LineItemType = "StockPart",
                        DviRiskLevel = "Red",
                        IsMandatory = false,
                        IsWarrantyRework = false,
                        PartId = partId,
                        Quantity = 1m,
                        DiscountPercent = 0m
                    }
                }
            });
            draftResp.EnsureSuccessStatusCode();

            var sendResp = await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/send-quote", null);
            sendResp.EnsureSuccessStatusCode();

            roIds.Add(roId);
        }

        // Fire 10 simultaneous requests using 10 independent HttpClients
        var clients = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => factory.CreateAuthenticatedClientAsync("advisor")));
        var tasks = roIds.Select((roId, idx) =>
            clients[idx].PostAsJsonAsync($"/api/v1/repair-orders/{roId}/approve-by-advisor", new
            {
                AdvisorNote = $"Duyệt đồng thời #{idx + 1}"
            }));

        var responses = await Task.WhenAll(tasks);

        // Zero 500 Internal Server Errors allowed
        responses.Should().NotContain(r => (int)r.StatusCode >= 500);
        responses.Should().OnlyContain(r =>
            r.StatusCode == HttpStatusCode.OK ||
            r.StatusCode == HttpStatusCode.Conflict);

        await factory.ExecuteDbAsync(async db =>
        {
            var part = await db.Parts.AsNoTracking().FirstAsync(p => p.Id == partId);
            part.OnHandQty.Should().Be(1m);
            part.ReservedQty.Should().Be(1m);
            part.AvailableQty.Should().Be(0m);

            var lines = await db.RoLineItems.AsNoTracking()
                .Where(li => roIds.Contains(li.RepairOrderId) && li.PartId == partId)
                .ToListAsync();

            lines.Count(l => l.FulfillmentStatus == FulfillmentStatus.Reserved && l.ReservedQty == 1m).Should().Be(1);
            lines.Sum(l => l.ReservedQty).Should().Be(1m);

            var ledgers = await db.StockLedgers.AsNoTracking()
                .Where(l => l.PartId == partId)
                .ToListAsync();

            ledgers.Count(l => l.MovementType == StockMovementType.ReserveForRO).Should().Be(1);
            ledgers.Sum(l => l.OnHandDelta).Should().Be(part.OnHandQty);
            ledgers.Sum(l => l.ReservedDelta).Should().Be(part.ReservedQty);
        });
    }

    [Fact]
    public async Task IssueParts_10ParallelRequestsForLast1Part_ShouldAllowOnly1IssueAndZeroNegativeStock()
    {
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");

        string uniqueSku = $"PT-RACE-ISS-{Guid.NewGuid():N}"[..20].ToUpperInvariant();
        var createPartResp = await warehouseClient.PostAsJsonAsync("/api/v1/inventory/parts", new
        {
            Sku = uniqueSku,
            OemCode = "RACE-OEM-2",
            Name = "Phụ tùng tranh chấp xuất kho cuối cùng",
            Category = "Hệ thống Phanh",
            Unit = "Cái",
            ShelfLocation = "Kệ Z2-01",
            DefaultSellPrice = 1_900_000m,
            DefaultVatRate = 10m,
            MinStock = 1m,
            DefaultWarrantyMonths = 12,
            DefaultWarrantyKm = 20_000
        });
        createPartResp.EnsureSuccessStatusCode();
        Guid partId = (await createPartResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        Guid supplierId = await factory.ExecuteDbAsync(db => db.Suppliers.Select(s => s.Id).FirstAsync());
        Guid vehicleId = await factory.ExecuteDbAsync(db => db.Vehicles.Select(v => v.Id).FirstAsync());
        int baseOdo = await factory.ExecuteDbAsync(db => db.Vehicles.Where(v => v.Id == vehicleId).Select(v => v.LatestOdo).FirstAsync());

        // Approve 10 ROs while stock = 0 (all become Approved with Shortage, ReservedQty = 0)
        var roIds = new List<Guid>(10);
        for (int i = 0; i < 10; i++)
        {
            var createRoResp = await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
            {
                VehicleId = vehicleId,
                IntakeOdo = baseOdo + 100 + i,
                FuelLevelPercent = (short)50,
                CustomerSymptoms = $"Test concurrency issue #{i + 1}",
                IsMeterResetOverride = false
            });
            createRoResp.EnsureSuccessStatusCode();
            Guid roId = (await createRoResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

            var draftResp = await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{roId}/quote-draft", new
            {
                DiagnosticSummary = "Chờ hàng về xuất kho",
                OrderDiscountPercent = 0m,
                Items = new[]
                {
                    new
                    {
                        LineItemType = "StockPart",
                        DviRiskLevel = "Red",
                        IsMandatory = false,
                        IsWarrantyRework = false,
                        PartId = partId,
                        Quantity = 1m,
                        DiscountPercent = 0m
                    }
                }
            });
            draftResp.EnsureSuccessStatusCode();

            (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/send-quote", null)).EnsureSuccessStatusCode();
            (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/approve-by-advisor", new
            {
                AdvisorNote = $"Duyệt chờ hàng #{i + 1}"
            })).EnsureSuccessStatusCode();

            roIds.Add(roId);
        }

        // Now import exactly 1 unit => OnHandQty = 1, ReservedQty = 0
        var receiptResp = await warehouseClient.PostAsJsonAsync("/api/v1/inventory/purchase-receipts", new
        {
            SupplierId = supplierId,
            SupplierInvoiceNo = "HD-RACE-ISS",
            Notes = "Nhập đúng 1 cái trước khi 10 thủ kho bấm xuất",
            Items = new[]
            {
                new { PartId = partId, Quantity = 1m, ImportUnitCost = 1_200_000m }
            }
        });
        receiptResp.EnsureSuccessStatusCode();

        // Fire 10 parallel IssueToRO requests simultaneously!
        var warehouseClients = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => factory.CreateAuthenticatedClientAsync("warehouse")));
        var issueTasks = roIds.Select((roId, idx) =>
            warehouseClients[idx].PostAsJsonAsync($"/api/v1/inventory/ro/{roId}/issue-parts", new
            {
                Notes = $"Xuất đồng thời #{idx + 1}"
            }));

        var responses = await Task.WhenAll(issueTasks);

        // Exactly 1 thread wins physical stock; remaining 9 fail cleanly with 409 or 422 (zero 500s)
        responses.Should().NotContain(r => (int)r.StatusCode >= 500);
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        responses.Count(r => r.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity).Should().Be(9);

        await factory.ExecuteDbAsync(async db =>
        {
            var part = await db.Parts.AsNoTracking().FirstAsync(p => p.Id == partId);
            part.OnHandQty.Should().Be(0m);
            part.ReservedQty.Should().Be(0m);
            part.AvailableQty.Should().Be(0m);

            var lines = await db.RoLineItems.AsNoTracking()
                .Where(li => roIds.Contains(li.RepairOrderId) && li.PartId == partId)
                .ToListAsync();

            lines.Count(l => l.FulfillmentStatus == FulfillmentStatus.Issued && l.IssuedQty == 1m).Should().Be(1);
            lines.Sum(l => l.IssuedQty).Should().Be(1m);

            var ledgers = await db.StockLedgers.AsNoTracking()
                .Where(l => l.PartId == partId)
                .ToListAsync();

            ledgers.Count(l => l.MovementType == StockMovementType.IssueToRO).Should().Be(1);
            ledgers.Sum(l => l.OnHandDelta).Should().Be(part.OnHandQty);
            ledgers.Sum(l => l.ReservedDelta).Should().Be(part.ReservedQty);
        });
    }
}
