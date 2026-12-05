using System.Text.Json;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GarageFlow.Infrastructure.Persistence;

public sealed class InitialDataSeeder(
    GarageFlowDbContext db,
    IPasswordHasher passwordHasher,
    IObjectStorageService objectStorage,
    TimeProvider timeProvider,
    ILogger<InitialDataSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);

        if (await db.Users.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var sampleImages = SamplePngGenerator.CreateAllSampleImages();
        db.SuppressAudit = true;

        try
        {
            string demoPasswordHash = passwordHasher.Hash("Password123!");

            // =========================================================================
            // 1. 4 Tài khoản 1-Click Demo Login + 2 Kỹ thuật viên phụ (6 Users)
            // =========================================================================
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

            var techMinh = User.Create(
                "tech.minh", demoPasswordHash, "Vũ Đức Minh", "0901000006", "tech.minh@garageflow.vn",
                UserRole.Technician, 10m, "Đồng - Sơn", isDemoAccount: false, createdAt: now);

            db.Users.AddRange(admin, advisor, warehouse, techHung, techTuan, techMinh);

            // =========================================================================
            // 2. 15 Khách hàng (10 Individual, 3 Corporate, 2 Insurance)
            // =========================================================================
            var custAn = Customer.Create("KH-0001", CustomerType.Individual, "Nguyễn Thành An", "0912345678",
                "an.nguyen@gmail.com", "124 Nguyễn Trãi, Thanh Xuân, Hà Nội", null, 0m, 0,
                "Khách quen bảo dưỡng định kỳ Toyota Camry & Mercedes C300", now);

            var custBinh = Customer.Create("KH-0002", CustomerType.Individual, "Trần Thị Thanh Bình", "0987654321",
                "binh.tran@gmail.com", "45 Lý Thường Kiệt, Hoàn Kiếm, Hà Nội", null, 0m, 0,
                "Sở hữu Mazda CX-5 & Hyundai Tucson", now);

            var custCuong = Customer.Create("KH-0003", CustomerType.Individual, "Lê Mạnh Cường", "0934567890",
                "cuong.le@gmail.com", "88 Võ Văn Tần, Quận 3, TP.HCM", null, 0m, 0,
                "Hyundai SantaFe chạy gia đình", now);

            var custHuong = Customer.Create("KH-0004", CustomerType.Individual, "Phạm Thu Hương", "0913456712",
                "huong.pham@gmail.com", "19 Trần Duy Hưng, Cầu Giấy, Hà Nội", null, 0m, 0, null, now);

            var custViet = Customer.Create("KH-0005", CustomerType.Individual, "Hoàng Quốc Việt", "0978123456",
                "viet.hoang@gmail.com", "256 Nguyễn Văn Linh, Hải Châu, Đà Nẵng", null, 0m, 0,
                "Khách hàng VinFast VF 8 có tham gia bảo hiểm thân vỏ PVI", now);

            var custLan = Customer.Create("KH-0006", CustomerType.Individual, "Đặng Ngọc Lan", "0904223344",
                "lan.dang@gmail.com", "72 Lê Lợi, Quận 1, TP.HCM", null, 0m, 0, null, now);

            var custHai = Customer.Create("KH-0007", CustomerType.Individual, "Bùi Minh Hải", "0966778899",
                "hai.bui@gmail.com", "15 Láng Hạ, Ba Đình, Hà Nội", null, 0m, 0, null, now);

            var custMaiAnh = Customer.Create("KH-0008", CustomerType.Individual, "Ngô Thị Mai Anh", "0918556677",
                "maianh.ngo@gmail.com", "102 Nguyễn Thị Minh Khai, Quận 3, TP.HCM", null, 0m, 0, null, now);

            var custKhai = Customer.Create("KH-0009", CustomerType.Individual, "Vũ Quang Khải", "0945112233",
                "khai.vu@gmail.com", "34 Lạch Tray, Ngô Quyền, Hải Phòng", null, 0m, 0, null, now);

            var custPhong = Customer.Create("KH-0010", CustomerType.Individual, "Trịnh Đình Phong", "0983998877",
                "phong.trinh@gmail.com", "68 Hoàng Quốc Việt, Cầu Giấy, Hà Nội", null, 0m, 0, null, now);

            var custCorpSaoViet = Customer.Create("KH-0011", CustomerType.Corporate, "Công ty TNHH Vận tải Sao Việt", "0243888999",
                "ketoan@saovietlogistics.vn", "KCN Thăng Long, Đông Anh, Hà Nội", "0108123456",
                80_000_000m, 30, "Đội xe hợp đồng 12 chiếc, đối soát công nợ hàng tháng", now);

            var custCorpHoangGia = Customer.Create("KH-0012", CustomerType.Corporate, "Công ty CP Thương mại Hoàng Gia", "0283999777",
                "fleet@hoanggiacorp.vn", "210 Điện Biên Phủ, Bình Thạnh, TP.HCM", "0314987654",
                50_000_000m, 15, "Thanh toán công nợ sau 15 ngày", now);

            var custCorpDongA = Customer.Create("KH-0013", CustomerType.Corporate, "Công ty TNHH Logistics Đông Á", "0243777888",
                "ops@dongalogistics.vn", "KCN Quang Minh, Mê Linh, Hà Nội", "0106543219",
                100_000_000m, 30, "Đội xe thương mại 16 chỗ & xe bán tải", now);

            var custPvi = Customer.Create("KH-0014", CustomerType.Insurance, "Tổng Công ty Bảo hiểm PVI", "1900545458",
                "giamdinh@pvi.com.vn", "Tòa nhà PVI, Phạm Văn Bạch, Cầu Giấy, Hà Nội", "0100151161",
                250_000_000m, 45, "Đối tác bảo lãnh đồng thanh toán sửa chữa xe cơ giới", now);

            var custBaoViet = Customer.Create("KH-0015", CustomerType.Insurance, "Tổng Công ty Bảo hiểm Bảo Việt", "1900558899",
                "boithuong@baoviet.com.vn", "7 Lý Thường Kiệt, Hoàn Kiếm, Hà Nội", "0100111761",
                200_000_000m, 45, "Bảo hiểm vật chất xe cơ giới toàn quốc", now);

            db.Customers.AddRange(
                custAn, custBinh, custCuong, custHuong, custViet,
                custLan, custHai, custMaiAnh, custKhai, custPhong,
                custCorpSaoViet, custCorpHoangGia, custCorpDongA,
                custPvi, custBaoViet);

            // =========================================================================
            // 3. 18 Xe ô tô biển số Việt Nam
            // =========================================================================
            var vCamry = Vehicle.Create(custAn.Id, "30K-568.99", "Toyota", "Camry 2.5Q", 45_000,
                "RL4BF4FK0N0123456", 2022, "Đen", "2AR-F123456", now);
            var vCx5 = Vehicle.Create(custBinh.Id, "51K-882.15", "Mazda", "CX-5 Premium", 32_100,
                "JM6KF4W73P0234567", 2023, "Đỏ pha lê", "PY-234567", now);
            var vSantaFe = Vehicle.Create(custCuong.Id, "43A-612.34", "Hyundai", "SantaFe Calligraphy", 61_200,
                "KMHS381EDMU345678", 2021, "Trắng", "G4KN-345678", now);
            var vCrv = Vehicle.Create(custHuong.Id, "30G-445.18", "Honda", "CR-V L Sensing", 38_400,
                "MRHRW1850NP456789", 2022, "Titan", "L15BE-456789", now);
            var vMerc = Vehicle.Create(custAn.Id, "51H-339.88", "Mercedes-Benz", "C300 AMG", 27_400,
                "W1KWF8DB5MR678901", 2021, "Bạc", "M264-678901", now);
            var vVf8 = Vehicle.Create(custViet.Id, "30H-901.55", "VinFast", "VF 8 Plus", 19_800,
                "RLLV1AEB4PH567890", 2023, "Xanh dương", "VF8-567890", now);
            var vEverest = Vehicle.Create(custCorpSaoViet.Id, "29C-774.20", "Ford", "Everest Titanium+", 85_000,
                "MNBAXXMAWBN456789", 2022, "Xám", "YN2Q-456789", now);
            var vSorento = Vehicle.Create(custLan.Id, "30E-719.22", "Kia", "Sorento Signature", 44_200,
                "KNAPH81BDM5789012", 2021, "Xanh rêu", "D4HE-789012", now);
            var vFortuner = Vehicle.Create(custHai.Id, "51G-604.77", "Toyota", "Fortuner Legender", 72_600,
                "MHFBA3FS8N0890123", 2022, "Trắng ngọc trai", "1GD-890123", now);
            var vMazda3 = Vehicle.Create(custMaiAnh.Id, "30K-215.60", "Mazda", "Mazda3 1.5 Luxury", 21_500,
                "JM6BP2S72N0901234", 2022, "Trắng", "P5-901234", now);
            var vCity = Vehicle.Create(custKhai.Id, "15A-834.19", "Honda", "City RS", 35_900,
                "MRHGN2640MP012345", 2021, "Đỏ", "L15Z1-012345", now);
            var vXpander = Vehicle.Create(custPhong.Id, "29A-958.41", "Mitsubishi", "Xpander Cross", 29_300,
                "MK2LRNC1WNJ123456", 2022, "Cam đen", "4A91-123456", now);
            var vTucson = Vehicle.Create(custBinh.Id, "30F-512.08", "Hyundai", "Tucson 2.0 Diesel", 41_000,
                "KMHJ3815BMU234567", 2021, "Đen", "D4HA-234567", now);
            var vInnova = Vehicle.Create(custCorpSaoViet.Id, "51F-229.66", "Toyota", "Innova Cross HEV", 53_400,
                "MHFAB8GS5P0345678", 2023, "Bạc", "M20A-345678", now);
            var vRanger = Vehicle.Create(custCorpHoangGia.Id, "29D-318.90", "Ford", "Ranger Wildtrak", 67_800,
                "MNBFXXMWBFN456789", 2022, "Cam", "YN2Q-556789", now);
            var vVf9 = Vehicle.Create(custCorpHoangGia.Id, "30H-640.12", "VinFast", "VF 9 Eco", 14_200,
                "RLLV2CEB8PH678901", 2024, "Đen", "VF9-678901", now);
            var vSolati = Vehicle.Create(custCorpDongA.Id, "29H-809.45", "Hyundai", "Solati 16 chỗ", 112_500,
                "KMJMA17APMU789012", 2021, "Trắng", "D4CB-789012", now);
            var vTransit = Vehicle.Create(custCorpDongA.Id, "51D-447.30", "Ford", "Transit Luxury", 94_000,
                "WF0EXXTTGEN890123", 2022, "Bạc", "CVFF-890123", now);

            db.Vehicles.AddRange(
                vCamry, vCx5, vSantaFe, vCrv, vMerc, vVf8,
                vEverest, vSorento, vFortuner, vMazda3, vCity, vXpander,
                vTucson, vInnova, vRanger, vVf9, vSolati, vTransit);

            // =========================================================================
            // 4. 6 Cầu nâng (Chỉ giữ BAY-03 và BAY-04 Occupied cho 2 RO InProgress;
            //    4 cầu nâng còn lại Available để test & điều phối không thiếu cầu)
            // =========================================================================
            var bay1 = ServiceBay.Create("BAY-01", "Cầu nâng 1 - Bảo dưỡng nhanh", BayType.QuickService, 1);
            var bay2 = ServiceBay.Create("BAY-02", "Cầu nâng 2 - Bảo dưỡng nhanh", BayType.QuickService, 2);
            var bay3 = ServiceBay.Create("BAY-03", "Cầu nâng 3 - Sửa chữa Máy - Gầm", BayType.GeneralRepair, 3);
            var bay4 = ServiceBay.Create("BAY-04", "Cầu nâng 4 - Sửa chữa Điện - Điều hòa", BayType.GeneralRepair, 4);
            var bay5 = ServiceBay.Create("BAY-05", "Cầu nâng 5 - Cân chỉnh thước lái 3D", BayType.Alignment, 5);
            var bay6 = ServiceBay.Create("BAY-06", "Buồng sơn sấy tiêu chuẩn", BayType.BodyPaint, 6);
            db.ServiceBays.AddRange(bay1, bay2, bay3, bay4, bay5, bay6);

            // =========================================================================
            // 5. 5 Nhà cung cấp phụ tùng
            // =========================================================================
            var sup1 = Supplier.Create("NCC-01", "Phụ tùng Ô tô Thăng Long", "0243777111", "Nguyễn Văn Long", "0102345678", 30);
            var sup2 = Supplier.Create("NCC-02", "Dầu nhớt Castrol BP Việt Nam", "0283888222", "Phạm Minh Đức", "0301234567", 30);
            var sup3 = Supplier.Create("NCC-03", "Hệ thống Phanh & Gầm Bosch Auto", "0283999333", "Trần Quốc Bảo", "0309876543", 45);
            var sup4 = Supplier.Create("NCC-04", "Ắc quy GS & Điện ô tô Miền Bắc", "0243666444", "Lê Hải Nam", "0108765432", 15);
            var sup5 = Supplier.Create("NCC-05", "Phụ tùng Chính hãng Toyota - Mazda Parts", "0243555555", "Vũ Hồng Quang", "0105556667", 30);
            var suppliers = new[] { sup1, sup2, sup3, sup4, sup5 };
            db.Suppliers.AddRange(suppliers);

            // =========================================================================
            // 6. 50 Mã phụ tùng + Phiếu nhập kho + StockLedger + AccountsPayable
            // =========================================================================
            var specs = DemoCatalogSeedData.GetFiftyParts();
            var partsBySku = new Dictionary<string, Part>(specs.Count, StringComparer.OrdinalIgnoreCase);

            // Lô nhập trước 200 ngày cho các mã dùng bởi RO-DEMO-0012 (Paid -185 ngày)
            var preImportSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "PT-OIL-5W30", "PT-FLT-HYU01", "PT-CLT-RED4L"
            };
            const decimal preImportQty = 3m;

            var preReceiptTime = now.AddDays(-200);
            var preReceipt = StockPurchaseReceipt.Create(
                "PNK-SEED-0000", sup2.Id, warehouse.Id, preReceiptTime,
                "HD-NCC02-180D", "Nhập kho lô nền phục vụ bảo dưỡng 6 tháng trước");

            var mainReceipts = new StockPurchaseReceipt[suppliers.Length];
            for (int i = 0; i < suppliers.Length; i++)
            {
                var rTime = now.AddDays(-25 + i);
                mainReceipts[i] = StockPurchaseReceipt.Create(
                    $"PNK-SEED-000{i + 1}", suppliers[i].Id, warehouse.Id, rTime,
                    $"HD-NCC0{i + 1}-2026", $"Nhập kho định kỳ từ {suppliers[i].Name}");
            }

            foreach (var spec in specs)
            {
                var part = DemoCatalogSeedData.CreatePartFromSpec(spec);
                partsBySku[spec.Sku] = part;
                db.Parts.Add(part);

                decimal remainingImportQty = spec.InitialQty;

                if (preImportSkus.Contains(spec.Sku))
                {
                    part.ReceivePurchase(preImportQty, spec.ImportCost);
                    preReceipt.AddItem(part.Id, preImportQty, spec.ImportCost);
                    db.StockLedgers.Add(StockLedger.Create(
                        part.Id, StockMovementType.PurchaseIn, StockReferenceType.PurchaseReceipt,
                        preReceipt.Id, preReceipt.ReceiptNumber, null,
                        preImportQty, 0m, part.OnHandQty, part.ReservedQty, spec.ImportCost, warehouse.Id,
                        "Nhập kho lô nền (-200 ngày)", preReceiptTime));
                    remainingImportQty -= preImportQty;
                }

                if (remainingImportQty > 0m)
                {
                    var receipt = mainReceipts[spec.SupplierIndex];
                    part.ReceivePurchase(remainingImportQty, spec.ImportCost);
                    receipt.AddItem(part.Id, remainingImportQty, spec.ImportCost);
                    db.StockLedgers.Add(StockLedger.Create(
                        part.Id, StockMovementType.PurchaseIn, StockReferenceType.PurchaseReceipt,
                        receipt.Id, receipt.ReceiptNumber, null,
                        remainingImportQty, 0m, part.OnHandQty, part.ReservedQty, spec.ImportCost, warehouse.Id,
                        $"Nhập kho từ {suppliers[spec.SupplierIndex].Name}", receipt.ReceivedAt));
                }
            }

            db.StockPurchaseReceipts.Add(preReceipt);
            db.StockPurchaseReceipts.AddRange(mainReceipts);

            // Công nợ Phải trả (AP) cho từng phiếu nhập kho
            var apPre = CreateReceiptAp("AP-SEED-0000", sup2, preReceipt);
            var settleApPre = DebtSettlement.Create(
                SettlementType.AP_Payment, null, apPre.Id, apPre.OriginalAmount, PaymentMethod.BankTransfer,
                admin.Id, preReceiptTime.AddDays(15), "UNC-AP-0000", "Thanh toán đủ lô nhập nền");
            apPre.RecordPayment(apPre.OriginalAmount);
            sup2.ReducePayable(apPre.OriginalAmount);
            db.AccountsPayables.Add(apPre);
            db.DebtSettlements.Add(settleApPre);

            for (int i = 0; i < mainReceipts.Length; i++)
            {
                var r = mainReceipts[i];
                if (r.TotalAmount <= 0m) continue;

                var sup = suppliers[i];
                var ap = CreateReceiptAp($"AP-SEED-000{i + 1}", sup, r);
                db.AccountsPayables.Add(ap);

                if (i == 0)
                {
                    decimal half = Math.Round(ap.OriginalAmount * 0.5m, 0, MidpointRounding.AwayFromZero);
                    ap.RecordPayment(half);
                    sup.ReducePayable(half);
                    db.DebtSettlements.Add(DebtSettlement.Create(
                        SettlementType.AP_Payment, null, ap.Id, half, PaymentMethod.BankTransfer,
                        admin.Id, r.ReceivedAt.AddDays(10), "UNC-AP-0001", "Thanh toán đợt 1 (50%)"));
                }
                else if (i == 1)
                {
                    ap.RecordPayment(ap.OriginalAmount);
                    sup.ReducePayable(ap.OriginalAmount);
                    db.DebtSettlements.Add(DebtSettlement.Create(
                        SettlementType.AP_Payment, null, ap.Id, ap.OriginalAmount, PaymentMethod.BankTransfer,
                        admin.Id, r.ReceivedAt.AddDays(12), "UNC-AP-0002", "Thanh toán đủ cho Castrol BP"));
                }
                // NCC-04 (i == 3, term 15 ngày, ReceivedAt = -22 ngày => DueDate = -7 ngày) giữ nguyên Unpaid để test Overdue AP trên Dashboard!
            }

            // =========================================================================
            // 7. 12 Lệnh sửa chữa (RO) rải đều đủ các trạng thái
            // =========================================================================
            Part P(string sku) => partsBySku[sku];

            // --- (A) 2 RO ở trạng thái Received (chờ lên báo giá) ---
            var ro1 = RepairOrder.CreateReceived(
                "RO-DEMO-0001", vMazda3.Id, custMaiAnh.Id, advisor.Id,
                vMazda3.LatestOdo, 75, "Bảo dưỡng mốc 2 vạn km, kiểm tra điều hòa có mùi nhẹ",
                now.AddHours(-6), "Cản trước xước dăm nhẹ bên phải", "Để lại 1 bộ camera hành trình");
            AddIntakeCornerSet(ro1, advisor.Id, now.AddHours(-6), sampleImages, includeOdo: true);

            var ro2 = RepairOrder.CreateReceived(
                "RO-DEMO-0002", vCity.Id, custKhai.Id, advisor.Id,
                vCity.LatestOdo, 50, "Xe rung nhẹ khi nổ máy buổi sáng, kiểm tra ắc quy & gạt mưa",
                now.AddHours(-4), "Thân vỏ nguyên vẹn", null);
            AddIntakeCornerSet(ro2, advisor.Id, now.AddHours(-4), sampleImages, includeOdo: false);

            db.RepairOrders.AddRange(ro1, ro2);
            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(vMazda3.Id, ro1.Id, ro1.IntakeOdo, advisor.Id, false, ro1.ReceivedAt));
            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(vCity.Id, ro2.Id, ro2.IntakeOdo, advisor.Id, false, ro2.ReceivedAt));

            // --- (B) 2 RO ở trạng thái Quoted (kèm DemoRawToken để mở thử 1 chạm) ---
            const string ro3Token = "demo-quote-cx5-51k88215-v1";
            var ro3Time = now.AddHours(-3);
            var ro3 = RepairOrder.CreateReceived(
                "RO-DEMO-0003", vCx5.Id, custBinh.Id, advisor.Id,
                vCx5.LatestOdo, 75, "Phanh trước kêu rít khi rà phanh, điều hòa kém mát khi kẹt xe",
                ro3Time, "Vành trước trái xước nhẹ 3cm", "Có ghế trẻ em hàng sau");
            AddIntakeCornerSet(ro3, advisor.Id, ro3Time, sampleImages, includeOdo: true);

            ro3.SaveQuoteDraft(
                "Phanh trước mòn sát giới hạn an toàn (còn 2mm), lọc gió bẩn, cần gạt mưa chai cứng.",
                0m,
                revId =>
                [
                    CreateStockLine(ro3.Id, revId, P("PT-BRK-FR01"), 1m, 0m, DviRiskLevel.Red, true,
                        "Má phanh trước mòn trơ còn 2mm, nguy hiểm khi phanh gấp", ro3Time,
                        CreateLineImage("seed/dvi/brake-pad-red.png", "Ảnh chụp má phanh mòn sát giới hạn", ro3Time)),
                    RoLineItem.CreateLabor(ro3.Id, revId, techHung.Id, "DV-PHANH-01",
                        "Công thay má phanh trước & vệ sinh ắc phanh", "Công", 1m, 450_000m, 0m, 8m,
                        techHung.DefaultCommissionPercent, DviRiskLevel.Red, true, false,
                        "Vệ sinh đĩa phanh và tra mỡ chịu nhiệt", ro3Time),
                    CreateStockLine(ro3.Id, revId, P("PT-FLT-AIR02"), 1m, 0m, DviRiskLevel.Yellow, false,
                        "Lọc gió bám nhiều bụi mịn làm hao xăng", ro3Time,
                        CreateLineImage("seed/dvi/filter-dirty-yellow.png", "Lọc gió bám bụi cần thay sớm", ro3Time)),
                    CreateStockLine(ro3.Id, revId, P("PT-WIP-BSH24"), 1m, 0m, DviRiskLevel.Yellow, false,
                        "Cao su gạt mưa rách mép, gạt bị vệt nước", ro3Time),
                    RoLineItem.CreateLabor(ro3.Id, revId, techTuan.Id, "DV-KT-FREE",
                        "Kiểm tra miễn phí áp suất lốp, nước làm mát & bình ắc quy", "Công", 1m, 0m, 0m, 0m,
                        0m, DviRiskLevel.Green, false, false,
                        "Tất cả thông số điện & lốp đều đạt chuẩn an toàn", ro3Time)
                ],
                ro3Time.AddMinutes(20));

            ro3.SendInitialQuote(
                UserRole.ServiceAdvisor,
                MagicLinkTokenGenerator.ComputeSha256Hex(ro3Token),
                ro3Time.AddMinutes(30),
                demoRawToken: ro3Token);

            const string ro4Token = "demo-quote-santafe-43a61234-v1";
            var ro4Time = now.AddHours(-2);
            var ro4 = RepairOrder.CreateReceived(
                "RO-DEMO-0004", vSantaFe.Id, custCuong.Id, advisor.Id,
                vSantaFe.LatestOdo, 50, "Đi qua gờ giảm tốc nghe tiếng cộc bên phụ trước, xe đến kỳ thay nhớt",
                ro4Time, "Gầm trước có vết dầu ẩm quanh giảm xóc phải", null);
            AddIntakeCornerSet(ro4, advisor.Id, ro4Time, sampleImages, includeOdo: false);

            ro4.SaveQuoteDraft(
                "Giảm xóc trước phải bị chảy dầu nặng (tồn kho chỉ còn đúng 1 chiếc), kèm bảo dưỡng thay nhớt định kỳ.",
                0m,
                revId =>
                [
                    CreateStockLine(ro4.Id, revId, P("PT-SUS-SHK01"), 1m, 0m, DviRiskLevel.Red, true,
                        "Ty giảm xóc trước phải xì dầu, mất độ đàn hồi khi vào cua", ro4Time,
                        CreateLineImage("seed/dvi/shock-leak-red.png", "Giảm xóc trước phải chảy dầu", ro4Time)),
                    RoLineItem.CreateLabor(ro4.Id, revId, techHung.Id, "DV-GAM-02",
                        "Công thay giảm xóc trước & cân chỉnh chụm", "Công", 1m, 650_000m, 0m, 8m,
                        techHung.DefaultCommissionPercent, DviRiskLevel.Red, true, false,
                        "Kiểm tra rotuyn cân bằng đi kèm", ro4Time),
                    CreateStockLine(ro4.Id, revId, P("PT-OIL-5W30"), 1m, 0m, DviRiskLevel.Yellow, false,
                        "Dầu máy đã chạy 5.200km, khuyến nghị thay mới", ro4Time),
                    RoLineItem.CreateLabor(ro4.Id, revId, techTuan.Id, "DV-KT-FREE2",
                        "Kiểm tra miễn phí hệ thống chiếu sáng & phanh tay điện tử", "Công", 1m, 0m, 0m, 0m,
                        0m, DviRiskLevel.Green, false, false,
                        "Hệ thống đèn và phanh tay hoạt động ổn định", ro4Time)
                ],
                ro4Time.AddMinutes(15));

            ro4.SendInitialQuote(
                UserRole.ServiceAdvisor,
                MagicLinkTokenGenerator.ComputeSha256Hex(ro4Token),
                ro4Time.AddMinutes(25),
                demoRawToken: ro4Token);

            db.RepairOrders.AddRange(ro3, ro4);
            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(vCx5.Id, ro3.Id, ro3.IntakeOdo, advisor.Id, false, ro3.ReceivedAt));
            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(vSantaFe.Id, ro4.Id, ro4.IntakeOdo, advisor.Id, false, ro4.ReceivedAt));

            // --- (C) 2 RO ở trạng thái Approved (Kanban: WaitingParts, có cả StockPart Reserved & BuyInPart OrderedBuyIn) ---
            var ro5Time = now.AddHours(-5);
            var ro5 = RepairOrder.CreateReceived(
                "RO-DEMO-0005", vCrv.Id, custHuong.Id, advisor.Id,
                vCrv.LatestOdo, 75, "Bảo dưỡng cấp 40.000km, thay cao su chân máy phải đặt hãng",
                ro5Time, "Ngoại thất sạch đẹp", null);
            ro5.SaveQuoteDraft(
                "Cần thay dầu hộp số CVT, lọc gió điều hòa và cao su chân máy thủy lực (đặt mua ngoài chính hãng).",
                0m,
                revId =>
                [
                    CreateStockLine(ro5.Id, revId, P("PT-OIL-CVTF"), 1m, 0m, DviRiskLevel.Yellow, false,
                        "Đến mốc thay dầu hộp số vô cấp 40.000km", ro5Time),
                    CreateStockLine(ro5.Id, revId, P("PT-FLT-CAB01"), 1m, 0m, DviRiskLevel.Yellow, false,
                        "Lọc gió điều hòa bẩn", ro5Time),
                    RoLineItem.CreateBuyInPart(ro5.Id, revId, sup5.Id, "BUY-CRV-ENGMNT",
                        "Chân máy thủy lực bên phải Honda CR-V chính hãng", "Cái", 1m, 1_950_000m, 2_850_000m,
                        0m, 10m, DviRiskLevel.Red, true, 12, 20000,
                        "Cao su chân máy xẹp, gây rung vô lăng tại vòng tua thấp", ro5Time),
                    RoLineItem.CreateLabor(ro5.Id, revId, techHung.Id, "DV-CRV-01",
                        "Công thay dầu hộp số CVT & thay chân máy thủy lực", "Công", 1m, 750_000m, 0m, 8m,
                        techHung.DefaultCommissionPercent, DviRiskLevel.Red, true, false, null, ro5Time)
                ],
                ro5Time.AddMinutes(15));
            var ro5Rev = ro5.SendInitialQuote(UserRole.ServiceAdvisor, MagicLinkTokenGenerator.Generate().TokenHash, ro5Time.AddMinutes(20));
            ApproveAllWithStockReserve(ro5, ro5Rev, partsBySku, advisor.Id, "6712", ro5Time.AddMinutes(40), "Khách đã duyệt qua DVI Portal");

            var ro6Time = now.AddHours(-4.5);
            var ro6 = RepairOrder.CreateReceived(
                "RO-DEMO-0006", vEverest.Id, custCorpSaoViet.Id, advisor.Id,
                vEverest.LatestOdo, 50, "Xe đề yếu buổi sáng, cần thay lọc dầu diesel và cảm biến áp suất nạp",
                ro6Time, "Xe đội vận tải Sao Việt", null);
            ro6.SaveQuoteDraft(
                "Ắc quy yếu dòng khởi động CCA, lọc nhiên liệu bẩn và cảm biến MAP báo lỗi P0106.",
                0m,
                revId =>
                [
                    CreateStockLine(ro6.Id, revId, P("PT-BAT-GS65"), 1m, 0m, DviRiskLevel.Red, true,
                        "Ắc quy sụt áp còn 10.8V khi đề", ro6Time),
                    CreateStockLine(ro6.Id, revId, P("PT-FLT-DSL01"), 1m, 0m, DviRiskLevel.Yellow, false,
                        "Lọc dầu diesel có cặn nước", ro6Time),
                    RoLineItem.CreateBuyInPart(ro6.Id, revId, sup3.Id, "BUY-FRD-MAP01",
                        "Cảm biến áp suất khí nạp MAP Bosch Ford Bi-Turbo", "Cái", 1m, 1_120_000m, 1_680_000m,
                        0m, 10m, DviRiskLevel.Red, true, 12, 20000,
                        "Cảm biến MAP chập chờn gây hụt ga", ro6Time),
                    RoLineItem.CreateLabor(ro6.Id, revId, techTuan.Id, "DV-FRD-02",
                        "Công thay ắc quy, lọc dầu & reset lỗi hộp ECU", "Công", 1m, 550_000m, 0m, 8m,
                        techTuan.DefaultCommissionPercent, DviRiskLevel.Red, true, false, null, ro6Time)
                ],
                ro6Time.AddMinutes(15));
            var ro6Rev = ro6.SendInitialQuote(UserRole.ServiceAdvisor, MagicLinkTokenGenerator.Generate().TokenHash, ro6Time.AddMinutes(20));
            ApproveAllWithStockReserve(ro6, ro6Rev, partsBySku, advisor.Id, "8999", ro6Time.AddMinutes(35), "Quản lý đội xe Sao Việt xác nhận");

            db.RepairOrders.AddRange(ro5, ro6);
            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(vCrv.Id, ro5.Id, ro5.IntakeOdo, advisor.Id, false, ro5.ReceivedAt));
            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(vEverest.Id, ro6.Id, ro6.IntakeOdo, advisor.Id, false, ro6.ReceivedAt));

            // --- (D) 2 RO ở trạng thái InProgress (chiếm BAY-03 và BAY-04; RO-DEMO-0008 có Supplemental Quote v2 Sent) ---
            var ro7Time = now.AddHours(-8);
            var ro7 = RepairOrder.CreateReceived(
                "RO-DEMO-0007", vSorento.Id, custLan.Id, advisor.Id,
                vSorento.LatestOdo, 75, "Bảo dưỡng hệ thống treo trước & thay nhớt tổng hợp",
                ro7Time, "Gầm xước nhẹ cản dưới", null);
            ro7.SaveQuoteDraft(
                "Rơ rotuyn cân bằng trước và đến kỳ thay dầu động cơ 5W-30.",
                0m,
                revId =>
                [
                    CreateStockLine(ro7.Id, revId, P("PT-SUS-SWAY"), 2m, 0m, DviRiskLevel.Red, true,
                        "Cao su chụp bụi rotuyn cân bằng rách hai bên", ro7Time),
                    CreateStockLine(ro7.Id, revId, P("PT-OIL-5W30"), 1m, 0m, DviRiskLevel.Yellow, false,
                        "Thay nhớt động cơ Castrol Edge", ro7Time),
                    RoLineItem.CreateLabor(ro7.Id, revId, techHung.Id, "DV-SRT-01",
                        "Công thay cặp rotuyn cân bằng trước", "Công", 1m, 500_000m, 0m, 8m,
                        techHung.DefaultCommissionPercent, DviRiskLevel.Red, true, false, null, ro7Time),
                    RoLineItem.CreateLabor(ro7.Id, revId, techHung.Id, "DV-SRT-02",
                        "Công thay nhớt & kiểm tra siết gầm tổng thể", "Công", 1m, 250_000m, 0m, 8m,
                        techHung.DefaultCommissionPercent, DviRiskLevel.Yellow, false, false, null, ro7Time)
                ],
                ro7Time.AddMinutes(15));
            var ro7Rev = ro7.SendInitialQuote(UserRole.ServiceAdvisor, MagicLinkTokenGenerator.Generate().TokenHash, ro7Time.AddMinutes(20));
            ApproveAllWithStockReserve(ro7, ro7Rev, partsBySku, advisor.Id, "3344", ro7Time.AddMinutes(40));
            ro7.AssignBayAndStart(bay3, ro7Time.AddHours(1));
            IssueAllStockParts(ro7, partsBySku, warehouse.Id, ro7Time.AddHours(1.2));
            var ro7Labors = ro7.LineItems.Where(l => l.LineItemType == LineItemType.Labor).OrderBy(l => l.Id).ToList();
            ro7.StartLaborTask(ro7Labors[0].Id, ro7Time.AddHours(1.5)); // 1 task đang làm, 1 task Assigned

            const string ro8SuppToken = "demo-supp-c300-51h33988-v2";
            var ro8Time = now.AddHours(-7);
            var ro8 = RepairOrder.CreateReceived(
                "RO-DEMO-0008", vMerc.Id, custAn.Id, advisor.Id,
                vMerc.LatestOdo, 100, "Bảo dưỡng định kỳ Mercedes C300 & kiểm tra tiếng rít khoang máy",
                ro8Time, "Xe giữ gìn cẩn thận", "Có thẻ gửi xe chung cư");
            AddIntakeCornerSet(ro8, advisor.Id, ro8Time, sampleImages, includeOdo: true);
            ro8.SaveQuoteDraft(
                "Bảo dưỡng thay dầu 0W-20, lọc nhớt chính hãng Mercedes và bugi Platinum.",
                0m,
                revId =>
                [
                    CreateStockLine(ro8.Id, revId, P("PT-OIL-0W20"), 2m, 0m, DviRiskLevel.Yellow, true,
                        "Động cơ M264 dùng 6.5L dầu tổng hợp 0W-20", ro8Time),
                    CreateStockLine(ro8.Id, revId, P("PT-FLT-MER01"), 1m, 0m, DviRiskLevel.Yellow, true,
                        "Thay lọc nhớt M264", ro8Time),
                    CreateStockLine(ro8.Id, revId, P("PT-IGN-PLAT4"), 4m, 0m, DviRiskLevel.Yellow, false,
                        "Bugi NGK Laser Platinum đánh lửa ổn định", ro8Time),
                    RoLineItem.CreateLabor(ro8.Id, revId, techTuan.Id, "DV-MER-01",
                        "Công bảo dưỡng định kỳ Mercedes C300", "Công", 1m, 950_000m, 0m, 8m,
                        techTuan.DefaultCommissionPercent, DviRiskLevel.Yellow, true, false, null, ro8Time)
                ],
                ro8Time.AddMinutes(15));
            var ro8Rev1 = ro8.SendInitialQuote(UserRole.ServiceAdvisor, MagicLinkTokenGenerator.Generate().TokenHash, ro8Time.AddMinutes(20));
            ApproveAllWithStockReserve(ro8, ro8Rev1, partsBySku, advisor.Id, "5678", ro8Time.AddMinutes(45));
            ro8.AssignBayAndStart(bay4, ro8Time.AddHours(1));
            IssueAllStockParts(ro8, partsBySku, warehouse.Id, ro8Time.AddHours(1.2));
            var ro8V1Labor = ro8.LineItems.Single(l => l.LineItemType == LineItemType.Labor);
            ro8.StartLaborTask(ro8V1Labor.Id, ro8Time.AddHours(1.5));

            // Báo giá phát sinh Supplemental v2 kèm DemoRawToken & ảnh minh chứng dây curoa nứt
            var ro8SuppTime = now.AddMinutes(-45);
            ro8.CreateAndSendSupplementalQuote(
                UserRole.ServiceAdvisor,
                rev2Id =>
                [
                    CreateStockLine(ro8.Id, rev2Id, P("PT-DRV-TENS1"), 1m, 0m, DviRiskLevel.Red, true,
                        "Tháo kiểm tra phát hiện cụm tăng tổng kêu bi và dây curoa nứt chân chim", ro8SuppTime,
                        CreateLineImage("seed/dvi/belt-crack-yellow.png", "Ảnh chụp dây curoa & tăng tổng bị nứt", ro8SuppTime)),
                    CreateStockLine(ro8.Id, rev2Id, P("PT-DRV-BELT1"), 1m, 0m, DviRiskLevel.Red, true,
                        "Thay đồng bộ dây curoa tổng Gates", ro8SuppTime),
                    RoLineItem.CreateLabor(ro8.Id, rev2Id, techTuan.Id, "DV-MER-SUP",
                        "Công tháo lắp cụm tăng tổng & dây curoa Mercedes", "Công", 1m, 550_000m, 0m, 8m,
                        techTuan.DefaultCommissionPercent, DviRiskLevel.Red, true, false, null, ro8SuppTime)
                ],
                MagicLinkTokenGenerator.ComputeSha256Hex(ro8SuppToken),
                ro8SuppTime,
                demoRawToken: ro8SuppToken);

            db.RepairOrders.AddRange(ro7, ro8);
            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(vSorento.Id, ro7.Id, ro7.IntakeOdo, advisor.Id, false, ro7.ReceivedAt));
            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(vMerc.Id, ro8.Id, ro8.IntakeOdo, advisor.Id, false, ro8.ReceivedAt));

            // --- (E) 1 RO ở trạng thái QC (đã hoàn tất kỹ thuật & xuất đủ đồ, chờ nghiệm thu) ---
            var ro9Time = now.AddDays(-1);
            var ro9 = RepairOrder.CreateReceived(
                "RO-DEMO-0009", vFortuner.Id, custHai.Id, advisor.Id,
                vFortuner.LatestOdo, 50, "Bảo dưỡng gầm sau & thay đĩa phanh trước bị đảo khi chạy cao tốc",
                ro9Time, "Mâm trước phải trầy nhẹ", null);
            ro9.SaveQuoteDraft(
                "Đĩa phanh trước mòn gờ sâu, giảm xóc sau rỉ dầu nhẹ. Đã hoàn tất thay thế chờ QC chạy thử.",
                0m,
                revId =>
                [
                    CreateStockLine(ro9.Id, revId, P("PT-BRK-DSC01"), 2m, 0m, DviRiskLevel.Red, true,
                        "Đĩa phanh trước đảo 0.15mm", ro9Time),
                    CreateStockLine(ro9.Id, revId, P("PT-SUS-SHK02"), 2m, 0m, DviRiskLevel.Yellow, false,
                        "Thay cặp giảm xóc sau KYB Excel-G", ro9Time),
                    RoLineItem.CreateLabor(ro9.Id, revId, techHung.Id, "DV-FTN-01",
                        "Công thay cặp đĩa phanh trước & xả gió dầu phanh", "Công", 1m, 650_000m, 0m, 8m,
                        techHung.DefaultCommissionPercent, DviRiskLevel.Red, true, false, null, ro9Time),
                    RoLineItem.CreateLabor(ro9.Id, revId, techMinh.Id, "DV-FTN-02",
                        "Công thay cặp giảm xóc sau & siết gầm", "Công", 1m, 450_000m, 0m, 8m,
                        techMinh.DefaultCommissionPercent, DviRiskLevel.Yellow, false, false, null, ro9Time)
                ],
                ro9Time.AddMinutes(20));
            var ro9Rev = ro9.SendInitialQuote(UserRole.ServiceAdvisor, MagicLinkTokenGenerator.Generate().TokenHash, ro9Time.AddMinutes(30));
            ApproveAllWithStockReserve(ro9, ro9Rev, partsBySku, advisor.Id, "8899", ro9Time.AddHours(1));
            ro9.AssignBayAndStart(bay1, ro9Time.AddHours(1.5));
            IssueAllStockParts(ro9, partsBySku, warehouse.Id, ro9Time.AddHours(2));
            foreach (var labor in ro9.LineItems.Where(l => l.LineItemType == LineItemType.Labor))
            {
                ro9.StartLaborTask(labor.Id, ro9Time.AddHours(2.5));
                ro9.CompleteLaborTask(labor.Id, ro9Time.AddHours(5));
            }
            ro9.SubmitForQc(bay1, now.AddMinutes(-30)); // Tự động giải phóng bay1 về Available

            db.RepairOrders.Add(ro9);
            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(vFortuner.Id, ro9.Id, ro9.IntakeOdo, advisor.Id, false, ro9.ReceivedAt));

            // --- (F) 1 RO ở trạng thái Completed (sẵn sàng demo Split Payment Chủ xe + Bảo hiểm PVI) ---
            var ro10Time = now.AddDays(-1).AddHours(-6);
            var ro10 = RepairOrder.CreateReceived(
                "RO-DEMO-0010", vVf8.Id, custViet.Id, advisor.Id,
                vVf8.LatestOdo, 75, "Va quẹt nhẹ cản trước & đèn pha trái, có hồ sơ bảo hiểm PVI bảo lãnh",
                ro10Time, "Vỡ nhẹ tai bắt đèn pha trái, xước cản trước", "Hồ sơ giám định PVI-HS-2026-088");
            ro10.SaveQuoteDraft(
                "Thay đèn pha LED, ắc quy phụ 12V AGM, gò sơn lại cản trước theo biên bản giám định PVI.",
                0m,
                revId =>
                [
                    CreateStockLine(ro10.Id, revId, P("PT-BAT-VRT80"), 1m, 0m, DviRiskLevel.Yellow, false,
                        "Thay bình ắc quy phụ AGM bảo dưỡng hệ thống điện", ro10Time),
                    CreateStockLine(ro10.Id, revId, P("PT-LGT-OSR11"), 1m, 0m, DviRiskLevel.Red, true,
                        "Nâng cấp cặp bóng LED tăng sáng đạt chuẩn đăng kiểm", ro10Time),
                    RoLineItem.CreateBuyInPart(ro10.Id, revId, sup1.Id, "BUY-VF8-BUMP",
                        "Cản trước & ngàm nhựa VinFast VF 8 chính hãng", "Bộ", 1m, 4_200_000m, 5_800_000m,
                        0m, 10m, DviRiskLevel.Red, true, 12, 20000,
                        "Đặt hàng chính hãng VinFast theo hồ sơ PVI", ro10Time),
                    RoLineItem.CreateLabor(ro10.Id, revId, techMinh.Id, "DV-SON-VF8",
                        "Công tháo lắp, hiệu chỉnh & sơn sấy cản trước VF 8", "Công", 1m, 2_200_000m, 0m, 8m,
                        techMinh.DefaultCommissionPercent, DviRiskLevel.Red, true, false, null, ro10Time),
                    RoLineItem.CreateLabor(ro10.Id, revId, techTuan.Id, "DV-ELC-VF8",
                        "Công căn chỉnh chùm sáng đèn pha & reset hệ thống ADAS", "Công", 1m, 850_000m, 0m, 8m,
                        techTuan.DefaultCommissionPercent, DviRiskLevel.Red, true, false, null, ro10Time)
                ],
                ro10Time.AddMinutes(30));
            var ro10Rev = ro10.SendInitialQuote(UserRole.ServiceAdvisor, MagicLinkTokenGenerator.Generate().TokenHash, ro10Time.AddHours(1));
            ApproveAllWithStockReserve(ro10, ro10Rev, partsBySku, advisor.Id, "3456", ro10Time.AddHours(2));
            ro10.AssignBayAndStart(bay6, ro10Time.AddHours(2.5));
            IssueAllStockParts(ro10, partsBySku, warehouse.Id, ro10Time.AddHours(3));
            foreach (var buyIn in ro10.LineItems.Where(l => l.LineItemType == LineItemType.BuyInPart))
            {
                buyIn.MarkBuyInReceived(4_200_000m);
                decimal buyInApAmount = Math.Round(buyIn.Quantity * buyIn.UnitCostSnapshot, 2, MidpointRounding.AwayFromZero);
                var buyInAp = AccountsPayable.Create(
                    "AP-SEED-BUY01", sup1.Id, PayableSourceType.BuyInPart, null, ro10.Id, buyIn.Id,
                    buyInApAmount, DateOnly.FromDateTime(ro10Time.AddDays(sup1.PaymentTermDays).UtcDateTime), ro10Time.AddHours(3));
                sup1.AddPayable(buyInApAmount);
                db.AccountsPayables.Add(buyInAp);
            }
            foreach (var labor in ro10.LineItems.Where(l => l.LineItemType == LineItemType.Labor))
            {
                ro10.StartLaborTask(labor.Id, ro10Time.AddHours(4));
                ro10.CompleteLaborTask(labor.Id, ro10Time.AddHours(9));
            }
            ro10.SubmitForQc(bay6, ro10Time.AddHours(10)); // Giải phóng bay6
            ro10.PassQc(advisor.Id, "Màu sơn tiệp 100%, đèn pha và ADAS đạt chuẩn", now.AddHours(-2));

            db.RepairOrders.Add(ro10);
            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(vVf8.Id, ro10.Id, ro10.IntakeOdo, advisor.Id, false, ro10.ReceivedAt));

            // --- (G) 2 RO ở trạng thái Paid (Invoice + Split Payment + AR; 1 RO Paid cách đây 185 ngày chưa có Reminder!) ---
            // RO-DEMO-0011: Camry 30K-568.99 (Paid cách đây 5 ngày, có lịch sử bảo hành active & AR PVI)
            var ro11Time = now.AddDays(-6);
            var ro11PaidAt = now.AddDays(-5);
            const int ro11Odo = 48_500;
            vCamry.RecordOdo(ro11Odo);
            var ro11 = RepairOrder.CreateReceived(
                "RO-DEMO-0011", vCamry.Id, custAn.Id, advisor.Id,
                ro11Odo, 75, "Bảo dưỡng mốc 50.000km, thay má phanh sau & súc béc xăng",
                ro11Time, "Trầy nhẹ cản sau góc phải", null);
            ro11.SaveQuoteDraft(
                "Thay má phanh sau Toyota Camry, dầu động cơ, lọc nhớt, súc béc xăng và công bảo dưỡng.",
                0m,
                revId =>
                [
                    CreateStockLine(ro11.Id, revId, P("PT-BRK-RR02"), 1m, 0m, DviRiskLevel.Red, true,
                        "Má phanh sau mòn hết bố", ro11Time),
                    CreateStockLine(ro11.Id, revId, P("PT-OIL-5W30"), 1m, 0m, DviRiskLevel.Yellow, true,
                        "Thay dầu Castrol Edge 5W-30", ro11Time),
                    CreateStockLine(ro11.Id, revId, P("PT-FLT-TOY01"), 1m, 0m, DviRiskLevel.Yellow, true,
                        "Thay lọc nhớt chính hãng Toyota", ro11Time),
                    CreateStockLine(ro11.Id, revId, P("PT-INJ-CLN"), 1m, 0m, DviRiskLevel.Yellow, false,
                        "Súc kim phun nhiên liệu", ro11Time),
                    RoLineItem.CreateLabor(ro11.Id, revId, techHung.Id, "DV-CAM-50K",
                        "Công bảo dưỡng mốc 50.000km & thay má phanh sau", "Công", 1m, 900_000m, 0m, 8m,
                        techHung.DefaultCommissionPercent, DviRiskLevel.Yellow, true, false, null, ro11Time)
                ],
                ro11Time.AddMinutes(20));
            var ro11Rev = ro11.SendInitialQuote(UserRole.ServiceAdvisor, MagicLinkTokenGenerator.Generate().TokenHash, ro11Time.AddMinutes(30));
            ApproveAllWithStockReserve(ro11, ro11Rev, partsBySku, advisor.Id, "5678", ro11Time.AddHours(1));
            ro11.AssignBayAndStart(bay2, ro11Time.AddHours(2));
            IssueAllStockParts(ro11, partsBySku, warehouse.Id, ro11Time.AddHours(2.5));
            foreach (var labor in ro11.LineItems.Where(l => l.LineItemType == LineItemType.Labor))
            {
                ro11.StartLaborTask(labor.Id, ro11Time.AddHours(3));
                ro11.CompleteLaborTask(labor.Id, ro11Time.AddHours(5));
            }
            ro11.SubmitForQc(bay2, ro11Time.AddHours(6)); // Giải phóng bay2
            ro11.PassQc(advisor.Id, "Nghiệm thu đạt 100%", ro11PaidAt.AddHours(-1));

            var inv11 = ro11.CheckoutAndCreateInvoice("HD-SEED-0001", advisor.Id, ro11PaidAt);
            decimal pviCredit11 = 2_000_000m;
            decimal ownerCash11 = inv11.GrandTotalInclVat - pviCredit11;
            var ar11 = AccountsReceivable.Create(
                "AR-SEED-0001", custPvi.Id, ro11.Id, inv11.Id, pviCredit11,
                DateOnly.FromDateTime(ro11PaidAt.AddDays(custPvi.PaymentTermDays).UtcDateTime), ro11PaidAt);
            custPvi.AddReceivable(pviCredit11);

            inv11.AddAllocation(PaymentAllocation.Create(
                inv11.Id, PayerType.VehicleOwner, custAn.Id, PaymentMethod.Cash,
                ownerCash11, advisor.Id, ro11PaidAt, "PT-SEED-0011"));
            inv11.AddAllocation(PaymentAllocation.Create(
                inv11.Id, PayerType.InsuranceCompany, custPvi.Id, PaymentMethod.ReceivableCredit,
                pviCredit11, advisor.Id, ro11PaidAt, "HSBT-PVI-0011", ar11.Id));
            inv11.EnsureAllocationsBalanced();

            // Thu trước 800,000đ cho AR-SEED-0001 -> trạng thái Partial (còn 1,200,000đ)
            ar11.RecordCollection(800_000m);
            custPvi.ReduceReceivable(800_000m);
            db.DebtSettlements.Add(DebtSettlement.Create(
                SettlementType.AR_Collection, ar11.Id, null, 800_000m, PaymentMethod.BankTransfer,
                advisor.Id, ro11PaidAt.AddDays(2), "UNC-PVI-0011", "PVI tạm ứng đợt 1"));

            vCamry.UpdateMaintenanceSchedule(
                ro11PaidAt,
                DateOnly.FromDateTime(ro11PaidAt.AddDays(180).UtcDateTime),
                ro11Odo + 5_000);

            // RO-DEMO-0012: Tucson 30F-512.08 — Paid cách đây ĐÚNG 185 NGÀY và CHƯA CÓ MaintenanceReminder!
            // Khi bấm Trigger Now trên /hangfire cho maintenance-reminder-scan sẽ sinh ngay 1 lịch nhắc!
            var ro12Time = now.AddDays(-186);
            var ro12PaidAt = now.AddDays(-185);
            var ro12 = RepairOrder.CreateReceived(
                "RO-DEMO-0012", vTucson.Id, custBinh.Id, advisor.Id,
                vTucson.LatestOdo, 50, "Bảo dưỡng định kỳ 40.000km (đã hoàn tất cách đây 185 ngày)",
                ro12Time, "Ngoại thất tốt", null);
            ro12.SaveQuoteDraft(
                "Thay dầu động cơ, lọc nhớt máy dầu Hyundai & châm bổ sung nước làm mát.",
                0m,
                revId =>
                [
                    CreateStockLine(ro12.Id, revId, P("PT-OIL-5W30"), 1m, 0m, DviRiskLevel.Yellow, true,
                        "Thay dầu động cơ định kỳ", ro12Time),
                    CreateStockLine(ro12.Id, revId, P("PT-FLT-HYU01"), 1m, 0m, DviRiskLevel.Yellow, true,
                        "Thay lọc nhớt máy dầu", ro12Time),
                    CreateStockLine(ro12.Id, revId, P("PT-CLT-RED4L"), 1m, 0m, DviRiskLevel.Yellow, false,
                        "Thay nước làm mát động cơ", ro12Time),
                    RoLineItem.CreateLabor(ro12.Id, revId, techHung.Id, "DV-TUC-40K",
                        "Công bảo dưỡng định kỳ Hyundai Tucson", "Công", 1m, 650_000m, 0m, 8m,
                        techHung.DefaultCommissionPercent, DviRiskLevel.Yellow, true, false, null, ro12Time)
                ],
                ro12Time.AddMinutes(20));
            var ro12Rev = ro12.SendInitialQuote(UserRole.ServiceAdvisor, MagicLinkTokenGenerator.Generate().TokenHash, ro12Time.AddMinutes(30));
            ApproveAllWithStockReserve(ro12, ro12Rev, partsBySku, advisor.Id, "4321", ro12Time.AddHours(1));
            ro12.AssignBayAndStart(bay5, ro12Time.AddHours(2));
            IssueAllStockParts(ro12, partsBySku, warehouse.Id, ro12Time.AddHours(2.5));
            foreach (var labor in ro12.LineItems.Where(l => l.LineItemType == LineItemType.Labor))
            {
                ro12.StartLaborTask(labor.Id, ro12Time.AddHours(3));
                ro12.CompleteLaborTask(labor.Id, ro12Time.AddHours(5));
            }
            ro12.SubmitForQc(bay5, ro12Time.AddHours(6)); // Giải phóng bay5
            ro12.PassQc(advisor.Id, "Đạt chuẩn vận hành", ro12PaidAt.AddHours(-1));

            var inv12 = ro12.CheckoutAndCreateInvoice("HD-SEED-0002", advisor.Id, ro12PaidAt);
            decimal baoVietCredit12 = 1_500_000m;
            decimal ownerTransfer12 = inv12.GrandTotalInclVat - baoVietCredit12;
            var ar12 = AccountsReceivable.Create(
                "AR-SEED-0002", custBaoViet.Id, ro12.Id, inv12.Id, baoVietCredit12,
                DateOnly.FromDateTime(ro12PaidAt.AddDays(custBaoViet.PaymentTermDays).UtcDateTime), ro12PaidAt); // Quá hạn 140 ngày cho Dashboard Aging!
            custBaoViet.AddReceivable(baoVietCredit12);

            inv12.AddAllocation(PaymentAllocation.Create(
                inv12.Id, PayerType.VehicleOwner, custBinh.Id, PaymentMethod.BankTransfer,
                ownerTransfer12, advisor.Id, ro12PaidAt, "VCB-SEED-0012"));
            inv12.AddAllocation(PaymentAllocation.Create(
                inv12.Id, PayerType.InsuranceCompany, custBaoViet.Id, PaymentMethod.ReceivableCredit,
                baoVietCredit12, advisor.Id, ro12PaidAt, "HSBT-BV-0012", ar12.Id));
            inv12.EnsureAllocationsBalanced();

            // Thu trước 500,000đ -> còn 1,000,000đ nợ quá hạn trên Báo cáo Tuổi nợ
            ar12.RecordCollection(500_000m);
            custBaoViet.ReduceReceivable(500_000m);
            db.DebtSettlements.Add(DebtSettlement.Create(
                SettlementType.AR_Collection, ar12.Id, null, 500_000m, PaymentMethod.BankTransfer,
                advisor.Id, ro12PaidAt.AddDays(30), "UNC-BV-0012", "Bảo Việt thanh toán đợt 1"));

            vTucson.UpdateMaintenanceSchedule(
                ro12PaidAt,
                DateOnly.FromDateTime(ro12PaidAt.AddDays(180).UtcDateTime),
                ro12.IntakeOdo + 5_000);

            db.RepairOrders.AddRange(ro11, ro12);
            db.Invoices.AddRange(inv11, inv12);
            db.AccountsReceivables.AddRange(ar11, ar12);

            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(vCamry.Id, ro11.Id, ro11.IntakeOdo, advisor.Id, false, ro11.ReceivedAt));
            db.VehicleOdoHistories.Add(VehicleOdoHistory.Create(vTucson.Id, ro12.Id, ro12.IntakeOdo, advisor.Id, false, ro12.ReceivedAt));

            // Bổ sung nhật ký kiểm toán mẫu (AuditLogs) cho màn hình Admin Audit Logs
            db.AuditLogs.AddRange(
                AuditLog.Create(null, "Nguyễn Thành An (DVI Portal)", "Customer", "14.162.10.22",
                    "DVI_APPROVED", nameof(RepairOrder), ro11.Id.ToString(),
                    JsonSerializer.Serialize(new { Status = "Quoted" }),
                    JsonSerializer.Serialize(new { Status = "Approved", VerifiedLast4 = "5678" }),
                    "Khách hàng duyệt báo giá trực tuyến qua Magic Link", ro11Time.AddHours(1)),
                AuditLog.Create(advisor.Id, advisor.FullName, advisor.Role.ToString(), "10.0.1.15",
                    "RO_PAID", nameof(Invoice), inv11.Id.ToString(),
                    JsonSerializer.Serialize(new { Status = "Completed" }),
                    JsonSerializer.Serialize(new { inv11.InvoiceNumber, inv11.GrandTotalInclVat }),
                    "Quyết toán tách nguồn Tiền mặt + Công nợ PVI", ro11PaidAt),
                AuditLog.Create(advisor.Id, advisor.FullName, advisor.Role.ToString(), "10.0.1.15",
                    "AR_COLLECTION", nameof(AccountsReceivable), ar11.Id.ToString(),
                    JsonSerializer.Serialize(new { RemainingAmount = 2_000_000m }),
                    JsonSerializer.Serialize(new { Collected = 800_000m, RemainingAmount = 1_200_000m }),
                    "Thu nợ bảo hiểm PVI đợt 1", ro11PaidAt.AddDays(2)));

            await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            db.SuppressAudit = false;
        }

        // Upload ảnh mẫu PNG lên MinIO (bọc try/catch an toàn để test không cần MinIO vẫn pass 100%)
        await TryUploadSampleMediaAsync(sampleImages, cancellationToken);
    }

    private async Task TryUploadSampleMediaAsync(
        IReadOnlyDictionary<string, byte[]> sampleImages,
        CancellationToken cancellationToken)
    {
        try
        {
            foreach (var (objectKey, bytes) in sampleImages)
            {
                await objectStorage.UploadObjectAsync(objectKey, bytes, "image/png", cancellationToken);
            }
            logger.LogInformation("Uploaded {Count} demo sample PNG image(s) to object storage.", sampleImages.Count);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Không thể upload ảnh mẫu lên MinIO trong lúc Seed (bỏ qua an toàn để không gián đoạn khởi động/test).");
        }
    }

    private static AccountsPayable CreateReceiptAp(string apNumber, Supplier supplier, StockPurchaseReceipt receipt)
    {
        var dueDate = DateOnly.FromDateTime(receipt.ReceivedAt.AddDays(supplier.PaymentTermDays).UtcDateTime);
        var ap = AccountsPayable.Create(
            apNumber, supplier.Id, PayableSourceType.PurchaseReceipt,
            receipt.Id, null, null, receipt.TotalAmount, dueDate, receipt.ReceivedAt);
        supplier.AddPayable(receipt.TotalAmount);
        return ap;
    }

    private static void AddIntakeCornerSet(
        RepairOrder ro,
        Guid uploadedByUserId,
        DateTimeOffset uploadedAt,
        IReadOnlyDictionary<string, byte[]> sampleImages,
        bool includeOdo)
    {
        var corners = new (IntakeMediaSlot Slot, string Key, string Caption)[]
        {
            (IntakeMediaSlot.FrontLeft, "seed/intake/front-left.png", "Góc trước trái lúc tiếp nhận"),
            (IntakeMediaSlot.FrontRight, "seed/intake/front-right.png", "Góc trước phải lúc tiếp nhận"),
            (IntakeMediaSlot.RearLeft, "seed/intake/rear-left.png", "Góc sau trái lúc tiếp nhận"),
            (IntakeMediaSlot.RearRight, "seed/intake/rear-right.png", "Góc sau phải lúc tiếp nhận")
        };

        foreach (var c in corners)
        {
            long size = sampleImages.TryGetValue(c.Key, out var bytes) ? bytes.Length : 512L;
            ro.AddIntakeMedia(RoIntakeMedia.Create(ro.Id, c.Slot, c.Key, "image/png", size, uploadedByUserId, uploadedAt, c.Caption));
        }

        if (includeOdo)
        {
            const string odoKey = "seed/intake/odo-cluster.png";
            long odoSize = sampleImages.TryGetValue(odoKey, out var bytes) ? bytes.Length : 512L;
            ro.AddIntakeMedia(RoIntakeMedia.Create(
                ro.Id, IntakeMediaSlot.OdoCluster, odoKey, "image/png", odoSize, uploadedByUserId, uploadedAt,
                $"Ảnh chụp đồng hồ ODO ({ro.IntakeOdo:N0} km)"));
        }
    }

    private static RoLineItem CreateStockLine(
        Guid roId,
        Guid revId,
        Part part,
        decimal quantity,
        decimal discountPercent,
        DviRiskLevel risk,
        bool isMandatory,
        string? note,
        DateTimeOffset createdAt,
        RoLineItemMedia? attachedMedia = null)
    {
        var line = RoLineItem.CreateStockPart(
            roId, revId, part.Id, part.Sku, part.Name, part.Unit,
            quantity, part.WeightedAvgCost, part.DefaultSellPrice, discountPercent, part.DefaultVatRate,
            risk, isMandatory, part.DefaultWarrantyMonths, part.DefaultWarrantyKm, note, createdAt);

        if (attachedMedia is not null)
        {
            var bound = RoLineItemMedia.Create(
                line.Id, attachedMedia.MediaType, attachedMedia.ObjectKey,
                attachedMedia.ContentType, attachedMedia.UploadedAt, attachedMedia.Caption);
            line.AddMedia(bound);
        }

        return line;
    }

    private static RoLineItemMedia CreateLineImage(string objectKey, string caption, DateTimeOffset uploadedAt) =>
        RoLineItemMedia.Create(Guid.Empty, MediaType.Image, objectKey, "image/png", uploadedAt, caption);

    private void ApproveAllWithStockReserve(
        RepairOrder ro,
        RoQuoteRevision revision,
        IReadOnlyDictionary<string, Part> partsBySku,
        Guid actorUserId,
        string phoneLast4,
        DateTimeOffset approvedAt,
        string? feedback = null)
    {
        var partsById = partsBySku.Values.ToDictionary(p => p.Id);
        var selectedIds = ro.LineItems
            .Where(li => li.QuoteRevisionId == revision.Id)
            .Select(li => li.Id)
            .ToList();

        ro.ApproveQuoteRevision(
            revision.Id,
            selectedIds,
            line =>
            {
                var part = partsById[line.PartId!.Value];
                decimal reserveQty = Math.Min(part.AvailableQty, line.Quantity);
                if (reserveQty > 0m)
                {
                    part.Reserve(reserveQty);
                    db.StockLedgers.Add(StockLedger.Create(
                        part.Id, StockMovementType.ReserveForRO, StockReferenceType.RepairOrder,
                        ro.Id, ro.RoNumber, line.Id,
                        0m, reserveQty, part.OnHandQty, part.ReservedQty, part.WeightedAvgCost,
                        actorUserId, $"Giữ chỗ tự động khi duyệt {ro.RoNumber}", approvedAt));
                }
                return reserveQty;
            },
            approvedAt,
            phoneLast4,
            "127.0.0.1",
            "DemoDataSeeder",
            feedback,
            $"seed-approve-{ro.RoNumber}-{revision.RevisionNumber}");
    }

    private void IssueAllStockParts(
        RepairOrder ro,
        IReadOnlyDictionary<string, Part> partsBySku,
        Guid warehouseUserId,
        DateTimeOffset issuedAt)
    {
        var partsById = partsBySku.Values.ToDictionary(p => p.Id);
        foreach (var line in ro.LineItems.Where(li =>
                     li.LineItemType == LineItemType.StockPart &&
                     li.ApprovalStatus == ApprovalStatus.Approved &&
                     li.FulfillmentStatus is FulfillmentStatus.Reserved or FulfillmentStatus.Shortage))
        {
            var part = partsById[line.PartId!.Value];
            decimal remainingToIssue = line.Quantity - line.IssuedQty;
            decimal reservedToRelease = Math.Min(line.ReservedQty, remainingToIssue);
            decimal lockedCost = part.Issue(remainingToIssue, reservedToRelease);
            line.MarkIssued(remainingToIssue, lockedCost);

            db.StockLedgers.Add(StockLedger.Create(
                part.Id, StockMovementType.IssueToRO, StockReferenceType.RepairOrder,
                ro.Id, ro.RoNumber, line.Id,
                -remainingToIssue, -reservedToRelease, part.OnHandQty, part.ReservedQty, lockedCost,
                warehouseUserId, $"Xuất kho phụ tùng cho {ro.RoNumber}", issuedAt));
        }
    }
}
