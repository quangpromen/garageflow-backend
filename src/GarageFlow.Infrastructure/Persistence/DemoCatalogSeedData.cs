using GarageFlow.Domain.Entities;

namespace GarageFlow.Infrastructure.Persistence;

internal sealed record PartSeedSpec(
    string Sku,
    string Name,
    string Category,
    string Unit,
    decimal SellPrice,
    decimal VatRate,
    decimal MinStock,
    int WarrantyMonths,
    int WarrantyKm,
    string OemCode,
    string ShelfLocation,
    decimal InitialQty,
    decimal ImportCost,
    int SupplierIndex);

internal static class DemoCatalogSeedData
{
    public static IReadOnlyList<PartSeedSpec> GetFiftyParts() =>
    [
        // --- 1. Dầu nhớt (6) — giữ top parts AvailableQty cao cho Integration Tests ---
        new("PT-OIL-5W30", "Dầu động cơ Castrol Edge 5W-30 (Can 4L)", "Dầu nhớt", "Can", 1_150_000m, 8m, 5m, 6, 5000, "CAS-5W30-4L", "Kệ A1-01", 26m, 820_000m, 1),
        new("PT-FLT-TOY01", "Lọc nhớt động cơ Toyota Camry / Altis", "Lọc & Bảo dưỡng", "Cái", 280_000m, 8m, 8m, 6, 10000, "90915-YZZD2", "Kệ A2-01", 30m, 175_000m, 4),
        new("PT-FLT-AIR02", "Lọc gió động cơ Mazda CX-5 SkyActiv", "Lọc & Bảo dưỡng", "Cái", 420_000m, 8m, 5m, 6, 15000, "PE07-13-3A0A", "Kệ A2-02", 20m, 260_000m, 4),
        new("PT-BRK-FR01", "Má phanh trước gốm Bosch Ceramic (Bộ)", "Hệ thống Phanh", "Bộ", 1_850_000m, 10m, 4m, 12, 20000, "0986494612", "Kệ B1-01", 18m, 1_250_000m, 2),
        new("PT-IGN-IRD4", "Bugi Iridium Denso IK20TT", "Hệ thống Đánh lửa", "Cái", 320_000m, 10m, 8m, 12, 40000, "IK20TT", "Kệ C1-01", 24m, 210_000m, 0),

        new("PT-OIL-0W20", "Dầu tổng hợp Mobil 1 Extended 0W-20 (Can 4L)", "Dầu nhớt", "Can", 1_380_000m, 8m, 4m, 6, 10000, "MOB-0W20-4L", "Kệ A1-02", 16m, 990_000m, 1),
        new("PT-OIL-5W40", "Dầu động cơ Shell Helix Ultra 5W-40 (Can 4L)", "Dầu nhớt", "Can", 1_220_000m, 8m, 4m, 6, 8000, "SHL-5W40-4L", "Kệ A1-03", 14m, 870_000m, 1),
        new("PT-OIL-ATFWS", "Dầu hộp số tự động Toyota ATF WS (Can 4L)", "Dầu nhớt", "Can", 1_450_000m, 8m, 3m, 12, 40000, "08886-02305", "Kệ A1-04", 10m, 1_020_000m, 4),
        new("PT-OIL-CVTF", "Dầu hộp số vô cấp Honda HCF-2 (Can 4L)", "Dầu nhớt", "Can", 1_520_000m, 8m, 3m, 12, 40000, "08200-HCF2", "Kệ A1-05", 9m, 1_080_000m, 0),

        // --- 2. Dung dịch (5) ---
        new("PT-CLT-RED4L", "Nước làm mát Toyota Super Long Life 4L", "Dung dịch", "Can", 540_000m, 8m, 4m, 6, 20000, "08889-80072", "Kệ A1-07", 15m, 360_000m, 1),
        new("PT-BRK-DOT4", "Dầu phanh Bosch DOT 4 High Performance (Chai 1L)", "Dung dịch", "Chai", 260_000m, 8m, 5m, 6, 20000, "1987479107", "Kệ A1-08", 16m, 170_000m, 2),
        new("PT-WIN-WASH", "Nước rửa kính chống bám nước 3M (Can 3.8L)", "Dung dịch", "Can", 210_000m, 8m, 6m, 0, 0, "3M-PN0888", "Kệ A1-09", 20m, 130_000m, 0),
        new("PT-INJ-CLN", "Dung dịch súc béc xăng Liqui Moly Injection Cleaner", "Dung dịch", "Chai", 340_000m, 8m, 4m, 0, 0, "LM-1971", "Kệ A1-10", 12m, 220_000m, 0),
        new("PT-ENG-FLSH", "Dung dịch súc rửa động cơ Liqui Moly Engine Flush", "Dung dịch", "Chai", 310_000m, 8m, 4m, 0, 0, "LM-2640", "Kệ A1-11", 11m, 205_000m, 1),

        // --- 3. Lọc & Bảo dưỡng (6) ---
        new("PT-FLT-HYU01", "Lọc nhớt Hyundai SantaFe / Tucson máy dầu", "Lọc & Bảo dưỡng", "Cái", 310_000m, 8m, 6m, 6, 10000, "26320-2F100", "Kệ A2-03", 16m, 200_000m, 0),
        new("PT-FLT-FOR01", "Lọc nhớt Ford Everest / Ranger Bi-Turbo", "Lọc & Bảo dưỡng", "Cái", 360_000m, 8m, 5m, 6, 10000, "JB3Z-6731-A", "Kệ A2-04", 12m, 235_000m, 0),
        new("PT-FLT-CAB01", "Lọc gió điều hòa than hoạt tính Bosch", "Lọc & Bảo dưỡng", "Cái", 450_000m, 8m, 5m, 6, 15000, "0986AF5012", "Kệ A2-05", 14m, 290_000m, 2),
        new("PT-FLT-DSL01", "Lọc nhiên liệu (lọc dầu diesel) Ford Ranger / Everest", "Lọc & Bảo dưỡng", "Cái", 620_000m, 8m, 4m, 6, 20000, "AB39-9176-AC", "Kệ A2-06", 9m, 410_000m, 0),
        new("PT-FLT-MER01", "Lọc nhớt Mercedes-Benz C300 M264 chính hãng", "Lọc & Bảo dưỡng", "Cái", 590_000m, 10m, 3m, 6, 10000, "A2701800109", "Kệ A2-07", 8m, 390_000m, 0),

        // --- 4. Hệ thống Phanh (6) ---
        new("PT-BRK-RR02", "Má phanh sau Toyota Camry chính hãng", "Hệ thống Phanh", "Bộ", 1_650_000m, 10m, 4m, 12, 20000, "04466-33210", "Kệ B1-02", 3m, 1_100_000m, 4), // Low stock sau khi xuất 1 còn 2 < 4
        new("PT-BRK-CX5R", "Má phanh sau Mazda CX-5 điện tử EPB", "Hệ thống Phanh", "Bộ", 1_720_000m, 10m, 3m, 12, 20000, "KAY0-26-48Z", "Kệ B1-03", 8m, 1_150_000m, 4),
        new("PT-BRK-DSC01", "Đĩa phanh trước thông gió Brembo 300mm", "Hệ thống Phanh", "Cái", 2_450_000m, 10m, 2m, 12, 30000, "09.B567.11", "Kệ B1-04", 6m, 1_680_000m, 2),
        new("PT-BRK-DSC02", "Đĩa phanh sau Brembo Coated Toyota / Lexus", "Hệ thống Phanh", "Cái", 1_980_000m, 10m, 2m, 12, 30000, "08.A429.11", "Kệ B1-05", 6m, 1_340_000m, 2),
        new("PT-BRK-SEN01", "Cảm biến báo mòn má phanh Mercedes C-Class", "Hệ thống Phanh", "Cái", 390_000m, 10m, 3m, 6, 15000, "A1695401617", "Kệ B1-06", 9m, 240_000m, 2),
        new("PT-BRK-HOSE1", "Ống dầu phanh mềm trước phải Hyundai / Kia", "Hệ thống Phanh", "Sợi", 460_000m, 10m, 3m, 12, 25000, "58732-2W000", "Kệ B1-07", 8m, 290_000m, 2),

        // --- 5. Hệ thống Treo & Gầm (6) ---
        new("PT-SUS-SHK01", "Giảm xóc trước phải Hyundai SantaFe", "Hệ thống Treo & Gầm", "Cái", 3_450_000m, 10m, 3m, 12, 25000, "54661-S1100", "Kệ B3-01", 1m, 2_550_000m, 0), // ĐÚNG AvailableQty = 1 & LowStock (1 < 3)!
        new("PT-SUS-SHK02", "Giảm xóc sau KYB Excel-G Toyota Fortuner", "Hệ thống Treo & Gầm", "Cái", 2_150_000m, 10m, 2m, 12, 30000, "349014", "Kệ B3-02", 8m, 1_480_000m, 2),
        new("PT-SUS-ARM01", "Càng A dưới trước trái Mazda CX-5 chính hãng", "Hệ thống Treo & Gầm", "Cái", 2_890_000m, 10m, 2m, 12, 30000, "KD35-34-350G", "Kệ B3-03", 5m, 1_950_000m, 4),
        new("PT-SUS-BALL", "Rotuyn đứng càng dưới 555 Nhật Bản", "Hệ thống Treo & Gầm", "Cái", 780_000m, 10m, 4m, 12, 25000, "SB-3842", "Kệ B3-04", 10m, 510_000m, 2),
        new("PT-SUS-SWAY", "Rotuyn cân bằng trước CTR Hàn Quốc", "Hệ thống Treo & Gầm", "Cái", 520_000m, 10m, 4m, 6, 20000, "CLKK-24", "Kệ B3-05", 12m, 330_000m, 2),
        new("PT-SUS-HUB01", "Bạc đạn (bi moay-ơ) bánh trước SKF Honda CR-V", "Hệ thống Treo & Gầm", "Cái", 1_650_000m, 10m, 2m, 12, 30000, "VKBA-7582", "Kệ B3-06", 6m, 1_120_000m, 2),

        // --- 6. Điện & Ắc quy (5) ---
        new("PT-BAT-GS65", "Ắc quy khô GS MF 75D23L 12V-65Ah", "Điện & Ắc quy", "Bình", 2_350_000m, 10m, 4m, 12, 20000, "75D23L", "Kệ D1-01", 3m, 1_750_000m, 3), // Low stock (3 < 4)
        new("PT-BAT-VRT80", "Ắc quy Varta AGM LN4 12V-80Ah (Mercedes/VF)", "Điện & Ắc quy", "Bình", 4_650_000m, 10m, 2m, 12, 25000, "580901080", "Kệ D1-02", 5m, 3_450_000m, 3),
        new("PT-BAT-GS45", "Ắc quy GS MF 46B24LS 12V-45Ah (City/Vios)", "Điện & Ắc quy", "Bình", 1_550_000m, 10m, 3m, 12, 20000, "46B24LS", "Kệ D1-03", 7m, 1_100_000m, 3),
        new("PT-ELC-ALT01", "Máy phát điện Denso 12V-130A Camry/Fortuner", "Điện & Ắc quy", "Cái", 6_800_000m, 10m, 3m, 12, 30000, "104210-6340", "Kệ D2-01", 1m, 4_900_000m, 3), // Low stock (1 < 3)
        new("PT-ELC-STR01", "Mô tơ đề khởi động Bosch Ford Everest / Ranger", "Điện & Ắc quy", "Cái", 4_200_000m, 10m, 2m, 12, 30000, "0001138045", "Kệ D2-02", 4m, 2_950_000m, 3),

        // --- 7. Hệ thống Đánh lửa (3) ---
        new("PT-IGN-COIL1", "Mô-bin đánh lửa Denso Toyota Camry / Rav4", "Hệ thống Đánh lửa", "Cái", 1_350_000m, 10m, 4m, 12, 30000, "90919-02255", "Kệ C1-02", 10m, 910_000m, 4),
        new("PT-IGN-PLAT4", "Bugi Laser Platinum NGK Mercedes M264", "Hệ thống Đánh lửa", "Cái", 480_000m, 10m, 4m, 12, 40000, "SILZKFR8D7S", "Kệ C1-03", 12m, 320_000m, 0),
        new("PT-IGN-GLOW", "Bugi sấy động cơ dầu Hyundai SantaFe / Tucson", "Hệ thống Đánh lửa", "Cái", 650_000m, 10m, 4m, 12, 30000, "36710-2F101", "Kệ C1-04", 8m, 430_000m, 0),

        // --- 8. Điều hòa & Làm mát (4) ---
        new("PT-AC-CMP01", "Lốc điều hòa Denso Mazda CX-5 / Mazda3", "Điều hòa & Làm mát", "Cái", 7_900_000m, 10m, 3m, 12, 30000, "447150-5630", "Kệ E2-01", 2m, 5_850_000m, 0), // Low stock (2 < 3)
        new("PT-AC-GAS134", "Gas lạnh điều hòa ô tô Honeywell R134a (Bình 13.6kg)", "Điều hòa & Làm mát", "Kg", 380_000m, 10m, 5m, 0, 0, "HW-R134A", "Kệ E2-02", 20m, 240_000m, 3),
        new("PT-CLT-PMP01", "Bơm nước làm mát động cơ Aisin Toyota 2AR-FE", "Điều hòa & Làm mát", "Cái", 1_750_000m, 10m, 2m, 12, 30000, "WPT-140", "Kệ E2-03", 5m, 1_190_000m, 4),
        new("PT-CLT-THRM", "Van hằng nhiệt (Thermostat) chính hãng Hyundai/Kia", "Điều hòa & Làm mát", "Cái", 690_000m, 10m, 3m, 12, 20000, "25500-2E000", "Kệ E2-04", 7m, 450_000m, 0),

        // --- 9. Động cơ & Truyền động (4) ---
        new("PT-DRV-BELT1", "Dây curoa tổng Gates 6PK2135 (Camry/CX-5)", "Động cơ & Truyền động", "Sợi", 640_000m, 10m, 4m, 12, 40000, "6PK2135", "Kệ F1-01", 10m, 410_000m, 0),
        new("PT-DRV-TENS1", "Cụm tăng tổng dây curoa INA Mercedes / Ford", "Động cơ & Truyền động", "Cái", 1_920_000m, 10m, 2m, 12, 40000, "534048510", "Kệ F1-02", 6m, 1_310_000m, 0),
        new("PT-DRV-MNT01", "Chân máy thủy lực bên phải Honda CR-V", "Động cơ & Truyền động", "Cái", 2_750_000m, 10m, 2m, 12, 30000, "50820-TLA-A01", "Kệ F1-03", 5m, 1_890_000m, 4),

        // --- 10. Ngoại thất & Đèn (5) ---
        new("PT-WIP-BSH24", "Cần gạt mưa Bosch AeroTwin 24/18 inch", "Ngoại thất & Đèn", "Cặp", 680_000m, 8m, 4m, 6, 10000, "3397007297", "Kệ G1-01", 12m, 430_000m, 2),
        new("PT-WIP-DEN22", "Lưỡi gạt mưa cao su Denso Hybrid 22/16 inch", "Ngoại thất & Đèn", "Cặp", 550_000m, 8m, 4m, 6, 10000, "DU-055L", "Kệ G1-02", 10m, 350_000m, 0),
        new("PT-LGT-OSR11", "Bóng đèn pha LED Osram Night Breaker H11 (Cặp)", "Ngoại thất & Đèn", "Cặp", 1_890_000m, 10m, 2m, 12, 20000, "64211DWNNB", "Kệ G2-01", 6m, 1_290_000m, 3),
        new("PT-LGT-OSR07", "Bóng đèn Xenon Osram D3S 4300K chính hãng", "Ngoại thất & Đèn", "Cái", 1_650_000m, 10m, 2m, 12, 20000, "66340HBI", "Kệ G2-02", 5m, 1_120_000m, 3)
    ];

    public static Part CreatePartFromSpec(PartSeedSpec spec) => Part.Create(
        spec.Sku,
        spec.Name,
        spec.Category,
        spec.Unit,
        spec.SellPrice,
        spec.VatRate,
        spec.MinStock,
        spec.WarrantyMonths,
        spec.WarrantyKm,
        spec.OemCode,
        spec.ShelfLocation);
}
