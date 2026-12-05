using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using GarageFlow.Domain.Enums;
using GarageFlow.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.IntegrationTests;

[Collection("IntegrationTests")]
public sealed class WorkshopKanbanAndTechnicianIntegrationTests(GarageFlowWebApplicationFactory factory)
{
    [Fact]
    public async Task WorkshopKanban_5ColumnsAndRoleMasking_ShouldReturn5ColumnsAndMaskPerRole()
    {
        var adminClient = await factory.CreateAuthenticatedClientAsync("admin");
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");
        var techClient = await factory.CreateAuthenticatedClientAsync("tech.hung");

        // Technician must be forbidden on Kanban board
        var techKanban = await techClient.GetAsync("/api/v1/workshop/kanban");
        techKanban.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        string adminJson = await (await adminClient.GetAsync("/api/v1/workshop/kanban")).Content.ReadAsStringAsync();
        string advisorJson = await (await advisorClient.GetAsync("/api/v1/workshop/kanban")).Content.ReadAsStringAsync();
        string warehouseJson = await (await warehouseClient.GetAsync("/api/v1/workshop/kanban")).Content.ReadAsStringAsync();

        using var adminDoc = JsonDocument.Parse(adminJson);
        var columns = adminDoc.RootElement.GetProperty("columns");
        columns.GetArrayLength().Should().Be(5);
        columns.EnumerateArray().Select(c => c.GetProperty("columnKey").GetString()).Should().ContainInOrder(
            "WaitingApproval", "WaitingParts", "OnBay", "QualityCheck", "ReadyForPickup");

        adminDoc.RootElement.GetProperty("serviceBays").GetArrayLength().Should().BeGreaterOrEqualTo(6);

        // Create a quoted RO so there is at least one card on the board to verify field masking
        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var vehicle = await db.Vehicles.FirstAsync();
            var part = await db.Parts.FirstAsync(p => p.OnHandQty >= 5m);
            return new { vehicle.Id, vehicle.LatestOdo, PartId = part.Id };
        });

        var createRo = await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = refs.Id,
            IntakeOdo = refs.LatestOdo + 70,
            FuelLevelPercent = (short)60,
            CustomerSymptoms = "Test Kanban Role Masking",
            IsMeterResetOverride = false
        });
        createRo.EnsureSuccessStatusCode();
        Guid roId = (await createRo.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        (await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{roId}/quote-draft", new
        {
            DiagnosticSummary = "Test Kanban",
            OrderDiscountPercent = 0m,
            Items = new[]
            {
                new
                {
                    LineItemType = "StockPart",
                    DviRiskLevel = "Yellow",
                    IsMandatory = false,
                    IsWarrantyRework = false,
                    PartId = refs.PartId,
                    Quantity = 1m,
                    UnitPrice = 888_000m,
                    DiscountPercent = 0m
                }
            }
        })).EnsureSuccessStatusCode();
        (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/send-quote", null)).EnsureSuccessStatusCode();

        adminJson = await (await adminClient.GetAsync("/api/v1/workshop/kanban")).Content.ReadAsStringAsync();
        advisorJson = await (await advisorClient.GetAsync("/api/v1/workshop/kanban")).Content.ReadAsStringAsync();
        warehouseJson = await (await warehouseClient.GetAsync("/api/v1/workshop/kanban")).Content.ReadAsStringAsync();

        adminJson.Should().Contain("\"netProfitPreview\"");
        advisorJson.Should().Contain("\"grandTotalAmount\"");
        advisorJson.Should().NotContainEquivalentOf("netProfitPreview");
        advisorJson.Should().NotContainEquivalentOf("unitCost");

        warehouseJson.Should().NotContainEquivalentOf("grandTotalAmount");
        warehouseJson.Should().NotContainEquivalentOf("netProfitPreview");
        warehouseJson.Should().NotContainEquivalentOf("customerPhone");
        warehouseJson.Should().NotContain("888000");
    }

    [Fact]
    public async Task TechnicianWorkflow_Scoping_MyTasks_ZeroMoney_StartComplete_FailQcAndReassignBay()
    {
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");
        var techHungClient = await factory.CreateAuthenticatedClientAsync("tech.hung");
        var techTuanClient = await factory.CreateAuthenticatedUserClientAsync("tech.tuan");

        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var vehicle = await db.Vehicles.FirstAsync();
            var part = await db.Parts.FirstAsync(p => p.OnHandQty >= 5m);
            var techHung = await db.Users.FirstAsync(u => u.Username == "tech.hung");
            var bays = await db.ServiceBays.Where(b => b.Status == BayStatus.Available).Take(2).ToListAsync();
            return new
            {
                vehicle.Id,
                vehicle.LatestOdo,
                PartId = part.Id,
                TechHungId = techHung.Id,
                Bay1Id = bays[0].Id,
                Bay2Id = bays[1].Id
            };
        });

        Guid roId = (await (await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = refs.Id,
            IntakeOdo = refs.LatestOdo + 90,
            FuelLevelPercent = (short)75,
            CustomerSymptoms = "Test luồng thợ + QC Fail + Gán lại cầu nâng",
            IsMeterResetOverride = false
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var draftResp = await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{roId}/quote-draft", new
        {
            DiagnosticSummary = "Sửa gầm + thay lọc",
            OrderDiscountPercent = 0m,
            Items = new object[]
            {
                new
                {
                    LineItemType = "StockPart",
                    DviRiskLevel = "Yellow",
                    IsMandatory = false,
                    IsWarrantyRework = false,
                    PartId = refs.PartId,
                    Quantity = 1m,
                    UnitPrice = 777_000m,
                    DiscountPercent = 0m
                },
                new
                {
                    LineItemType = "Labor",
                    DviRiskLevel = "Red",
                    IsMandatory = true,
                    IsWarrantyRework = false,
                    TechnicianId = refs.TechHungId,
                    ItemCode = "DV-GAM-99",
                    ItemName = "Thay thế & cân chỉnh gầm",
                    DviFindingNote = "Rơ rotuyn đứng",
                    Unit = "Công",
                    Quantity = 1m,
                    UnitPrice = 650_000m,
                    DiscountPercent = 0m,
                    VatRate = 8m
                }
            }
        });
        draftResp.EnsureSuccessStatusCode();
        Guid laborLineId = (await draftResp.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("lineItems").EnumerateArray()
            .Single(l => l.GetProperty("lineItemType").GetString() == "Labor")
            .GetProperty("id").GetGuid();

        (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/send-quote", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/approve-by-advisor", new
        {
            AdvisorNote = "Khách duyệt làm ngay"
        })).EnsureSuccessStatusCode();

        // 1. Technician scoping on /api/v1/repair-orders & /api/v1/repair-orders/{id}
        var tuanDetailResp = await techTuanClient.GetAsync($"/api/v1/repair-orders/{roId}");
        tuanDetailResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var tuanListJson = await (await techTuanClient.GetAsync("/api/v1/repair-orders?pageSize=100")).Content.ReadAsStringAsync();
        tuanListJson.Should().NotContain(roId.ToString());

        var hungDetailResp = await techHungClient.GetAsync($"/api/v1/repair-orders/{roId}");
        hungDetailResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var hungListJson = await (await techHungClient.GetAsync("/api/v1/repair-orders?pageSize=100")).Content.ReadAsStringAsync();
        hungListJson.Should().Contain(roId.ToString());

        // 2. Assign Bay 1 & Issue Parts -> verify PartsReadyForBay SignalR event for tech.hung
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/assign-bay-and-start", new
        {
            ServiceBayId = refs.Bay1Id
        })).EnsureSuccessStatusCode();

        factory.Notifier.Clear();
        (await warehouseClient.PostAsJsonAsync($"/api/v1/inventory/ro/{roId}/issue-parts", new { })).EnsureSuccessStatusCode();

        factory.Notifier.PartsReadyEvents.Should().Contain(e =>
            e.Payload.RepairOrderId == roId &&
            e.TechnicianIds.Contains(refs.TechHungId));

        // 3. Tech.Hung checks /api/v1/workshop/my-tasks -> ZERO monetary fields
        string myTasksJson = await (await techHungClient.GetAsync("/api/v1/workshop/my-tasks")).Content.ReadAsStringAsync();
        myTasksJson.Should().Contain(laborLineId.ToString());
        myTasksJson.Should().Contain("partsToInstall");
        myTasksJson.Should().NotContainEquivalentOf("unitPrice");
        myTasksJson.Should().NotContainEquivalentOf("unitCost");
        myTasksJson.Should().NotContainEquivalentOf("discount");
        myTasksJson.Should().NotContainEquivalentOf("vat");
        myTasksJson.Should().NotContainEquivalentOf("totalAmount");
        myTasksJson.Should().NotContainEquivalentOf("commission");
        myTasksJson.Should().NotContainEquivalentOf("profit");
        myTasksJson.Should().NotContain("777000");
        myTasksJson.Should().NotContain("650000");

        // Another tech cannot start tech.hung's task
        var forbiddenStart = await techTuanClient.PostAsync($"/api/v1/workshop/tasks/{laborLineId}/start", null);
        forbiddenStart.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 4. Tech.Hung starts & completes task -> SignalR TechnicianTaskChanged & KanbanUpdated
        factory.Notifier.Clear();
        var startResp = await techHungClient.PostAsync($"/api/v1/workshop/tasks/{laborLineId}/start", null);
        startResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await startResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("laborTaskStatus").GetString().Should().Be("InProgress");

        var completeResp = await techHungClient.PostAsync($"/api/v1/workshop/tasks/{laborLineId}/complete", null);
        completeResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await completeResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("laborTaskStatus").GetString().Should().Be("Completed");

        factory.Notifier.TechnicianTaskEvents.Count(e => e.LineItemId == laborLineId).Should().Be(2);
        factory.Notifier.KanbanUpdatedEvents.Should().Contain(e => e.RepairOrderId == roId && e.TriggerAction == "TASK_STARTED");
        factory.Notifier.KanbanUpdatedEvents.Should().Contain(e => e.RepairOrderId == roId && e.TriggerAction == "TASK_COMPLETED");

        // 5. Submit QC (releases Bay 1) -> Fail QC WITHOUT ServiceBayId -> Reassign Bay 2 while InProgress!
        (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/submit-qc", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/qc-review", new
        {
            Passed = false,
            QcNote = "Còn rung nhẹ vô lăng khi chạy 60km/h"
        })).EnsureSuccessStatusCode();

        // Reassign Bay 2 while RO is InProgress & ServiceBayId == null
        var reassignResp = await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/assign-bay-and-start", new
        {
            ServiceBayId = refs.Bay2Id
        });
        reassignResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await reassignResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("serviceBayId").GetGuid().Should().Be(refs.Bay2Id);

        // Tech reworks -> submit QC -> Fail QC WITH optional ServiceBayId directly -> Pass QC
        (await techHungClient.PostAsync($"/api/v1/workshop/tasks/{laborLineId}/start", null)).EnsureSuccessStatusCode();
        (await techHungClient.PostAsync($"/api/v1/workshop/tasks/{laborLineId}/complete", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/submit-qc", null)).EnsureSuccessStatusCode();

        var failWithBayResp = await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/qc-review", new
        {
            Passed = false,
            QcNote = "Kiểm tra lại thêm 1 lượt trên cầu nâng 1",
            ServiceBayId = refs.Bay1Id
        });
        failWithBayResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await failWithBayResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("serviceBayId").GetGuid().Should().Be(refs.Bay1Id);

        (await techHungClient.PostAsync($"/api/v1/workshop/tasks/{laborLineId}/start", null)).EnsureSuccessStatusCode();
        (await techHungClient.PostAsync($"/api/v1/workshop/tasks/{laborLineId}/complete", null)).EnsureSuccessStatusCode();
        (await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/submit-qc", null)).EnsureSuccessStatusCode();

        var passResp = await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/qc-review", new
        {
            Passed = true,
            QcNote = "Đạt 100%"
        });
        passResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await passResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString().Should().Be("Completed");
    }
}
