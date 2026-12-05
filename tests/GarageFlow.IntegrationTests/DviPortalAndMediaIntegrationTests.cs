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
public sealed class DviPortalAndMediaIntegrationTests(GarageFlowWebApplicationFactory factory)
{
    private static async Task<(Guid RoId, string RawToken, List<(Guid Id, string Name, bool IsMandatory)> Lines)>
        CreateQuotedRoAsync(
            HttpClient advisorClient,
            Guid vehicleId,
            int odo,
            Guid? partId = null,
            Guid? techId = null,
            bool includeMandatoryRedPart = true)
    {
        var createRoResp = await advisorClient.PostAsJsonAsync("/api/v1/repair-orders", new
        {
            VehicleId = vehicleId,
            IntakeOdo = odo,
            FuelLevelPercent = (short)75,
            CustomerSymptoms = "Test DVI Portal & Media",
            IsMeterResetOverride = false
        });
        createRoResp.EnsureSuccessStatusCode();
        Guid roId = (await createRoResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var items = new List<object>();
        if (partId.HasValue)
        {
            items.Add(new
            {
                LineItemType = "StockPart",
                DviRiskLevel = "Red",
                IsMandatory = includeMandatoryRedPart,
                IsWarrantyRework = false,
                PartId = partId.Value,
                Quantity = 1m,
                DiscountPercent = 0m,
                DviFindingNote = "Hư hỏng nặng cần thay ngay"
            });
        }

        items.Add(new
        {
            LineItemType = "Labor",
            DviRiskLevel = "Yellow",
            IsMandatory = false,
            IsWarrantyRework = false,
            TechnicianId = techId,
            ItemCode = "DV-DVI-01",
            ItemName = "Vệ sinh kim phun & kiểm tra gầm",
            DviFindingNote = "Bẩn nhẹ, nên làm sớm",
            Unit = "Công",
            Quantity = 1m,
            UnitPrice = 350_000m,
            DiscountPercent = 0m,
            VatRate = 8m
        });

        items.Add(new
        {
            LineItemType = "Labor",
            DviRiskLevel = "Green",
            IsMandatory = false,
            IsWarrantyRework = false,
            TechnicianId = techId,
            ItemCode = "DV-DVI-CHK",
            ItemName = "Kiểm tra áp suất lốp & ắc quy",
            DviFindingNote = "Đạt chuẩn an toàn",
            Unit = "Công",
            Quantity = 1m,
            UnitPrice = 0m,
            DiscountPercent = 0m,
            VatRate = 0m
        });

        var draftResp = await advisorClient.PutAsJsonAsync($"/api/v1/repair-orders/{roId}/quote-draft", new
        {
            DiagnosticSummary = "Kết quả khám xe DVI",
            OrderDiscountPercent = 0m,
            Items = items
        });
        draftResp.EnsureSuccessStatusCode();
        var draftJson = await draftResp.Content.ReadFromJsonAsync<JsonElement>();

        var lineInfos = draftJson.GetProperty("lineItems").EnumerateArray()
            .Select(li => (
                Id: li.GetProperty("id").GetGuid(),
                Name: li.GetProperty("itemName").GetString()!,
                IsMandatory: li.GetProperty("isMandatory").GetBoolean()))
            .ToList();

        var sendResp = await advisorClient.PostAsync($"/api/v1/repair-orders/{roId}/send-quote", null);
        sendResp.EnsureSuccessStatusCode();
        string rawToken = (await sendResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rawToken").GetString()!;

        return (roId, rawToken, lineInfos);
    }

    [Fact]
    public async Task MediaPresignAndConfirm_IntakeAndLineItem_ShouldAttachAndReturnPresignedUrls()
    {
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var vehicle = await db.Vehicles.FirstAsync();
            var part = await db.Parts.FirstAsync(p => p.OnHandQty >= 5m);
            return new { vehicle.Id, vehicle.LatestOdo, PartId = part.Id };
        });

        var (roId, rawToken, lines) = await CreateQuotedRoAsync(advisorClient, refs.Id, refs.LatestOdo + 10, refs.PartId);
        Guid lineId = lines.Single(l => l.IsMandatory).Id;

        // 1. Presign & confirm Intake media (FrontLeft)
        var presignIntake = await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/media/presign-upload", new
        {
            Category = "Intake",
            Slot = "FrontLeft",
            FileName = "front-left.jpg",
            ContentType = "image/jpeg",
            FileSizeBytes = 245_000L
        });
        presignIntake.StatusCode.Should().Be(HttpStatusCode.OK);
        var presignIntakeJson = await presignIntake.Content.ReadFromJsonAsync<JsonElement>();
        string intakeKey = presignIntakeJson.GetProperty("objectKey").GetString()!;
        intakeKey.Should().Contain("/intake/frontleft/");
        presignIntakeJson.GetProperty("uploadUrl").GetString().Should().Contain("presigned=put");

        var confirmIntake = await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/media/confirm", new
        {
            Category = "Intake",
            Slot = "FrontLeft",
            ObjectKey = intakeKey,
            ContentType = "image/jpeg",
            FileSizeBytes = 245_000L,
            Caption = "Góc trước trái lúc tiếp nhận"
        });
        confirmIntake.StatusCode.Should().Be(HttpStatusCode.Created);

        // 2. Presign & confirm LineItem evidence media (Image)
        var presignLine = await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/media/presign-upload", new
        {
            Category = "LineItem",
            RoLineItemId = lineId,
            MediaType = "Image",
            FileName = "damage-proof.png",
            ContentType = "image/png",
            FileSizeBytes = 512_000L
        });
        presignLine.StatusCode.Should().Be(HttpStatusCode.OK);
        string lineKey = (await presignLine.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("objectKey").GetString()!;

        var confirmLine = await advisorClient.PostAsJsonAsync($"/api/v1/repair-orders/{roId}/media/confirm", new
        {
            Category = "LineItem",
            RoLineItemId = lineId,
            MediaType = "Image",
            ObjectKey = lineKey,
            ContentType = "image/png",
            FileSizeBytes = 512_000L,
            Caption = "Ảnh chụp lỗi thực tế"
        });
        confirmLine.StatusCode.Should().Be(HttpStatusCode.Created);

        // 3. Verify RO detail returns intakeMedia & line item media URLs
        var detailJson = await (await advisorClient.GetAsync($"/api/v1/repair-orders/{roId}")).Content.ReadFromJsonAsync<JsonElement>();
        detailJson.GetProperty("intakeMedia").GetArrayLength().Should().Be(1);
        detailJson.GetProperty("intakeMedia")[0].GetProperty("url").GetString().Should().Contain("presigned=get");

        var matchedLine = detailJson.GetProperty("lineItems").EnumerateArray().Single(l => l.GetProperty("id").GetGuid() == lineId);
        matchedLine.GetProperty("media").GetArrayLength().Should().Be(1);
        matchedLine.GetProperty("media")[0].GetProperty("url").GetString().Should().Contain("presigned=get");

        // 4. Verify anonymous DVI portal also returns intakeMedia & line evidence URLs
        using var anonClient = factory.CreateClient();
        var dviResp = await anonClient.GetAsync($"/api/v1/dvi-portal/{rawToken}");
        dviResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var dviJson = await dviResp.Content.ReadFromJsonAsync<JsonElement>();
        dviJson.GetProperty("intakeMedia").GetArrayLength().Should().Be(1);
        dviJson.GetProperty("groups").GetProperty("red")[0].GetProperty("media").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task DviPortal_GetMultipleTimes_ShouldRemainBotSafeReadOnlyAndMaskSensitiveData()
    {
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var vehicle = await db.Vehicles.Include(v => v.Customer).FirstAsync();
            var part = await db.Parts.FirstAsync(p => p.OnHandQty >= 5m);
            return new { vehicle.Id, vehicle.LatestOdo, CustomerPhone = vehicle.Customer!.Phone, PartId = part.Id };
        });

        var (roId, rawToken, _) = await CreateQuotedRoAsync(advisorClient, refs.Id, refs.LatestOdo + 20, refs.PartId);

        using var anonClient = factory.CreateClient();

        // Simulate Zalo/Messenger/iMessage crawlers hitting GET 5 times
        string lastJson = string.Empty;
        for (int i = 0; i < 5; i++)
        {
            var resp = await anonClient.GetAsync($"/api/v1/dvi-portal/{rawToken}");
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            lastJson = await resp.Content.ReadAsStringAsync();
        }

        using var doc = JsonDocument.Parse(lastJson);
        var root = doc.RootElement;
        root.GetProperty("canRespond").GetBoolean().Should().BeTrue();
        root.GetProperty("isExpired").GetBoolean().Should().BeFalse();
        root.GetProperty("maskedCustomerPhone").GetString().Should().EndWith("****");
        root.GetProperty("groups").GetProperty("red").GetArrayLength().Should().Be(1);
        root.GetProperty("groups").GetProperty("yellow").GetArrayLength().Should().Be(1);
        root.GetProperty("groups").GetProperty("green").GetArrayLength().Should().Be(1);

        // AI-RULE-06: Must NEVER expose cost, commission, profit, or raw customer phone last-4
        lastJson.Should().NotContainEquivalentOf("estimatedUnitCost");
        lastJson.Should().NotContainEquivalentOf("unitCostSnapshot");
        lastJson.Should().NotContainEquivalentOf("weightedAvgCost");
        lastJson.Should().NotContainEquivalentOf("commission");
        lastJson.Should().NotContainEquivalentOf("netProfit");
        lastJson.Should().NotContain(refs.CustomerPhone);

        await factory.ExecuteDbAsync(async db =>
        {
            var ro = await db.RepairOrders.Include(r => r.QuoteRevisions).AsNoTracking().FirstAsync(r => r.Id == roId);
            ro.Status.Should().Be(RepairOrderStatus.Quoted);
            ro.QuoteRevisions.Single().Status.Should().Be(QuoteRevisionStatus.Sent);
        });
    }

    [Fact]
    public async Task DviPortal_WrongPhoneLast4_And_OmittingMandatoryItem_And_DeclineAll_ShouldEnforceBusinessRules()
    {
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");
        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var vehicle = await db.Vehicles.Include(v => v.Customer).FirstAsync();
            var part = await db.Parts.FirstAsync(p => p.OnHandQty >= 5m);
            string digits = new string(vehicle.Customer!.Phone.Where(char.IsDigit).ToArray());
            string last4 = digits[^4..];
            string wrongLast4 = last4 == "0000" ? "1111" : "0000";
            return new { vehicle.Id, vehicle.LatestOdo, PartId = part.Id, Last4 = last4, WrongLast4 = wrongLast4 };
        });

        var (roId, rawToken, lines) = await CreateQuotedRoAsync(
            advisorClient, refs.Id, refs.LatestOdo + 30, refs.PartId, includeMandatoryRedPart: true);

        using var anonClient = factory.CreateClient();

        // 1. Wrong 4 digits -> 403 Forbidden (DVI_PHONE_VERIFICATION_FAILED)
        var wrongPhoneResp = await anonClient.PostAsJsonAsync($"/api/v1/dvi-portal/{rawToken}/approve", new
        {
            PhoneLast4 = refs.WrongLast4,
            SelectedLineItemIds = lines.Select(l => l.Id).ToList()
        });
        wrongPhoneResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await wrongPhoneResp.Content.ReadAsStringAsync()).Should().Contain(ErrorCodes.DviPhoneVerificationFailed);

        // 2. Omitting IsMandatory line -> 422 UnprocessableEntity (MANDATORY_ITEM_CANNOT_DECLINE)
        var nonMandatoryIds = lines.Where(l => !l.IsMandatory).Select(l => l.Id).ToList();
        var omitMandatoryResp = await anonClient.PostAsJsonAsync($"/api/v1/dvi-portal/{rawToken}/approve", new
        {
            PhoneLast4 = refs.Last4,
            SelectedLineItemIds = nonMandatoryIds
        });
        omitMandatoryResp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await omitMandatoryResp.Content.ReadAsStringAsync()).Should().Contain(ErrorCodes.MandatoryItemCannotDecline);

        // 3. Decline-all with valid phone last 4 (including dashes/spaces) -> Cancelled + AuditLog DVI_DECLINED
        factory.Notifier.Clear();
        var declineResp = await anonClient.PostAsJsonAsync($"/api/v1/dvi-portal/{rawToken}/decline-all", new
        {
            PhoneLast4 = $"{refs.Last4[..2]}-{refs.Last4[2..]}",
            Reason = "Chưa sắp xếp được thời gian để xe lại"
        });
        declineResp.StatusCode.Should().Be(HttpStatusCode.OK);

        await factory.ExecuteDbAsync(async db =>
        {
            var ro = await db.RepairOrders.AsNoTracking().FirstAsync(r => r.Id == roId);
            ro.Status.Should().Be(RepairOrderStatus.Cancelled);
            ro.KanbanStage.Should().Be(KanbanStage.Closed);

            var audit = await db.AuditLogs.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Action == "DVI_DECLINED" && a.EntityId == roId.ToString());
            audit.Should().NotBeNull();
        });

        factory.Notifier.KanbanUpdatedEvents.Should().Contain(e => e.RepairOrderId == roId && e.TriggerAction == "DVI_DECLINED");
    }

    [Fact]
    public async Task DviPortal_DuplicateIdempotencyKey_ShouldReplayWithoutDoubleReservation()
    {
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");

        string uniqueSku = $"PT-IDEM-{Guid.NewGuid():N}"[..18].ToUpperInvariant();
        Guid partId = (await (await warehouseClient.PostAsJsonAsync("/api/v1/inventory/parts", new
        {
            Sku = uniqueSku,
            Name = "Phụ tùng test idempotency",
            Category = "Phanh",
            Unit = "Bộ",
            DefaultSellPrice = 1_200_000m,
            DefaultVatRate = 10m,
            MinStock = 1m,
            DefaultWarrantyMonths = 6,
            DefaultWarrantyKm = 10_000
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var supplier = await db.Suppliers.FirstAsync();
            var vehicle = await db.Vehicles.Include(v => v.Customer).FirstAsync();
            string digits = new string(vehicle.Customer!.Phone.Where(char.IsDigit).ToArray());
            return new { SupplierId = supplier.Id, VehicleId = vehicle.Id, vehicle.LatestOdo, Last4 = digits[^4..] };
        });

        (await warehouseClient.PostAsJsonAsync("/api/v1/inventory/purchase-receipts", new
        {
            SupplierId = refs.SupplierId,
            Items = new[] { new { PartId = partId, Quantity = 3m, ImportUnitCost = 800_000m } }
        })).EnsureSuccessStatusCode();

        var (roId, rawToken, lines) = await CreateQuotedRoAsync(advisorClient, refs.VehicleId, refs.LatestOdo + 40, partId);

        using var anonClient = factory.CreateClient();
        string idemKey = $"idem-{Guid.NewGuid():N}";

        using var req1 = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/dvi-portal/{rawToken}/approve")
        {
            Content = JsonContent.Create(new
            {
                PhoneLast4 = refs.Last4,
                SelectedLineItemIds = lines.Select(l => l.Id).ToList(),
                CustomerFeedback = "Làm giúp anh trong chiều nay"
            })
        };
        req1.Headers.Add("Idempotency-Key", idemKey);
        var resp1 = await anonClient.SendAsync(req1);
        resp1.StatusCode.Should().Be(HttpStatusCode.OK);
        (await resp1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("isIdempotentReplay").GetBoolean().Should().BeFalse();

        // Second call with the SAME Idempotency-Key
        using var req2 = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/dvi-portal/{rawToken}/approve")
        {
            Content = JsonContent.Create(new
            {
                PhoneLast4 = refs.Last4,
                SelectedLineItemIds = lines.Select(l => l.Id).ToList(),
                CustomerFeedback = "Làm giúp anh trong chiều nay"
            })
        };
        req2.Headers.Add("Idempotency-Key", idemKey);
        var resp2 = await anonClient.SendAsync(req2);
        resp2.StatusCode.Should().Be(HttpStatusCode.OK);
        var json2 = await resp2.Content.ReadFromJsonAsync<JsonElement>();
        json2.GetProperty("isIdempotentReplay").GetBoolean().Should().BeTrue();
        json2.GetProperty("repairOrderId").GetGuid().Should().Be(roId);

        await factory.ExecuteDbAsync(async db =>
        {
            var part = await db.Parts.AsNoTracking().FirstAsync(p => p.Id == partId);
            part.OnHandQty.Should().Be(3m);
            part.ReservedQty.Should().Be(1m);
            part.AvailableQty.Should().Be(2m);

            int ledgerCount = await db.StockLedgers.AsNoTracking()
                .CountAsync(l => l.PartId == partId && l.ReferenceId == roId && l.MovementType == StockMovementType.ReserveForRO);
            ledgerCount.Should().Be(1);
        });
    }

    [Fact]
    public async Task DviPortal_TwoCustomersApproveConcurrentlyForLast1Part_ShouldApproveBothWith1ReservedAnd1Shortage()
    {
        var warehouseClient = await factory.CreateAuthenticatedClientAsync("warehouse");
        var advisorClient = await factory.CreateAuthenticatedClientAsync("advisor");

        string uniqueSku = $"PT-DVI-RACE-{Guid.NewGuid():N}"[..20].ToUpperInvariant();
        Guid partId = (await (await warehouseClient.PostAsJsonAsync("/api/v1/inventory/parts", new
        {
            Sku = uniqueSku,
            Name = "Phuộc trước tranh chấp DVI cuối cùng",
            Category = "Hệ thống Treo",
            Unit = "Cái",
            DefaultSellPrice = 3_200_000m,
            DefaultVatRate = 10m,
            MinStock = 1m,
            DefaultWarrantyMonths = 12,
            DefaultWarrantyKm = 20_000
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var refs = await factory.ExecuteDbAsync(async db =>
        {
            var supplier = await db.Suppliers.FirstAsync();
            var vehicles = await db.Vehicles.Include(v => v.Customer).Take(2).ToListAsync();
            return new
            {
                SupplierId = supplier.Id,
                V1Id = vehicles[0].Id,
                V1Odo = vehicles[0].LatestOdo,
                V1Last4 = new string(vehicles[0].Customer!.Phone.Where(char.IsDigit).ToArray())[^4..],
                V2Id = vehicles[1].Id,
                V2Odo = vehicles[1].LatestOdo,
                V2Last4 = new string(vehicles[1].Customer!.Phone.Where(char.IsDigit).ToArray())[^4..]
            };
        });

        // Import exact OnHandQty = 1, ReservedQty = 0
        (await warehouseClient.PostAsJsonAsync("/api/v1/inventory/purchase-receipts", new
        {
            SupplierId = refs.SupplierId,
            Items = new[] { new { PartId = partId, Quantity = 1m, ImportUnitCost = 2_100_000m } }
        })).EnsureSuccessStatusCode();

        var ro1 = await CreateQuotedRoAsync(advisorClient, refs.V1Id, refs.V1Odo + 50, partId);
        var ro2 = await CreateQuotedRoAsync(advisorClient, refs.V2Id, refs.V2Odo + 50, partId);

        factory.Notifier.Clear();

        using var client1 = factory.CreateClient();
        using var client2 = factory.CreateClient();

        using var msg1 = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/dvi-portal/{ro1.RawToken}/approve")
        {
            Content = JsonContent.Create(new
            {
                PhoneLast4 = refs.V1Last4,
                SelectedLineItemIds = ro1.Lines.Select(l => l.Id).ToList()
            })
        };
        msg1.Headers.Add("Idempotency-Key", $"race-1-{Guid.NewGuid():N}");

        using var msg2 = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/dvi-portal/{ro2.RawToken}/approve")
        {
            Content = JsonContent.Create(new
            {
                PhoneLast4 = refs.V2Last4,
                SelectedLineItemIds = ro2.Lines.Select(l => l.Id).ToList()
            })
        };
        msg2.Headers.Add("Idempotency-Key", $"race-2-{Guid.NewGuid():N}");

        // Fire both customer approvals concurrently
        var responses = await Task.WhenAll(client1.SendAsync(msg1), client2.SendAsync(msg2));

        // AI-RULE-11: BOTH must succeed with 200 OK (ZERO 500s, ZERO failed approvals!)
        responses[0].StatusCode.Should().Be(HttpStatusCode.OK);
        responses[1].StatusCode.Should().Be(HttpStatusCode.OK);

        await factory.ExecuteDbAsync(async db =>
        {
            var part = await db.Parts.AsNoTracking().FirstAsync(p => p.Id == partId);
            part.OnHandQty.Should().Be(1m);
            part.ReservedQty.Should().Be(1m);
            part.AvailableQty.Should().Be(0m);

            var orders = await db.RepairOrders.AsNoTracking()
                .Where(r => r.Id == ro1.RoId || r.Id == ro2.RoId)
                .ToListAsync();
            orders.Should().OnlyContain(r => r.Status == RepairOrderStatus.Approved);

            var partLines = await db.RoLineItems.AsNoTracking()
                .Where(li => (li.RepairOrderId == ro1.RoId || li.RepairOrderId == ro2.RoId) && li.PartId == partId)
                .ToListAsync();

            partLines.Count.Should().Be(2);
            partLines.Count(l => l.FulfillmentStatus == FulfillmentStatus.Reserved && l.ReservedQty == 1m).Should().Be(1);
            partLines.Count(l => l.FulfillmentStatus == FulfillmentStatus.Shortage && l.ReservedQty == 0m).Should().Be(1);

            var ledgers = await db.StockLedgers.AsNoTracking()
                .Where(l => l.PartId == partId && l.MovementType == StockMovementType.ReserveForRO)
                .ToListAsync();
            ledgers.Should().ContainSingle();
            ledgers[0].PerformedByUserId.Should().BeNull();

            var audits = await db.AuditLogs.AsNoTracking()
                .Where(a => a.Action == "DVI_APPROVED" && (a.EntityId == ro1.RoId.ToString() || a.EntityId == ro2.RoId.ToString()))
                .ToListAsync();
            audits.Should().HaveCount(2);
        });

        // Verify post-commit SignalR events were emitted
        factory.Notifier.QuoteApprovedEvents.Count(e => e.RepairOrderId == ro1.RoId || e.RepairOrderId == ro2.RoId).Should().Be(2);
        factory.Notifier.PartShortageEvents.Count(e => e.RepairOrderId == ro1.RoId || e.RepairOrderId == ro2.RoId).Should().Be(1);
        factory.Notifier.KanbanUpdatedEvents.Count(e => (e.RepairOrderId == ro1.RoId || e.RepairOrderId == ro2.RoId) && e.TriggerAction == "DVI_APPROVED").Should().Be(2);
    }
}
