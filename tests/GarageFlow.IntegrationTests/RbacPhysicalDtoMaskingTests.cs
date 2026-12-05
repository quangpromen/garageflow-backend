using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using GarageFlow.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.IntegrationTests;

[Collection("IntegrationTests")]
public sealed class RbacPhysicalDtoMaskingTests(GarageFlowWebApplicationFactory factory)
{
    [Fact]
    public async Task GetRepairOrderById_With4RoleJwts_ShouldPhysicallyMaskSensitiveJsonFields()
    {
        var adminClient = await factory.CreateAuthenticatedClientAsync("admin");
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");
        var techClient = await factory.CreateAuthenticatedClientAsync("tech.hung");

        var seedRefs = await factory.ExecuteDbAsync(async db =>
        {
            var vehicle = await db.Vehicles.FirstAsync();
            var part = await db.Parts.FirstAsync(p => p.OnHandQty >= 5m);
            var supplier = await db.Suppliers.FirstAsync();
            var tech = await db.Users.FirstAsync(u => u.Username == "tech.hung");
            return new { vehicle.Id, vehicle.LatestOdo, PartId = part.Id, SupplierId = supplier.Id, TechId = tech.Id };
        });

        var createRoResp = await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = seedRefs.Id,
            IntakeOdo = seedRefs.LatestOdo + 10,
            FuelLevelPercent = (short)75,
            CustomerSymptoms = "Test RBAC physical DTO masking",
            IsMeterResetOverride = false
        });
        createRoResp.EnsureSuccessStatusCode();
        Guid roId = (await createRoResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var draftResp = await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{roId}/quote-draft", new
        {
            DiagnosticSummary = "Kiểm tra tổng quát RBAC",
            OrderDiscountPercent = 0m,
            Items = new object[]
            {
                new
                {
                    LineItemType = "StockPart",
                    DviRiskLevel = "Red",
                    IsMandatory = true,
                    IsWarrantyRework = false,
                    PartId = seedRefs.PartId,
                    Quantity = 1m,
                    UnitPrice = 987_654m,
                    DiscountPercent = 0m,
                    VatRate = 10m
                },
                new
                {
                    LineItemType = "BuyInPart",
                    DviRiskLevel = "Yellow",
                    IsMandatory = false,
                    IsWarrantyRework = false,
                    SupplierId = seedRefs.SupplierId,
                    ItemCode = "BUY-MASK",
                    ItemName = "Phụ tùng mua ngoài test masking",
                    Unit = "Cái",
                    Quantity = 1m,
                    EstimatedUnitCost = 432_111m,
                    UnitPrice = 678_912m,
                    DiscountPercent = 0m,
                    VatRate = 10m
                },
                new
                {
                    LineItemType = "Labor",
                    DviRiskLevel = "Yellow",
                    IsMandatory = false,
                    IsWarrantyRework = false,
                    TechnicianId = seedRefs.TechId,
                    ItemCode = "DV-MASK",
                    ItemName = "Công lắp đặt test masking",
                    DviFindingNote = "Tháo kiểm tra bu lông gầm",
                    Unit = "Công",
                    Quantity = 1m,
                    UnitPrice = 555_444m,
                    DiscountPercent = 0m,
                    VatRate = 8m
                }
            }
        });
        draftResp.EnsureSuccessStatusCode();

        (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/send-quote", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/approve-by-advisor", new
        {
            AdvisorNote = "Khách hàng đồng ý duyệt toàn bộ hạng mục"
        })).EnsureSuccessStatusCode();

        (await warehouseClient.PostAsJsonAsync($"/api/v1/inventory/ro/{roId}/issue-parts", new { })).EnsureSuccessStatusCode();

        // Call GET /api/v1/repair-orders/{id} using all 4 JWTs and assert directly on raw JSON strings
        string adminJson = await (await adminClient.GetAsync($"/api/v1/repair-orders/{roId}")).Content.ReadAsStringAsync();
        string advisorJson = await (await advisorClient.GetAsync($"/api/v1/repair-orders/{roId}")).Content.ReadAsStringAsync();
        string warehouseJson = await (await warehouseClient.GetAsync($"/api/v1/repair-orders/{roId}")).Content.ReadAsStringAsync();
        string techJson = await (await techClient.GetAsync($"/api/v1/repair-orders/{roId}")).Content.ReadAsStringAsync();

        // 1. Admin sees everything (cost, commission, profit, prices)
        var adminProps = GetAllJsonPropertyNames(adminJson);
        adminProps.Should().Contain(["estimatedUnitCost", "unitCostSnapshot", "commissionAmountSnapshot", "netProfitPreview", "unitPriceSnapshot", "grandTotalAmount"]);
        adminProps.Should().NotContain("tokenHash");
        adminJson.Should().Contain("\"estimatedUnitCost\"");
        adminJson.Should().Contain("\"unitCostSnapshot\"");
        adminJson.Should().Contain("\"commissionAmountSnapshot\"");
        adminJson.Should().Contain("\"netProfitPreview\"");
        adminJson.Should().Contain("\"unitPriceSnapshot\"");
        adminJson.Should().Contain("\"grandTotalAmount\"");
        adminJson.Should().NotContain("\"tokenHash\"");

        // 2. ServiceAdvisor sees sales prices, NEVER cost/profit/commission
        var advisorProps = GetAllJsonPropertyNames(advisorJson);
        advisorProps.Should().Contain(["unitPriceSnapshot", "grandTotalAmount", "vatAmount"]);
        advisorProps.Should().NotContain(["estimatedUnitCost", "unitCostSnapshot", "weightedAvgCost", "netProfitPreview", "commissionAmountSnapshot", "commissionPercentSnapshot"]);
        advisorJson.Should().Contain("\"unitPriceSnapshot\"");
        advisorJson.Should().Contain("\"grandTotalAmount\"");
        advisorJson.Should().Contain("\"vatAmount\"");
        advisorJson.Should().NotContainEquivalentOf("estimatedUnitCost");
        advisorJson.Should().NotContainEquivalentOf("unitCostSnapshot");
        advisorJson.Should().NotContainEquivalentOf("weightedAvgCost");
        advisorJson.Should().NotContainEquivalentOf("netProfitPreview");
        advisorJson.Should().NotContainEquivalentOf("commissionAmountSnapshot");
        advisorJson.Should().NotContainEquivalentOf("commissionPercentSnapshot");

        // 3. WarehouseKeeper sees SKU/shelf/quantities/supplier, NEVER sell prices or RO costs
        var warehouseProps = GetAllJsonPropertyNames(warehouseJson);
        warehouseProps.Should().Contain(["sku", "shelfLocation", "reservedQty", "issuedQty", "supplierName"]);
        warehouseProps.Should().NotContain(["unitPriceSnapshot", "grandTotalAmount", "subtotalAmount", "discountPercent", "vatRate", "totalAmount", "unitCostSnapshot", "estimatedUnitCost", "netProfitPreview"]);
        warehouseJson.Should().Contain("\"sku\"");
        warehouseJson.Should().Contain("\"shelfLocation\"");
        warehouseJson.Should().Contain("\"reservedQty\"");
        warehouseJson.Should().Contain("\"issuedQty\"");
        warehouseJson.Should().Contain("\"supplierName\"");
        warehouseJson.Should().NotContainEquivalentOf("unitPriceSnapshot");
        warehouseJson.Should().NotContainEquivalentOf("grandTotalAmount");
        warehouseJson.Should().NotContainEquivalentOf("subtotalAmount");
        warehouseJson.Should().NotContainEquivalentOf("discountPercent");
        warehouseJson.Should().NotContainEquivalentOf("vatRate");
        warehouseJson.Should().NotContainEquivalentOf("totalAmount");
        warehouseJson.Should().NotContainEquivalentOf("unitCostSnapshot");
        warehouseJson.Should().NotContainEquivalentOf("estimatedUnitCost");
        warehouseJson.Should().NotContainEquivalentOf("netProfitPreview");

        // 4. Technician sees ZERO monetary fields or amounts
        var techProps = GetAllJsonPropertyNames(techJson);
        techProps.Should().Contain(["laborTasks", "partsToInstall", "dviFindingNote"]);
        techProps.Should().NotContain(p =>
            p.Contains("price", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("cost", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("subtotal", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("discount", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("vat", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("total", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("profit", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("commission", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("netAmount", StringComparison.OrdinalIgnoreCase));
        techJson.Should().Contain("\"laborTasks\"");
        techJson.Should().Contain("\"partsToInstall\"");
        techJson.Should().Contain("\"dviFindingNote\"");
        techJson.Should().NotContainEquivalentOf("unitPrice");
        techJson.Should().NotContainEquivalentOf("unitCost");
        techJson.Should().NotContainEquivalentOf("estimatedUnitCost");
        techJson.Should().NotContainEquivalentOf("subtotal");
        techJson.Should().NotContainEquivalentOf("discount");
        techJson.Should().NotContainEquivalentOf("vat");
        techJson.Should().NotContainEquivalentOf("grandTotal");
        techJson.Should().NotContainEquivalentOf("totalAmount");
        techJson.Should().NotContainEquivalentOf("netAmount");
        techJson.Should().NotContainEquivalentOf("netProfit");
        techJson.Should().NotContainEquivalentOf("commission");
        techJson.Should().NotContain("987654");
        techJson.Should().NotContain("678912");
        techJson.Should().NotContain("555444");
        techJson.Should().NotContain("432111");
    }

    private static HashSet<string> GetAllJsonPropertyNames(string rawJson)
    {
        using var doc = JsonDocument.Parse(rawJson);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        CollectPropertyNames(doc.RootElement, names);
        return names;
    }

    private static void CollectPropertyNames(JsonElement element, HashSet<string> names)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    names.Add(prop.Name);
                    CollectPropertyNames(prop.Value, names);
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    CollectPropertyNames(item, names);
                }
                break;
        }
    }

    [Fact]
    public async Task SuppliersGet_ShouldBeForbiddenForTechnician_AndAllowedForOperationsStaff()
    {
        var techClient = await factory.CreateAuthenticatedClientAsync("tech.hung");
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");
        var adminClient = await factory.CreateAuthenticatedClientAsync("admin");

        var techRes = await techClient.GetAsync("/api/v1/suppliers");
        techRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await advisorClient.GetAsync("/api/v1/suppliers")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await warehouseClient.GetAsync("/api/v1/suppliers")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await adminClient.GetAsync("/api/v1/suppliers")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task CreateCustomer_CorporateWithoutTaxCode_ShouldReturn400BadRequest()
    {
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");

        var response = await advisorClient.PostAsJsonAsync("/api/v1/customers", new
        {
            CustomerType = "Corporate",
            FullName = "Công ty Thiếu Mã Số Thuế",
            Phone = "0243999000",
            TaxCode = "",
            CreditLimit = 0m,
            PaymentTermDays = 0
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
