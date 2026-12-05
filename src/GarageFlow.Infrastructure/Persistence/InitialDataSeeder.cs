using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Infrastructure.Persistence;

public sealed class InitialDataSeeder(
    GarageFlowDbContext db,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);

        if (await db.Users.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        db.SuppressAudit = true;

        try
        {
            string demoPasswordHash = passwordHasher.Hash("Password123!");

            // 1. 4 tài khoản 1-Click Demo Login + 2 Kỹ thuật viên bổ sung
            var admin = User.Create(
                "admin", demoPasswordHash, "Nguyễn Minh Quân", "0901000001", "admin@garageflow.vn",
                UserRole.Admin, 0m, "Quản lý chung", isDemoAccount: true, createdAt: now);

            var advisor = User.Create(
                "advisor", demoPasswordHash, "Trần Hoàng Nam", "0901000002", "advisor@garageflow.vn",
                UserRole.ServiceAdvisor, 0m, "Cố vấn dịch vụ", isDemoAccount: true, createdAt: now);

            var warehouse = User.Create(
                "warehouse", demoPasswordHash, "Lê Văn Hùng", "0901000003", "warehouse@garageflow.vn",
                UserRole.WarehouseKeeper, 0m, "Quản lý kho phụ tùng", isDemoAccount: true, createdAt: now);

            var techHung = User.Create(
                "tech.hung", demoPasswordHash, "Phạm Quốc Hưng", "0901000004", "tech.hung@garageflow.vn",
                UserRole.Technician, 12m, "Máy - Gầm", isDemoAccount: true, createdAt: now);

            var techTuan = User.Create(
                "tech.tuan", demoPasswordHash, "Đỗ Minh Tuấn", "0901000005", "tech.tuan@garageflow.vn",
                UserRole.Technician, 12m, "Điện - Điều hòa", isDemoAccount: false, createdAt: now);

            var techDung = User.Create(
                "tech.dung", demoPasswordHash, "Nguyễn Tiến Dũng", "0901000006", "tech.dung@garageflow.vn",
                UserRole.Technician, 10m, "Đồng - Sơn", isDemoAccount: false, createdAt: now);

            db.Users.AddRange(admin, advisor, warehouse, techHung, techTuan, techDung);

            // 2. Khách hàng mẫu (Individual, Corporate, Insurance)
            var custAn = Customer.Create(
                "KH-0001", CustomerType.Individual, "Nguyễn Thành An", "0912345678",
                "an.nguyen@gmail.com", "124 Nguyễn Trãi, Thanh Xuân, Hà Nội", null, 0m, 0,
                "Khách quen bảo dưỡng định kỳ Toyota Camry", now);

            var custBinh = Customer.Create(
                "KH-0002", CustomerType.Individual, "Trần Thị Thanh Bình", "0987654321",
                "binh.tran@gmail.com", "45 Lý Thường Kiệt, Hoàn Kiếm, Hà Nội", null, 0m, 0,
                "Mazda CX-5 màu đỏ pha lê", now);

            var custCuong = Customer.Create(
                "KH-0003", CustomerType.Individual, "Lê Mạnh Cường", "0934567890",
                "cuong.le@gmail.com", "88 Võ Văn Tần, Quận 3, TP.HCM", null, 0m, 0,
                null, now);

            var custCorp1 = Customer.Create(
                "KH-0004", CustomerType.Corporate, "Công ty TNHH Vận tải Sao Việt", "0243888999",
                "ketoan@saovietlogistics.vn", "KCN Thăng Long, Đông Anh, Hà Nội", "0108123456",
                50_000_000m, 30, "Đội xe hợp đồng 12 chiếc", now);

            var custCorp2 = Customer.Create(
                "KH-0005", CustomerType.Corporate, "Công ty CP Thương mại Hoàng Gia", "0283999777",
                "fleet@hoanggiacorp.vn", "210 Điện Biên Phủ, Bình Thạnh, TP.HCM", "0314987654",
                30_000_000m, 15, "Thanh toán công nợ cuối tháng", now);

            var custPvi = Customer.Create(
                "KH-0006", CustomerType.Insurance, "Tổng Công ty Bảo hiểm PVI", "1900545458",
                "giamdinh@pvi.com.vn", "Tòa nhà PVI, Phạm Văn Bạch, Cầu Giấy, Hà Nội", "0100151161",
                200_000_000m, 45, "Đối tác bảo lãnh đồng thanh toán sửa chữa thân vỏ", now);

            var custBaoViet = Customer.Create(
                "KH-0007", CustomerType.Insurance, "Tổng Công ty Bảo hiểm Bảo Việt", "1900558899",
                "boiThuong@baoviet.com.vn", "7 Lý Thường Kiệt, Hoàn Kiếm, Hà Nội", "0100111761",
                150_000_000m, 45, "Bảo hiểm vật chất xe cơ giới", now);

            db.Customers.AddRange(custAn, custBinh, custCuong, custCorp1, custCorp2, custPvi, custBaoViet);

            // 3. Xe mẫu chuẩn biển số Việt Nam
            var vCamry = Vehicle.Create(
                custAn.Id, "30K-568.99", "Toyota", "Camry 2.5Q", 48_500,
                "RL4BF4FK0N0123456", 2022, "Đen", "2AR-F123456", now);

            var vCx5 = Vehicle.Create(
                custBinh.Id, "51K-882.15", "Mazda", "CX-5 Premium", 32_100,
                "JM6KF4W73P0234567", 2023, "Đỏ", "PY-234567", now);

            var vSantaFe = Vehicle.Create(
                custCuong.Id, "43A-612.34", "Hyundai", "SantaFe Calligraphy", 61_200,
                "KMHS381EDMU345678", 2021, "Trắng", "G4KN-345678", now);

            var vEverest = Vehicle.Create(
                custCorp1.Id, "29C-774.20", "Ford", "Everest Titanium+", 85_000,
                "MNBAXXMAWBN456789", 2022, "Xám", "YN2Q-456789", now);

            var vVf8 = Vehicle.Create(
                custCorp2.Id, "30H-901.55", "VinFast", "VF 8 Eco", 19_800,
                "RLLV1AEB4PH567890", 2023, "Xanh dương", "VF-567890", now);

            var vMerc = Vehicle.Create(
                custAn.Id, "51H-339.88", "Mercedes-Benz", "C300 AMG", 27_400,
                "W1KWF8DB5MR678901", 2021, "Bạc", "M264-678901", now);

            db.Vehicles.AddRange(vCamry, vCx5, vSantaFe, vEverest, vVf8, vMerc);

            // 4. Cầu nâng (6 cầu nâng)
            var bays = new[]
            {
                ServiceBay.Create("BAY-01", "Cầu nâng 1 - Bảo dưỡng nhanh", BayType.QuickService, 1),
                ServiceBay.Create("BAY-02", "Cầu nâng 2 - Bảo dưỡng nhanh", BayType.QuickService, 2),
                ServiceBay.Create("BAY-03", "Cầu nâng 3 - Sửa chữa Máy - Gầm", BayType.GeneralRepair, 3),
                ServiceBay.Create("BAY-04", "Cầu nâng 4 - Sửa chữa Điện - Điều hòa", BayType.GeneralRepair, 4),
                ServiceBay.Create("BAY-05", "Cầu nâng 5 - Cân chỉnh thước lái 3D", BayType.Alignment, 5),
                ServiceBay.Create("BAY-06", "Buồng sơn sấy tiêu chuẩn", BayType.BodyPaint, 6)
            };
            db.ServiceBays.AddRange(bays);

            // 5. Nhà cung cấp (5 nhà cung cấp)
            var sup1 = Supplier.Create("NCC-01", "Phụ tùng Ô tô Thăng Long", "0243777111", "Nguyễn Văn Long", "0102345678", 30);
            var sup2 = Supplier.Create("NCC-02", "Dầu nhớt Castrol BP Việt Nam", "0283888222", "Phạm Minh Đức", "0301234567", 30);
            var sup3 = Supplier.Create("NCC-03", "Hệ thống Phanh & Gầm Bosch Auto", "0283999333", "Trần Quốc Bảo", "0309876543", 45);
            var sup4 = Supplier.Create("NCC-04", "Ắc quy GS & Điện ô tô Miền Bắc", "0243666444", "Lê Hải Nam", "0108765432", 15);
            var sup5 = Supplier.Create("NCC-05", "Phụ tùng Chính hãng Toyota - Mazda Parts", "0243555555", "Vũ Hồng Quang", "0105556667", 30);
            db.Suppliers.AddRange(sup1, sup2, sup3, sup4, sup5);

            // 6. Danh mục phụ tùng (10 mã phụ tùng kèm bút toán StockLedger hợp lệ AI-RULE-03)
            var partOil = Part.Create("PT-OIL-5W30", "Dầu động cơ Castrol Edge 5W-30 (Can 4L)", "Dầu nhớt", "Can", 1_150_000m, 8m, 5m, 6, 5000, "CAS-5W30-4L", "Kệ A1-01");
            var partOilFilter = Part.Create("PT-FLT-TOY01", "Lọc nhớt động cơ Toyota Camry / Altis", "Lọc & Bảo dưỡng", "Cái", 280_000m, 8m, 10m, 6, 10000, "90915-YZZD2", "Kệ A2-03");
            var partAirFilter = Part.Create("PT-FLT-AIR02", "Lọc gió động cơ Mazda CX-5 SkyActiv", "Lọc & Bảo dưỡng", "Cái", 420_000m, 8m, 5m, 6, 15000, "PE07-13-3A0A", "Kệ A2-05");
            var partBrakeFront = Part.Create("PT-BRK-FR01", "Má phanh trước gốm Bosch Ceramic (Bộ)", "Hệ thống Phanh", "Bộ", 1_850_000m, 10m, 3m, 12, 20000, "0986494612", "Kệ B1-02");
            var partBrakeRear = Part.Create("PT-BRK-RR02", "Má phanh sau Toyota Camry chính hãng", "Hệ thống Phanh", "Bộ", 1_650_000m, 10m, 3m, 12, 20000, "04466-33210", "Kệ B1-04");
            var partSpark = Part.Create("PT-IGN-IRD4", "Bugi Iridium Denso IK20TT", "Hệ thống Đánh lửa", "Cái", 320_000m, 10m, 8m, 12, 40000, "IK20TT", "Kệ C1-01");
            var partBattery = Part.Create("PT-BAT-GS65", "Ắc quy khô GS MF 75D23L 12V-65Ah", "Điện & Ắc quy", "Bình", 2_350_000m, 10m, 3m, 12, 20000, "75D23L", "Kệ D1-01");
            var partWiper = Part.Create("PT-WIP-BSH24", "Cần gạt mưa Bosch AeroTwin 24/18 inch", "Ngoại thất", "Cặp", 680_000m, 8m, 4m, 6, 10000, "3397007297", "Kệ E1-02");
            var partCoolant = Part.Create("PT-CLT-RED4L", "Nước làm mát động cơ Toyota Super Long Life 4L", "Dung dịch", "Can", 540_000m, 8m, 4m, 6, 20000, "08889-80072", "Kệ A1-04");
            var partShock = Part.Create("PT-SUS-SHK01", "Giảm xóc trước phải Hyundai SantaFe", "Hệ thống Treo", "Cái", 3_450_000m, 10m, 2m, 12, 25000, "54661-S1100", "Kệ B3-01");

            var seededParts = new (Part Part, decimal Qty, decimal Cost, Supplier Sup)[]
            {
                (partOil, 20m, 820_000m, sup2),
                (partOilFilter, 25m, 175_000m, sup5),
                (partAirFilter, 12m, 260_000m, sup5),
                (partBrakeFront, 8m, 1_250_000m, sup3),
                (partBrakeRear, 2m, 1_100_000m, sup5),      // Dưới MinStock (2 <= 3)
                (partSpark, 16m, 210_000m, sup1),
                (partBattery, 2m, 1_750_000m, sup4),        // Dưới MinStock (2 <= 3)
                (partWiper, 10m, 430_000m, sup3),
                (partCoolant, 14m, 360_000m, sup2),
                (partShock, 1m, 2_550_000m, sup1)           // AvailableQty = 1 & dưới MinStock
            };

            var receipt = StockPurchaseReceipt.Create(
                "PNK-SEED-0001", sup1.Id, warehouse.Id, now.AddDays(-30), "HD-SEED-001", "Nhập kho khởi tạo hệ thống");

            foreach (var entry in seededParts)
            {
                entry.Part.ReceivePurchase(entry.Qty, entry.Cost);
                db.Parts.Add(entry.Part);

                receipt.AddItem(entry.Part.Id, entry.Qty, entry.Cost);

                db.StockLedgers.Add(StockLedger.Create(
                    entry.Part.Id,
                    StockMovementType.PurchaseIn,
                    StockReferenceType.PurchaseReceipt,
                    receipt.Id,
                    receipt.ReceiptNumber,
                    null,
                    entry.Qty,
                    0m,
                    entry.Part.OnHandQty,
                    entry.Part.ReservedQty,
                    entry.Cost,
                    warehouse.Id,
                    "Nhập tồn kho ban đầu",
                    now.AddDays(-30)));
            }
            db.StockPurchaseReceipts.Add(receipt);

            // 7. Lịch sử sửa chữa mẫu cho xe 30K-568.99 để kiểm chứng GET /api/v1/vehicles/lookup?plate=30k56899
            var pastReceivedAt = now.AddDays(-45);
            var pastCompletedAt = pastReceivedAt.AddHours(6);
            var pastPaidAt = pastReceivedAt.AddHours(7);

            var pastRo = RepairOrder.SeedHistoricalPaid(
                "RO-202610-0001",
                vCamry.Id,
                custAn.Id,
                advisor.Id,
                advisor.Id,
                45_000,
                "Bảo dưỡng định kỳ mốc 45.000 km, kiểm tra phanh trước",
                3_000_000m,
                277_000m,
                3_277_000m,
                pastReceivedAt,
                pastCompletedAt,
                pastPaidAt);

            var pastQuote = RoQuoteRevision.Create(
                pastRo.Id, 1, false, QuoteRevisionStatus.Approved,
                pastReceivedAt.AddMinutes(30), pastReceivedAt.AddDays(7), pastReceivedAt.AddHours(1));
            pastRo.AddQuoteRevision(pastQuote);

            var warrantyExpires = DateOnly.FromDateTime(now.AddMonths(10).UtcDateTime);
            var pastBrakeLine = RoLineItem.SeedHistoricalApprovedPart(
                pastRo.Id,
                pastQuote.Id,
                partBrakeFront.Id,
                partBrakeFront.Sku,
                partBrakeFront.Name,
                partBrakeFront.Unit,
                1m,
                1_250_000m,
                1_850_000m,
                10m,
                12,
                20_000,
                warrantyExpires,
                pastCompletedAt);

            var pastOilLine = RoLineItem.SeedHistoricalApprovedPart(
                pastRo.Id,
                pastQuote.Id,
                partOil.Id,
                partOil.Sku,
                partOil.Name,
                partOil.Unit,
                1m,
                820_000m,
                1_150_000m,
                8m,
                6,
                5_000,
                DateOnly.FromDateTime(now.AddMonths(4).UtcDateTime),
                pastCompletedAt);

            pastRo.AddLineItem(pastBrakeLine);
            pastRo.AddLineItem(pastOilLine);
            db.RepairOrders.Add(pastRo);

            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(
                vCamry.Id,
                pastRo.Id,
                45_000,
                advisor.Id,
                false,
                pastReceivedAt));

            vCamry.UpdateMaintenanceSchedule(
                pastPaidAt,
                DateOnly.FromDateTime(pastPaidAt.AddDays(180).UtcDateTime),
                50_000);

            await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            db.SuppressAudit = false;
        }
    }
}
