using System.Globalization;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Domain.Enums;
using Microsoft.Extensions.Options;
using QRCoder;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GarageFlow.Infrastructure.Pdf;

public sealed class QuestPdfDocumentService(IOptions<PdfOptions> options) : IRepairOrderPdfService
{
    private const string FontFamilyName = "Roboto";
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly object InitLock = new();
    private static bool _initialized;

    public static void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        lock (InitLock)
        {
            if (_initialized)
            {
                return;
            }

            // AI-RULE-10: Community License & embedded Vietnamese TTF fonts (no OS font dependency)
            QuestPDF.Settings.License = LicenseType.Community;

            string fontsDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts");
            RegisterFontFile(Path.Combine(fontsDir, "Roboto-Regular.ttf"));
            RegisterFontFile(Path.Combine(fontsDir, "Roboto-Bold.ttf"));

            _initialized = true;
        }
    }

    private static void RegisterFontFile(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"Không tìm thấy file font tiếng Việt bắt buộc tại '{path}'.", path);
        }

        using var stream = File.OpenRead(path);
        FontManager.RegisterFont(stream);
    }

    public PdfDocumentResult GenerateQuotePdf(QuotePdfModel model)
    {
        EnsureInitialized();
        var cfg = options.Value;
        string baseUrl = cfg.FrontendBaseUrl.TrimEnd('/');
        string magicLinkUrl = model.MagicLinkPath.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? model.MagicLinkPath
            : $"{baseUrl}{(model.MagicLinkPath.StartsWith('/') ? string.Empty : "/")}{model.MagicLinkPath}";

        byte[] qrPng = GenerateQrCodePng(magicLinkUrl);
        string title = model.IsSupplemental
            ? $"BÁO GIÁ PHÁT SINH (V{model.RevisionNumber})"
            : $"BÁO GIÁ KHÁM XE & SỬA CHỮA (V{model.RevisionNumber})";

        byte[] content = Document.Create(container =>
        {
            container.Page(page =>
            {
                ConfigureA4Page(page);

                page.Header().Element(h => ComposeHeader(h, cfg, title, $"Số RO: {model.RoNumber}", model.GeneratedAt));

                page.Content().Column(col =>
                {
                    col.Spacing(10);

                    // Thông tin khách hàng & xe
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Border(0.75f).BorderColor("#CBD5E1").Padding(8).Column(left =>
                        {
                            left.Spacing(3);
                            left.Item().Text("THÔNG TIN KHÁCH HÀNG").Bold().FontSize(9).FontColor("#0F172A");
                            left.Item().Text($"Khách hàng: {model.CustomerName}");
                            left.Item().Text($"Điện thoại: {model.CustomerPhone}");
                            if (!string.IsNullOrWhiteSpace(model.CustomerAddress))
                                left.Item().Text($"Địa chỉ: {model.CustomerAddress}");
                            left.Item().Text($"Cố vấn dịch vụ: {model.ServiceAdvisorName}");
                        });

                        row.ConstantItem(10);

                        row.RelativeItem().Border(0.75f).BorderColor("#CBD5E1").Padding(8).Column(right =>
                        {
                            right.Spacing(3);
                            right.Item().Text("THÔNG TIN XE TIẾP NHẬN").Bold().FontSize(9).FontColor("#0F172A");
                            right.Item().Text(t =>
                            {
                                t.Span("Biển số: ");
                                t.Span(model.DisplayPlate).Bold().FontColor("#1D4ED8");
                            });
                            right.Item().Text($"Dòng xe: {model.VehicleBrandModel}" + (model.ModelYear.HasValue ? $" ({model.ModelYear})" : ""));
                            if (!string.IsNullOrWhiteSpace(model.Vin))
                                right.Item().Text($"Số khung (VIN): {model.Vin}");
                            right.Item().Text($"ODO tiếp nhận: {model.IntakeOdo:N0} km | Nhiên liệu: {model.FuelLevelPercent}%");
                        });
                    });

                    // Triệu chứng & Chẩn đoán
                    col.Item().Background("#F8FAFC").Border(0.75f).BorderColor("#E2E8F0").Padding(8).Column(diag =>
                    {
                        diag.Spacing(2);
                        diag.Item().Text($"Triệu chứng khách báo: {model.CustomerSymptoms}");
                        if (!string.IsNullOrWhiteSpace(model.DiagnosticSummary))
                            diag.Item().Text($"Kết luận chẩn đoán DVI: {model.DiagnosticSummary}").Bold();
                        if (model.ExpiresAt.HasValue)
                            diag.Item().Text($"Hiệu lực báo giá đến: {FormatDateTime(model.ExpiresAt.Value)}").FontColor("#B45309");
                    });

                    // Bảng hạng mục DVI phân màu
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(26);   // STT
                            columns.ConstantColumn(58);   // Mức DVI
                            columns.RelativeColumn(3.2f); // Hạng mục
                            columns.ConstantColumn(36);   // ĐVT
                            columns.ConstantColumn(34);   // SL
                            columns.ConstantColumn(68);   // Đơn giá
                            columns.ConstantColumn(44);   // CK %
                            columns.ConstantColumn(38);   // VAT %
                            columns.ConstantColumn(78);   // Thành tiền
                        });

                        table.Header(header =>
                        {
                            string[] headers = ["STT", "Mức DVI", "Hạng mục sửa chữa / Phụ tùng", "ĐVT", "SL", "Đơn giá", "CK (%)", "VAT", "Thành tiền"];
                            for (int i = 0; i < headers.Length; i++)
                            {
                                var cell = header.Cell().Background("#1E293B").Padding(5);
                                if (i >= 4) cell = cell.AlignRight();
                                cell.Text(headers[i]).Bold().FontSize(8.5f).FontColor("#FFFFFF");
                            }
                        });

                        int idx = 1;
                        foreach (var line in model.Lines)
                        {
                            var (riskLabel, riskBg, riskFg) = GetDviRiskStyle(line.DviRiskLevel);

                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(idx.ToString()).FontSize(8.5f);

                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4)
                                .Background(riskBg).AlignCenter().AlignMiddle()
                                .Text(riskLabel).Bold().FontSize(7.5f).FontColor(riskFg);

                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Column(itemCol =>
                            {
                                itemCol.Item().Text(t =>
                                {
                                    t.Span($"[{line.ItemCode}] {line.ItemName}").Bold().FontSize(8.5f);
                                    if (line.IsMandatory)
                                        t.Span(" (Bắt buộc)").Bold().FontSize(8f).FontColor("#DC2626");
                                });
                                if (!string.IsNullOrWhiteSpace(line.DviFindingNote))
                                    itemCol.Item().Text($"Ghi chú DVI: {line.DviFindingNote}").FontSize(7.5f).FontColor("#475569");
                                if (line.WarrantyMonths > 0 || line.WarrantyKm > 0)
                                    itemCol.Item().Text($"Bảo hành: {line.WarrantyMonths} tháng / {line.WarrantyKm:N0} km").FontSize(7.5f).FontColor("#0369A1");
                            });

                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(line.Unit).FontSize(8.5f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text(FormatQty(line.Quantity)).FontSize(8.5f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text(FormatVnd(line.UnitPriceSnapshot)).FontSize(8.5f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text($"{line.DiscountPercent:0.##}%").FontSize(8.5f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text($"{line.VatRate:0.##}%").FontSize(8.5f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text(FormatVnd(line.TotalAmount)).Bold().FontSize(8.5f);

                            idx++;
                        }
                    });

                    // QR Magic Link + Bảng tổng tiền
                    col.Item().Row(row =>
                    {
                        row.RelativeItem(1.35f).Border(0.75f).BorderColor("#CBD5E1").Padding(8).Row(qrRow =>
                        {
                            qrRow.ConstantItem(82).Image(qrPng).FitArea();
                            qrRow.ConstantItem(10);
                            qrRow.RelativeItem().Column(qrText =>
                            {
                                qrText.Spacing(3);
                                qrText.Item().Text("DUYỆT BÁO GIÁ TRỰC TUYẾN (DVI PORTAL)").Bold().FontSize(9).FontColor("#1D4ED8");
                                qrText.Item().Text("Quét mã QR bằng điện thoại để xem ảnh/video khám xe thực tế và xác nhận duyệt hạng mục sửa chữa:").FontSize(8);
                                qrText.Item().Text(magicLinkUrl).FontSize(7.5f).FontColor("#0F172A");
                            });
                        });

                        row.ConstantItem(12);

                        row.RelativeItem(1f).Border(0.75f).BorderColor("#1E293B").Padding(8).Column(sum =>
                        {
                            sum.Spacing(4);
                            ComposeSummaryRow(sum, "Tổng tiền hàng (chưa VAT):", FormatVnd(model.SubtotalAmount));
                            ComposeSummaryRow(sum, $"Chiết khấu đơn ({model.OrderDiscountPercent:0.##}%):", $"-{FormatVnd(model.OrderDiscountAmount)}");
                            ComposeSummaryRow(sum, "Tổng chiết khấu:", $"-{FormatVnd(model.TotalDiscountAmount)}");
                            ComposeSummaryRow(sum, "Thuế GTGT (VAT):", FormatVnd(model.VatAmount));
                            sum.Item().LineHorizontal(1).LineColor("#1E293B");
                            sum.Item().Row(r =>
                            {
                                r.RelativeItem().Text("TỔNG CỘNG THANH TOÁN:").Bold().FontSize(10).FontColor("#0F172A");
                                r.AutoItem().Text(FormatVnd(model.GrandTotalAmount)).Bold().FontSize(11).FontColor("#DC2626");
                            });
                        });
                    });
                });

                page.Footer().Element(ComposeFooter);
            });
        }).GeneratePdf();

        return new PdfDocumentResult(content, $"{model.RoNumber}-quote-v{model.RevisionNumber}.pdf");
    }

    public PdfDocumentResult GenerateJobCardPdf(JobCardPdfModel model)
    {
        EnsureInitialized();
        var cfg = options.Value;

        // AI-RULE-06: Job Card PDF NEVER contains unit prices, discounts, VAT, totals, or costs.
        byte[] content = Document.Create(container =>
        {
            container.Page(page =>
            {
                ConfigureA4Page(page);

                page.Header().Element(h => ComposeHeader(h, cfg, "PHIẾU GIAO VIỆC KỸ THUẬT (JOB CARD)", $"Số RO: {model.RoNumber}", model.GeneratedAt));

                page.Content().Column(col =>
                {
                    col.Spacing(10);

                    // Banner Biển số lớn + Cầu nâng
                    col.Item().Background("#0F172A").Padding(10).Row(banner =>
                    {
                        banner.RelativeItem().Column(left =>
                        {
                            left.Item().Text("BIỂN SỐ XE").FontSize(8).FontColor("#94A3B8");
                            left.Item().Text(model.DisplayPlate).Bold().FontSize(22).FontColor("#FFFFFF");
                            left.Item().Text($"{model.VehicleBrandModel}" +
                                (model.ModelYear.HasValue ? $" | Đời {model.ModelYear}" : "") +
                                (!string.IsNullOrWhiteSpace(model.Color) ? $" | Màu: {model.Color}" : ""))
                                .FontSize(9.5f).FontColor("#E2E8F0");
                        });

                        banner.ConstantItem(200).AlignRight().Column(right =>
                        {
                            right.Item().AlignRight().Text("CẦU NÂNG / KHU VỰC").FontSize(8).FontColor("#94A3B8");
                            right.Item().AlignRight().Text(model.ServiceBayName ?? "Chưa gán cầu nâng").Bold().FontSize(13).FontColor("#FACC15");
                            right.Item().AlignRight().Text($"ODO: {model.IntakeOdo:N0} km | Nhiên liệu: {model.FuelLevelPercent}%").FontSize(8.5f).FontColor("#E2E8F0");
                            right.Item().AlignRight().Text($"CVDV: {model.ServiceAdvisorName}").FontSize(8.5f).FontColor("#CBD5E1");
                        });
                    });

                    // Triệu chứng & Chẩn đoán kỹ thuật
                    col.Item().Border(0.75f).BorderColor("#CBD5E1").Padding(8).Column(info =>
                    {
                        info.Spacing(3);
                        info.Item().Text("THÔNG TIN TIẾP NHẬN & CHẨN ĐOÁN").Bold().FontSize(9);
                        info.Item().Text($"Triệu chứng khách báo: {model.CustomerSymptoms}");
                        if (!string.IsNullOrWhiteSpace(model.DiagnosticSummary))
                            info.Item().Text($"Chẩn đoán kỹ thuật: {model.DiagnosticSummary}");
                        if (!string.IsNullOrWhiteSpace(model.ExteriorConditionNote))
                            info.Item().Text($"Tình trạng ngoại thất: {model.ExteriorConditionNote}");
                        if (!string.IsNullOrWhiteSpace(model.PersonalBelongingsNote))
                            info.Item().Text($"Tài sản trên xe: {model.PersonalBelongingsNote}");
                    });

                    // Bảng 1: Phụ tùng cần lĩnh (chỉ SKU, Tên, Vị trí kệ, Số lượng — KHÔNG CÓ GIÁ)
                    col.Item().Text("1. DANH SÁCH PHỤ TÙNG CẦN LĨNH TỪ KHO").Bold().FontSize(10).FontColor("#0F172A");
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(26);   // STT
                            columns.ConstantColumn(80);   // Mã SKU
                            columns.RelativeColumn(2.6f); // Tên phụ tùng
                            columns.ConstantColumn(82);   // Vị trí kệ
                            columns.ConstantColumn(40);   // ĐVT
                            columns.ConstantColumn(46);   // Yêu cầu
                            columns.ConstantColumn(46);   // Đã xuất
                            columns.ConstantColumn(74);   // Trạng thái
                        });

                        table.Header(header =>
                        {
                            string[] headers = ["STT", "Mã SKU", "Tên phụ tùng / Vật tư", "Vị trí kệ", "ĐVT", "SL cần", "Đã xuất", "Trạng thái"];
                            for (int i = 0; i < headers.Length; i++)
                            {
                                var cell = header.Cell().Background("#1E293B").Padding(5);
                                if (i is 5 or 6) cell = cell.AlignRight();
                                cell.Text(headers[i]).Bold().FontSize(8.5f).FontColor("#FFFFFF");
                            }
                        });

                        if (model.PartsToPick.Count == 0)
                        {
                            table.Cell().ColumnSpan(8).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(6)
                                .Text("Không có phụ tùng thay thế cho lệnh sửa chữa này.").Italic().FontColor("#64748B");
                        }
                        else
                        {
                            int idx = 1;
                            foreach (var part in model.PartsToPick)
                            {
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(idx.ToString()).FontSize(8.5f);
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(part.ItemCode).Bold().FontSize(8.5f);
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(part.ItemName).FontSize(8.5f);
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(part.ShelfLocation ?? "—").Bold().FontSize(8.5f).FontColor("#1D4ED8");
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(part.Unit).FontSize(8.5f);
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text(FormatQty(part.Quantity)).FontSize(8.5f);
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text(FormatQty(part.IssuedQty)).FontSize(8.5f);
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(TranslateFulfillmentStatus(part.FulfillmentStatus)).FontSize(8f);
                                idx++;
                            }
                        }
                    });

                    // Bảng 2: Công việc kỹ thuật & ô tích QC
                    col.Item().Text("2. DANH SÁCH ĐẦU VIỆC KỸ THUẬT & NGHIỆM THU QC").Bold().FontSize(10).FontColor("#0F172A");
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(26);   // STT
                            columns.ConstantColumn(65);   // Mã CV
                            columns.RelativeColumn(2.8f); // Nội dung công việc
                            columns.ConstantColumn(95);   // KTV phụ trách
                            columns.ConstantColumn(72);   // Tiến độ
                            columns.ConstantColumn(58);   // Tích QC
                        });

                        table.Header(header =>
                        {
                            string[] headers = ["STT", "Mã CV", "Nội dung công việc & Ghi chú kỹ thuật", "Kỹ thuật viên", "Tiến độ", "Đạt QC"];
                            foreach (string h in headers)
                            {
                                header.Cell().Background("#1E293B").Padding(5).Text(h).Bold().FontSize(8.5f).FontColor("#FFFFFF");
                            }
                        });

                        if (model.LaborTasks.Count == 0)
                        {
                            table.Cell().ColumnSpan(6).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(6)
                                .Text("Chưa có đầu việc kỹ thuật được duyệt.").Italic().FontColor("#64748B");
                        }
                        else
                        {
                            int idx = 1;
                            foreach (var task in model.LaborTasks)
                            {
                                var (riskLabel, riskBg, riskFg) = GetDviRiskStyle(task.DviRiskLevel);

                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(idx.ToString()).FontSize(8.5f);
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(task.ItemCode).FontSize(8.5f);
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Column(c =>
                                {
                                    c.Item().Text(t =>
                                    {
                                        t.Span($"[{riskLabel}] ").Bold().FontSize(8f).FontColor(riskFg).BackgroundColor(riskBg);
                                        t.Span(task.ItemName).Bold().FontSize(8.5f);
                                        if (task.IsWarrantyRework)
                                            t.Span(" (Bảo hành sửa lại)").FontSize(8f).FontColor("#DC2626");
                                    });
                                    if (!string.IsNullOrWhiteSpace(task.DviFindingNote))
                                        c.Item().Text($"Lưu ý kỹ thuật: {task.DviFindingNote}").FontSize(7.5f).FontColor("#475569");
                                });
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(task.TechnicianName ?? "Chưa phân công").FontSize(8.5f);
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(TranslateLaborStatus(task.LaborTaskStatus)).FontSize(8f);
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignCenter().AlignMiddle()
                                    .Text(task.LaborTaskStatus == LaborTaskStatus.QcVerified ? "[X] Đạt" : "[  ] Đạt")
                                    .Bold().FontSize(8.5f);
                                idx++;
                            }
                        }
                    });

                    // Chữ ký KTV & QC
                    col.Item().PaddingTop(14).Row(sig =>
                    {
                        sig.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().AlignCenter().Text("KỸ THUẬT VIÊN THỰC HIỆN").Bold().FontSize(9);
                            c.Item().AlignCenter().Text("(Ký và ghi rõ họ tên)").FontSize(8).FontColor("#64748B");
                        });
                        sig.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().AlignCenter().Text("KIỂM TRA CHẤT LƯỢNG (QC)").Bold().FontSize(9);
                            c.Item().AlignCenter().Text("(Ký và xác nhận bàn giao)").FontSize(8).FontColor("#64748B");
                        });
                        sig.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().AlignCenter().Text("THỦ KHO PHỤ TÙNG").Bold().FontSize(9);
                            c.Item().AlignCenter().Text("(Xác nhận xuất đủ vật tư)").FontSize(8).FontColor("#64748B");
                        });
                    });
                });

                page.Footer().Element(ComposeFooter);
            });
        }).GeneratePdf();

        return new PdfDocumentResult(content, $"{model.RoNumber}-job-card.pdf");
    }

    public PdfDocumentResult GenerateInvoicePdf(InvoicePdfModel model)
    {
        EnsureInitialized();
        var cfg = options.Value;

        byte[] content = Document.Create(container =>
        {
            container.Page(page =>
            {
                ConfigureA4Page(page);

                page.Header().Element(h => ComposeHeader(
                    h,
                    cfg,
                    "HÓA ĐƠN QUYẾT TOÁN & PHIẾU BẢO HÀNH",
                    $"Số HĐ: {model.InvoiceNumber} | RO: {model.RoNumber}",
                    model.IssuedAt));

                page.Content().Column(col =>
                {
                    col.Spacing(10);

                    // Thông tin khách hàng & xe
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Border(0.75f).BorderColor("#CBD5E1").Padding(8).Column(left =>
                        {
                            left.Spacing(3);
                            left.Item().Text("KHÁCH HÀNG THANH TOÁN").Bold().FontSize(9);
                            left.Item().Text($"Khách hàng: {model.CustomerName}");
                            left.Item().Text($"Điện thoại: {model.CustomerPhone}");
                            if (!string.IsNullOrWhiteSpace(model.CustomerTaxCode))
                                left.Item().Text($"Mã số thuế: {model.CustomerTaxCode}");
                            if (!string.IsNullOrWhiteSpace(model.CustomerAddress))
                                left.Item().Text($"Địa chỉ: {model.CustomerAddress}");
                        });

                        row.ConstantItem(10);

                        row.RelativeItem().Border(0.75f).BorderColor("#CBD5E1").Padding(8).Column(right =>
                        {
                            right.Spacing(3);
                            right.Item().Text("XE & LỊCH BẢO DƯỠNG KẾ TIẾP").Bold().FontSize(9);
                            right.Item().Text(t =>
                            {
                                t.Span("Biển số: ");
                                t.Span(model.DisplayPlate).Bold().FontColor("#1D4ED8");
                                t.Span($" — {model.VehicleBrandModel}");
                            });
                            if (!string.IsNullOrWhiteSpace(model.Vin))
                                right.Item().Text($"VIN: {model.Vin}");
                            right.Item().Text($"ODO lúc quyết toán: {model.IntakeOdo:N0} km");
                            if (model.NextMaintenanceDueDate.HasValue || model.NextMaintenanceOdo.HasValue)
                            {
                                right.Item().Text($"Nhắc bảo dưỡng kỳ tới: {model.NextMaintenanceDueDate?.ToString("dd/MM/yyyy") ?? "—"} hoặc {model.NextMaintenanceOdo?.ToString("N0", ViCulture) ?? "—"} km")
                                    .Bold().FontColor("#0369A1");
                            }
                        });
                    });

                    // Bảng chi tiết hạng mục nghiệm thu
                    col.Item().Text("1. CHI TIẾT HẠNG MỤC NGHIỆM THU & BẢO HÀNH").Bold().FontSize(9.5f);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(24);
                            columns.RelativeColumn(2.8f);
                            columns.ConstantColumn(34);
                            columns.ConstantColumn(32);
                            columns.ConstantColumn(64);
                            columns.ConstantColumn(40);
                            columns.ConstantColumn(34);
                            columns.ConstantColumn(74);
                            columns.ConstantColumn(78);
                        });

                        table.Header(header =>
                        {
                            string[] headers = ["STT", "Hạng mục / Phụ tùng", "ĐVT", "SL", "Đơn giá", "CK", "VAT", "Thành tiền", "Bảo hành"];
                            for (int i = 0; i < headers.Length; i++)
                            {
                                var cell = header.Cell().Background("#1E293B").Padding(4);
                                if (i is >= 3 and <= 7) cell = cell.AlignRight();
                                cell.Text(headers[i]).Bold().FontSize(8f).FontColor("#FFFFFF");
                            }
                        });

                        int idx = 1;
                        foreach (var line in model.Lines)
                        {
                            string warrantyText = line.WarrantyMonths > 0 || line.WarrantyKm > 0
                                ? $"{line.WarrantyMonths}T / {line.WarrantyKm:N0}km" +
                                  (line.WarrantyExpiresAt.HasValue ? $"\n(đến {line.WarrantyExpiresAt:dd/MM/yyyy})" : "")
                                : "Không";

                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(idx.ToString()).FontSize(8f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4)
                                .Text($"[{line.ItemCode}] {line.ItemName}").FontSize(8f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(line.Unit).FontSize(8f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text(FormatQty(line.Quantity)).FontSize(8f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text(FormatVnd(line.UnitPriceSnapshot)).FontSize(8f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text($"{line.DiscountPercent:0.##}%").FontSize(8f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text($"{line.VatRate:0.##}%").FontSize(8f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text(FormatVnd(line.TotalAmount)).Bold().FontSize(8f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(warrantyText).FontSize(7.5f).FontColor("#0369A1");
                            idx++;
                        }
                    });

                    // Bảng kê nguồn tiền Split Payment & Tổng hợp thanh toán
                    col.Item().Row(row =>
                    {
                        row.RelativeItem(1.35f).Column(payCol =>
                        {
                            payCol.Spacing(4);
                            payCol.Item().Text("2. BẢNG KÊ NGUỒN TIỀN QUYẾT TOÁN (SPLIT PAYMENT)").Bold().FontSize(9.5f);
                            payCol.Item().Table(payTable =>
                            {
                                payTable.ColumnsDefinition(c =>
                                {
                                    c.RelativeColumn(1.4f);
                                    c.ConstantColumn(82);
                                    c.ConstantColumn(78);
                                    c.ConstantColumn(80);
                                });

                                payTable.Header(h =>
                                {
                                    h.Cell().Background("#334155").Padding(4).Text("Bên thanh toán").Bold().FontSize(8f).FontColor("#FFFFFF");
                                    h.Cell().Background("#334155").Padding(4).Text("Hình thức").Bold().FontSize(8f).FontColor("#FFFFFF");
                                    h.Cell().Background("#334155").Padding(4).AlignRight().Text("Số tiền").Bold().FontSize(8f).FontColor("#FFFFFF");
                                    h.Cell().Background("#334155").Padding(4).Text("Mã tham chiếu / Hạn").Bold().FontSize(8f).FontColor("#FFFFFF");
                                });

                                foreach (var alloc in model.PaymentAllocations)
                                {
                                    string refText = alloc.ArNumber is not null
                                        ? $"{alloc.ArNumber}\nHạn: {alloc.ArDueDate:dd/MM/yyyy}"
                                        : (alloc.TransactionRef ?? "Đã thu đủ");

                                    payTable.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(alloc.PayerName).FontSize(8f);
                                    payTable.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(TranslatePaymentMethod(alloc.PaymentMethod)).FontSize(8f);
                                    payTable.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text(FormatVnd(alloc.Amount)).Bold().FontSize(8f);
                                    payTable.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(refText).FontSize(7.5f);
                                }
                            });
                        });

                        row.ConstantItem(12);

                        row.RelativeItem(1f).Border(0.75f).BorderColor("#1E293B").Padding(8).Column(sum =>
                        {
                            sum.Spacing(4);
                            ComposeSummaryRow(sum, "Tổng tiền hàng (chưa VAT):", FormatVnd(model.SubtotalExclVat));
                            ComposeSummaryRow(sum, "Tổng chiết khấu:", $"-{FormatVnd(model.DiscountTotal)}");
                            ComposeSummaryRow(sum, "Doanh thu trước VAT:", FormatVnd(model.NetRevenueExclVat));
                            ComposeSummaryRow(sum, "Thuế GTGT (VAT):", FormatVnd(model.VatTotal));
                            if (model.ClaimAdjustmentAmount > 0m)
                                ComposeSummaryRow(sum, "Giảm trừ chế tài BH:", $"-{FormatVnd(model.ClaimAdjustmentAmount)}");
                            sum.Item().LineHorizontal(1).LineColor("#1E293B");
                            sum.Item().Row(r =>
                            {
                                r.RelativeItem().Text("TỔNG THANH TOÁN:").Bold().FontSize(10).FontColor("#0F172A");
                                r.AutoItem().Text(FormatVnd(model.GrandTotalInclVat)).Bold().FontSize(11).FontColor("#DC2626");
                            });
                        });
                    });

                    // Chữ ký xác nhận
                    col.Item().PaddingTop(14).Row(sig =>
                    {
                        sig.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().AlignCenter().Text("KHÁCH HÀNG / NGƯỜI NHẬN XE").Bold().FontSize(9);
                            c.Item().AlignCenter().Text("(Đã kiểm tra xe & nhận phiếu bảo hành)").FontSize(8).FontColor("#64748B");
                        });
                        sig.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().AlignCenter().Text("NGƯỜI LẬP HÓA ĐƠN").Bold().FontSize(9);
                            c.Item().AlignCenter().PaddingTop(24).Text(model.IssuedByName).Bold().FontSize(8.5f);
                        });
                    });
                });

                page.Footer().Element(ComposeFooter);
            });
        }).GeneratePdf();

        return new PdfDocumentResult(content, $"{model.InvoiceNumber}-invoice.pdf");
    }

    private static void ConfigureA4Page(PageDescriptor page)
    {
        page.Size(PageSizes.A4);
        page.Margin(24);
        page.PageColor(Colors.White);
        page.DefaultTextStyle(x => x.FontFamily(FontFamilyName).FontSize(9f).FontColor("#1E293B"));
    }

    private static void ComposeHeader(
        IContainer container,
        PdfOptions cfg,
        string documentTitle,
        string documentCode,
        DateTimeOffset timestamp)
    {
        container.PaddingBottom(8).BorderBottom(1.25f).BorderColor("#1E293B").Row(row =>
        {
            row.RelativeItem().Column(left =>
            {
                left.Item().Text(cfg.GarageName).Bold().FontSize(12).FontColor("#0F172A");
                left.Item().Text($"Địa chỉ: {cfg.GarageAddress}").FontSize(8).FontColor("#475569");
                left.Item().Text($"ĐT: {cfg.GaragePhone} | MST: {cfg.GarageTaxCode}").FontSize(8).FontColor("#475569");
            });

            row.ConstantItem(220).AlignRight().Column(right =>
            {
                right.Item().AlignRight().Text(documentTitle).Bold().FontSize(11).FontColor("#1D4ED8");
                right.Item().AlignRight().Text(documentCode).Bold().FontSize(9.5f).FontColor("#0F172A");
                right.Item().AlignRight().Text($"Ngày lập: {FormatDateTime(timestamp)}").FontSize(8).FontColor("#475569");
            });
        });
    }

    private static void ComposeFooter(IContainer container)
    {
        container.PaddingTop(6).BorderTop(0.5f).BorderColor("#CBD5E1").Row(row =>
        {
            row.RelativeItem().Text("GarageFlow ERP — Hệ thống Quản lý Xưởng Dịch vụ Ô tô Chuyên nghiệp").FontSize(7.5f).FontColor("#64748B");
            row.AutoItem().Text(text =>
            {
                text.DefaultTextStyle(s => s.FontSize(7.5f).FontColor("#64748B"));
                text.Span("Trang ");
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        });
    }

    private static void ComposeSummaryRow(ColumnDescriptor col, string label, string value)
    {
        col.Item().Row(r =>
        {
            r.RelativeItem().Text(label).FontSize(8.5f).FontColor("#475569");
            r.AutoItem().Text(value).FontSize(8.5f).FontColor("#0F172A");
        });
    }

    private static byte[] GenerateQrCodePng(string url)
    {
        using var qrGenerator = new QRCodeGenerator();
        using var qrData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(qrData);
        return qrCode.GetGraphic(6);
    }

    private static (string Label, string Bg, string Fg) GetDviRiskStyle(DviRiskLevel level) => level switch
    {
        DviRiskLevel.Red => ("NGUY HIỂM", "#FEE2E2", "#B91C1C"),
        DviRiskLevel.Yellow => ("LƯU Ý", "#FEF3C7", "#B45309"),
        DviRiskLevel.Green => ("ĐẠT CHUẨN", "#DCFCE7", "#15803D"),
        _ => ("KHÁC", "#F1F5F9", "#334155")
    };

    private static string TranslateFulfillmentStatus(FulfillmentStatus status) => status switch
    {
        FulfillmentStatus.Reserved => "Đã giữ chỗ",
        FulfillmentStatus.Shortage => "Thiếu tồn kho",
        FulfillmentStatus.OrderedBuyIn => "Chờ mua ngoài",
        FulfillmentStatus.Issued => "Đã xuất kho",
        FulfillmentStatus.ReceivedBuyIn => "Đã nhận hàng",
        FulfillmentStatus.ReturnPending => "Chờ hoàn kho",
        _ => status.ToString()
    };

    private static string TranslateLaborStatus(LaborTaskStatus status) => status switch
    {
        LaborTaskStatus.Assigned => "Đã phân công",
        LaborTaskStatus.InProgress => "Đang làm",
        LaborTaskStatus.Completed => "Hoàn thành",
        LaborTaskStatus.QcVerified => "Đã đạt QC",
        LaborTaskStatus.Rework => "Làm lại (QC)",
        _ => status.ToString()
    };

    private static string TranslatePaymentMethod(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "Tiền mặt",
        PaymentMethod.BankTransfer => "Chuyển khoản",
        PaymentMethod.Card => "Thẻ POS",
        PaymentMethod.ReceivableCredit => "Ghi nợ (AR)",
        _ => method.ToString()
    };

    private static string FormatVnd(decimal amount) => $"{amount.ToString("N0", ViCulture)} đ";
    private static string FormatQty(decimal qty) => qty % 1m == 0m ? qty.ToString("N0", ViCulture) : qty.ToString("N2", ViCulture);
    private static string FormatDateTime(DateTimeOffset dt) => dt.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm");
}
