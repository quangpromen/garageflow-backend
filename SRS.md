# SOFTWARE REQUIREMENTS SPECIFICATION (SRS)
# DỰ ÁN: GARAGEFLOW ERP - VERTICAL ERP CHO GARA SỬA CHỮA & BẢO DƯỠNG Ô TÔ

| Thuộc tính | Giá trị |
| :--- | :--- |
| **Mã dự án** | `GARAGEFLOW-ERP` |
| **Phiên bản tài liệu** | `1.2.0 (Polyrepo Architecture - Verified UTF-8 Baseline)` |
| **Trạng thái** | **ĐÃ PHÊ DUYỆT KIẾN TRÚC (SINGLE SOURCE OF TRUTH)** |
| **Mô hình mã nguồn** | **Polyrepo (2 Git Repositories độc lập: `garageflow-backend` & `garageflow-frontend`)** |
| **Đối tượng đọc** | Chủ dự án (Human Review / Portfolio) & AI Coding Agents |
| **Thực thể trung tâm** | **Lệnh sửa chữa (`RepairOrder` - RO)** |

---

## 1. QUYẾT ĐỊNH CÔNG NGHỆ ĐÃ CHỐT & HỢP ĐỒNG TUÂN THỦ CHO AI

### 1.1. Tech Stack Cố định (Locked Technology Stack)
Mọi lập trình viên và AI Agent tham gia viết mã nguồn **BẮT BUỘC** sử dụng đúng bộ công nghệ đã chốt dưới đây, không tự ý thay đổi thư viện, kiến trúc hoặc phiên bản nền tảng:

- **Backend Runtime & Framework:** C# 12 / **ASP.NET Core Web API trên `.NET 8 LTS` (`net8.0`)** - sử dụng RESTful Controllers và Swagger/OpenAPI.
- **Kiến trúc Backend:** **Clean Architecture 4 Projects** (`GarageFlow.Domain`, `GarageFlow.Application`, `GarageFlow.Infrastructure`, `GarageFlow.Api`) kết hợp **CQRS** (`MediatR` + `FluentValidation`).
- **Database & ORM:** **PostgreSQL 16** + **Entity Framework Core 8** (`Npgsql.EntityFrameworkCore.PostgreSQL` + `EFCore.NamingConventions` cấu hình `UseSnakeCaseNamingConvention()`).
- **Concurrency Control:** Cột hệ thống **`xmin`** của PostgreSQL thông qua thuộc tính `public uint Version { get; private set; }` và cấu hình EF Core `.Property(x => x.Version).IsRowVersion()`.
- **Real-time Engine:** **ASP.NET Core SignalR** (`/hubs/workshop`) phân tách kênh nhận theo `Role Group` và `User Group`.
- **Background Jobs:** **Hangfire** (`Hangfire.PostgreSql`) lưu trữ trên cùng PostgreSQL (schema `hangfire`), bật giao diện quản trị `/hangfire` hỗ trợ bấm kích hoạt job tức thì khi trình diễn Demo.
- **Object Storage:** **MinIO** (chạy trong Docker ở môi trường local) / **Cloudflare R2** (môi trường cloud) giao tiếp chuẩn S3 qua `AWSSDK.S3` với cơ chế Presigned URL.
- **PDF Engine:** **QuestPDF** (`LicenseType.Community`) nhúng trực tiếp bộ font chữ Unicode tiếng Việt (`Roboto-Regular.ttf`, `Roboto-Bold.ttf`) trong thư mục tài nguyên để hiển thị chính xác 100% dấu tiếng Việt bên trong Linux Docker container.
- **Automated Testing:** **xUnit** + **FluentAssertions** + **Testcontainers.PostgreSql** + `Microsoft.AspNetCore.Mvc.Testing`.
- **Frontend Stack (Phương án A):** **Unified Web SPA** xây dựng bằng **React 19 + TypeScript + Vite + Tailwind CSS + shadcn/ui + TanStack Query v5 + `@microsoft/signalr`**, sử dụng **Route-level Code Splitting (`React.lazy`)** để tách riêng 2 bundle tải độc lập:
  1. **Internal ERP App (`/app/*`):** Bundle quản trị xưởng đa vai trò trên Desktop/Tablet (tích hợp màn hình **1-Click Demo Login**).
  2. **DVI Customer Approval Portal (`/quote/:token`):** Bundle Mobile-first siêu nhẹ cho khách hàng mở bằng 4G xem ảnh khám xe và bấm duyệt báo giá không cần đăng nhập (không phải tải mã nguồn quản trị ERP).
- **Mô hình Quản lý Mã nguồn & Triển khai (Polyrepo - Hướng 3):** Tách bạch thành **2 Git Repositories hoàn toàn độc lập** đặt tại `E:\Code\garageflow`:
  1. **`garageflow-backend`:** Chứa toàn bộ `.NET 8` Solution, Automated Tests, `Dockerfile` và `docker-compose.yml` riêng (`postgres:16-alpine` + `minio` + `minio-init` + `garageflow-api`) chạy độc lập 100% ở cổng `5000`.
  2. **`garageflow-frontend`:** Chứa toàn bộ ứng dụng React TypeScript, `.env.example`, `Dockerfile` (Nginx SPA) và `docker-compose.yml` riêng chạy độc lập ở cổng `5173` (dev) / `3000` (Docker), giao tiếp với Backend qua biến môi trường `VITE_API_BASE_URL` và `VITE_SIGNALR_HUB_URL`.

---

### 1.2. 13 Quy tắc Bất biến dành cho AI Agent (`AI EXECUTION GUARDRAILS`)

> [!CAUTION]
> **CHỈ THỊ BẮT BUỘC CHO AI CODING AGENT:** Khi triển khai bất kỳ Phase nào, AI phải đọc kỹ và tuân thủ tuyệt đối 13 quy tắc dưới đây. Vi phạm bất kỳ quy tắc nào đều bị coi là lỗi kiến trúc nghiêm trọng.

1. **`AI-RULE-01` (Zero Anemic Domain Model):** Cấm khai báo `public set` cho các thuộc tính trạng thái, số lượng tồn kho và chỉ số tài chính trên Entity (`RepairOrder.Status`, `Part.OnHandQty`, `Part.ReservedQty`, `Part.WeightedAvgCost`, `Invoice.NetProfitSnapshot`). Mọi thay đổi bắt buộc đi qua phương thức nghiệp vụ của tầng `Domain` có kiểm tra điều kiện bất biến (Invariants).
2. **`AI-RULE-02` (Strict State Machine Enforcement):** Mọi bước chuyển trạng thái của `RepairOrder` bắt buộc kiểm tra hợp lệ ngay trong tầng `Domain`. Nếu chuyển trạng thái trái quy tắc (ví dụ: từ `InProgress` sang `Cancelled`, hoặc từ `Quoted` nhảy tắt sang `InProgress`), hệ thống phải từ chối và trả về mã lỗi `RO_INVALID_STATE_TRANSITION` (`HTTP 422`), tuyệt đối không ghi đè cột `Status` trực tiếp.
3. **`AI-RULE-03` (Immutable Stock Ledger):** Cấm mọi thao tác cập nhật trực tiếp `OnHandQty` hoặc `ReservedQty` trên bảng `parts` mà không đồng thời ghi thêm một bản ghi đối ứng vào bảng `stock_ledger` trong cùng một Database Transaction. Hai bảng `stock_ledger` và `audit_logs` chỉ cho phép `INSERT` (Append-only), cấm tuyệt đối `UPDATE` và `DELETE`.
4. **`AI-RULE-04` (No Float/Double for Money or Quantity):** Toàn bộ kiểu dữ liệu tiền tệ, tỷ lệ phần trăm và số lượng trong C# bắt buộc dùng `decimal`; trong PostgreSQL bắt buộc dùng `numeric(18,2)`, `numeric(18,4)` hoặc `numeric(5,2)`. Tuyệt đối cấm dùng `float` hoặc `double`.
5. **`AI-RULE-05` (Two-Phase Price & Cost Snapshotting):**
   - `UnitPriceSnapshot` (giá bán cho khách) khóa cứng ngay thời điểm khách bấm `Approve` báo giá.
   - `UnitCostSnapshot` (giá vốn của `StockPart`) chỉ khóa chính thức bằng giá trị `Part.WeightedAvgCost` tại đúng transaction Thủ kho bấm **Xuất kho (`IssueToRO`)**; ở bước lập báo giá chỉ lưu tạm vào `EstimatedUnitCost`.
6. **`AI-RULE-06` (Physical DTO Data Masking - Không ẩn bằng CSS):** Cấm dùng chung một Response DTO chứa `UnitCostSnapshot`, `WeightedAvgCost`, `NetProfitSnapshot` cho tất cả vai trò rồi mới ẩn trên giao diện. Phải tách DTO riêng theo vai trò hoặc gán `null` ngay tại tầng `Application` trước khi trả JSON:
   - `ServiceAdvisor`: Không bao giờ nhận được giá vốn nhập và lãi ròng.
   - `Technician`: Không bao giờ nhận được đơn giá bán, chiết khấu, VAT, thành tiền hay giá vốn (ẩn 100% số tiền).
7. **`AI-RULE-07` (SignalR Post-Commit Dispatch):** Chỉ được phát sự kiện SignalR **sau khi** `DbContext.SaveChangesAsync()` và Database Transaction đã `Commit` thành công (ngăn chặn lỗi bắn thông báo giả khi transaction bị rollback).
8. **`AI-RULE-08` (.NET 8 Compatibility Guard):** Dự án chạy trên **`.NET 8.0`**. Cấm gọi các hàm chỉ tồn tại từ `.NET 9+` (như `Guid.CreateVersion7()`). Để sinh khóa chính UUID sắp xếp theo thời gian, sử dụng lớp tiện ích nội bộ `UuidV7.NewGuid()` trong `GarageFlow.Domain.Common`. Toàn bộ thời gian hệ thống phải lấy qua `System.TimeProvider` chuẩn của `.NET 8` để phục vụ kiểm thử tự động giả lập trôi thời gian (7 ngày hết hạn báo giá, 180 ngày nhắc bảo dưỡng).
9. **`AI-RULE-09` (Npgsql 8 & PostgreSQL Conventions):**
   - Sử dụng `DateTimeOffset` (UTC) cho mọi cột `timestamptz` và `DateOnly` cho mọi cột `date`.
   - Cấu hình khóa đồng thời bằng `builder.Property(x => x.Version).IsRowVersion();` (cấm dùng hàm cũ đã ngừng hỗ trợ `.UseXminAsConcurrencyToken()`).
10. **`AI-RULE-10` (QuestPDF License & Vietnamese Font):** Bắt buộc cấu hình `QuestPDF.Settings.License = LicenseType.Community;` khi khởi động ứng dụng và đăng ký font tiếng Việt `.ttf` từ thư mục `Assets/Fonts/` của `GarageFlow.Infrastructure` (không phụ thuộc vào font có sẵn của hệ điều hành).
11. **`AI-RULE-11` (Magic Link Bot-Safe & Shortage-Resilient):** Endpoint `GET /api/v1/dvi-portal/{token}` chỉ đọc dữ liệu, không được thay đổi trạng thái DB hay vô hiệu hóa token (đảm bảo an toàn khi ứng dụng Zalo/Messenger tự động truy cập link để dựng khung xem trước). Khi khách gọi `POST .../approve`, nếu tồn khả dụng vừa hụt do khách khác duyệt trước vài giây, hệ thống không được trả lỗi `500`, mà phải đánh dấu dòng phụ tùng đó là `Shortage` và vẫn chuyển RO sang `Approved`.
12. **`AI-RULE-12` (Audit Trail Coverage):** Mọi thao tác nhạy cảm (sửa chiết khấu, Admin duyệt vượt trần chiết khấu > 5%, hủy RO, hủy hóa đơn đã thu tiền, điều chỉnh kiểm kê kho, ghi giảm trừ chế tài công nợ) bắt buộc sinh bản ghi `audit_logs` lưu đầy đủ `UserId`, `Action`, `EntityName`, `EntityId`, `OldValues (jsonb)`, `NewValues (jsonb)`, `Reason` và `CreatedAt`.
13. **`AI-RULE-13` (Strict Polyrepo Isolation & Cross-Origin SignalR/CORS):**
    - `garageflow-backend` và `garageflow-frontend` là **2 Git Repositories hoàn toàn độc lập**: mỗi repo bắt buộc có `.git`, `.gitignore`, `README.md`, `Dockerfile` và `docker-compose.yml` tự chủ riêng; nghiêm cấm mọi tham chiếu file tương đối (`../`) vượt ra khỏi thư mục gốc của từng repo.
    - Do chạy khác Origin giữa Frontend và Backend, `GarageFlow.Api` **bắt buộc** cấu hình `CORS Policy` tường minh đọc mảng `Cors:AllowedOrigins` từ cấu hình (hỗ trợ `.WithOrigins(...).AllowAnyHeader().AllowAnyMethod().AllowCredentials()`) và cấu hình `JwtBearerEvents.OnMessageReceived` đọc `access_token` từ query string khi kết nối WebSocket tới `/hubs/workshop`.

---

## 2. TÁC NHÂN HỆ THỐNG, MA TRẬN PHÂN QUYỀN (RBAC) & CHE GIẤU DỮ LIỆU

### 2.1. Danh sách Tác nhân (Actors)
1. **`Admin` (Chủ Gara / Giám đốc xưởng):** Toàn quyền điều hành; là vai trò duy nhất được xem giá vốn trên RO, báo cáo lãi thực (`NetProfit`), nhật ký kiểm toán (`AuditLogs`), cấu hình hoa hồng thợ, duyệt chiết khấu vượt khung và duyệt hủy hóa đơn đã thanh toán.
2. **`ServiceAdvisor` (Cố vấn Dịch vụ - CVDV):** Tiếp nhận xe, lập báo giá từ kết quả khám xe, gửi Magic Link cho khách, điều phối xe trên bảng Kanban, gán cầu nâng, nghiệm thu bàn giao và thu tiền quyết toán.
3. **`WarehouseKeeper` (Thủ kho Phụ tùng):** Quản lý danh mục phụ tùng, lập phiếu nhập hàng từ Nhà cung cấp, xác nhận xuất kho / hoàn kho theo RO đã duyệt, xác nhận nhận phụ tùng mua ngoài (`BuyInPart`).
4. **`Technician` (Kỹ thuật viên / Thợ sửa chữa):** Khám xe kỹ thuật, xem danh sách đầu việc được giao cho cá nhân mình và bấm cập nhật tiến độ `Bắt đầu` / `Hoàn thành`.
5. **`Customer` (Khách hàng / Chủ xe - Không cần tài khoản):** Mở đường dẫn Magic Link trên trình duyệt điện thoại để xem hình ảnh hư hỏng thực tế, tự tích chọn hạng mục muốn làm và xác nhận duyệt báo giá.

### 2.2. Ma trận Phân quyền Nghiệp vụ (RBAC Matrix)

| Nghiệp vụ / Quyền truy cập dữ liệu | `Admin` | `ServiceAdvisor` | `WarehouseKeeper` | `Technician` | `Customer (Magic Link)` |
| :--- | :---: | :---: | :---: | :---: | :---: |
| Tiếp nhận xe, lập RO & gửi báo giá DVI | Cho phép | Cho phép | Cấm | Cấm | Cấm |
| Trần chiết khấu tối đa tự quyết định trên RO | **100%** | **Tối đa 5.00%** | Cấm | Cấm | Cấm |
| Duyệt báo giá trực tuyến trên DVI Portal | Cấm | Cấm | Cấm | Cấm | **Cho phép** *(Xác thực 4 số cuối SĐT)* |
| Xem **Đơn giá bán, Chiết khấu, VAT, Thành tiền** | Cho phép | Cho phép | **Ẩn** *(trên RO)* | **Ẩn 100%** | **Cho phép** *(chỉ đúng RO trên link)* |
| Xem **Giá vốn (`WAC`, `UnitCostSnapshot`, `BuyInCost`)** | **Cho phép** | **Ẩn 100%** | *Chỉ thấy trên Phiếu nhập NCC* | **Ẩn 100%** | **Ẩn 100%** |
| Xem **Báo cáo Lãi thực (`NetProfit`) & `AuditLogs`** | **Cho phép (Duy nhất)** | Cấm | Cấm | Cấm | Cấm |
| Nhập kho NCC, Xuất kho RO, Nhận `BuyInPart`, Hoàn kho | Cho phép | Cấm *(Không sửa kho)* | Cho phép | Cấm | Cấm |
| Kiểm kê / Điều chỉnh lệch tồn kho (`Stock Adjustment`) | **Cho phép** *(Kèm lý do)* | Cấm | Cấm | Cấm | Cấm |
| Điều phối Kanban, gán cầu nâng, nghiệm thu `QC` | Cho phép | Cho phép | Chỉ xem Kanban | Cấm | Cấm |
| Xem đầu việc kỹ thuật & bấm `Bắt đầu / Hoàn thành` | Cho phép *(Toàn xưởng)* | Chỉ xem tiến độ | Cấm | **Cho phép** *(Việc của mình)* | Cấm |
| Quyết toán thu tiền (`Split Payment`) & Thu nợ `AR` | Cho phép | Cho phép | Cấm | Cấm | Cấm |
| Hủy Hóa đơn đã `Paid` / Duyệt giảm trừ chế tài `AR` | **Cho phép (Duy nhất)** | Cấm | Cấm | Cấm | Cấm |
| Cấu hình `% Hoa hồng` Kỹ thuật viên & Hạn mức nợ | **Cho phép (Duy nhất)** | Cấm | Cấm | Cấm | Cấm |

### 2.3. Quy định Tách Biệt DTO Theo Vai Trò (Physical DTO Shaping)
Để AI không bao giờ làm lộ thông tin nhạy cảm qua DevTools Network (F12):
- **`AdminRoDetailDto`:** Đầy đủ mọi trường (bao gồm `EstimatedUnitCost`, `UnitCostSnapshot`, `CommissionAmountSnapshot`, `NetProfitPreview`).
- **`AdvisorRoDetailDto`:** Chỉ chứa các trường phục vụ bán hàng (`UnitPriceSnapshot`, `DiscountPercent`, `VatRate`, `TotalAmount`, trạng thái kho & tiến độ thợ). Không tồn tại thuộc tính giá vốn hay lãi gộp trong class C#.
- **`WarehouseRoDetailDto`:** Chỉ chứa thông tin xe, cầu nâng và danh sách phụ tùng cần xuất/nhận (`Sku`, `ShelfLocation`, `Quantity`, `ReservedQty`, `IssuedQty`, `SupplierName`). Không chứa giá bán của khách.
- **`TechnicianTaskDto`:** Chỉ chứa thông tin kỹ thuật (`RoNumber`, `DisplayPlate`, `Brand`, `Model`, `BayName`, `ItemName`, `DviFindingNote`, danh sách tên phụ tùng lắp kèm, `LaborTaskStatus`). Không chứa bất kỳ trường tiền tệ nào.

---

## 3. MÔ HÌNH STATE MACHINE & QUY TẮC CHUYỂN TRẠNG THÁI

### 3.1. Vòng đời Lệnh Sửa Chữa (`RepairOrderStatus`)
Thực thể `RepairOrder` có đúng **9 trạng thái**:
- **7 trạng thái chính tuyến:** `Received` -> `Quoted` -> `Approved` -> `InProgress` -> `QC` -> `Completed` -> `Paid`.
- **2 trạng thái ngoại lệ:** `Cancelled`, `Expired`.

```mermaid
stateDiagram-v2
    [*] --> Received : Tiếp nhận xe (ODO, 4 ảnh góc)
    Received --> Quoted : Lập báo giá v1 & gửi Magic Link
    Received --> Cancelled : Hủy khi chưa lập báo giá

    Quoted --> Approved : Khách duyệt trên DVI Portal (Giữ chỗ kho)
    Quoted --> Expired : Quá 7 ngày chưa duyệt (Hangfire Job)
    Quoted --> Cancelled : Khách từ chối sửa chữa

    Expired --> Quoted : Cố vấn cập nhật & gửi lại báo giá mới
    Expired --> Cancelled : Đóng hồ sơ quá hạn

    Approved --> InProgress : Gán cầu nâng & bắt đầu sửa chữa
    Approved --> Cancelled : Hủy trước khi sửa (Tự động nhả ReservedQty)

    InProgress --> QC : Hoàn tất 100% hạng mục & không còn Quote phát sinh treo
    QC --> InProgress : Không đạt QC (Yêu cầu thợ làm lại)
    QC --> Completed : Nghiệm thu QC đạt (Sẵn sàng giao xe)
    Completed --> Paid : Quyết toán thành công (Split Payment / AR)
    Paid --> Completed : Admin hủy hóa đơn (Ngoại lệ có AuditLog)
```

#### Bảng Luật Chuyển Trạng Thái Bắt Buộc (Domain Transition Rules)

| Từ trạng thái | Sang trạng thái | Tác nhân kích hoạt | Điều kiện tiên quyết (Domain Guards) | Tác dụng phụ nguyên tử (Atomic Side Effects) |
| :--- | :--- | :--- | :--- | :--- |
| *(Mới)* | `Received` | `ServiceAdvisor`, `Admin` | Hồ sơ xe hợp lệ; `IntakeOdo >= Vehicle.LatestOdo` (trừ khi `Admin` bật cờ xác nhận tua/thay đồng hồ); có ghi nhận triệu chứng khách báo. | Sinh mã `RO-YYYYMM-XXXX`, cập nhật `Vehicle.LatestOdo`, ghi bản ghi `vehicle_odo_histories`, gán `KanbanStage = WaitingQuote`. |
| `Received` \| `Expired` | `Quoted` | `ServiceAdvisor`, `Admin` | Có ít nhất 1 `RoLineItem`; nếu người gửi là `ServiceAdvisor` thì tổng chiết khấu hiệu dụng toàn RO `<= 5.00%` (nếu `> 5.00%` bắt buộc đã có `DiscountApprovedByAdminId`). | Chốt `RoQuoteRevision (v1, Status = Sent)`, sinh token ngẫu nhiên 256-bit (DB chỉ lưu `SHA-256`), đặt `ExpiresAt = UtcNow + 7 ngày`, gán `KanbanStage = WaitingApproval`. |
| `Quoted` | `Approved` | `Customer` (DVI) \| `ServiceAdvisor` *(duyệt hộ có ghi chú)* | Token hợp lệ & chưa hết hạn; khớp 4 số cuối SĐT chủ xe; có ít nhất 1 hạng mục được chọn duyệt; không bỏ chọn mục có `IsMandatory = true`. | Khóa cứng `UnitPriceSnapshot` & `CommissionPercentSnapshot`. Với mỗi dòng `StockPart` được duyệt: khóa `ReservedQty` (nếu đủ hàng -> `Reserved`; nếu hụt hàng -> `Shortage` + bắn cảnh báo). Cập nhật `KanbanStage = WaitingParts` (nếu có phụ tùng) hoặc `OnBay` (nếu chỉ có tiền công). Ghi `AuditLog` + phát SignalR. |
| `Quoted` | `Expired` | `Hangfire Job` | `Status == Quoted` và `QuoteRevision.ExpiresAt < UtcNow`. | Chuyển `RoQuoteRevision.Status = Expired`, `RepairOrder.Status = Expired`, `KanbanStage = Closed`, ghi `AuditLog`. |
| `Received` \| `Quoted` \| `Expired` | `Cancelled` | `ServiceAdvisor`, `Admin` | Bắt buộc nhập `CancelReason` tối thiểu 5 ký tự. | Vô hiệu hóa mọi token báo giá đang mở, đặt `KanbanStage = Closed`, ghi `AuditLog`. |
| `Approved` | `Cancelled` | `ServiceAdvisor`, `Admin` | Chưa có bất kỳ dòng phụ tùng nào chuyển sang `Issued` hoặc `ReceivedBuyIn`; bắt buộc nhập `CancelReason`. | **Tự động hoàn trả toàn bộ `ReservedQty`** của các dòng `StockPart` về kho khả dụng (ghi `ReleaseReserve` vào `stock_ledger`), đặt `KanbanStage = Closed`, ghi `AuditLog`. |
| `Approved` | `InProgress` | `ServiceAdvisor`, `Admin` | Cầu nâng được chọn phải đang rảnh (`ServiceBay.Status == Available`). | Đánh dấu cầu nâng `Occupied` (`CurrentRepairOrderId = ro.Id`), cập nhật `KanbanStage` (`WaitingParts` nếu còn đợi xuất kho, hoặc `OnBay` nếu đã đủ đồ). |
| `InProgress` | `QC` | `ServiceAdvisor`, `Admin` | (1) Không còn `RoQuoteRevision` phát sinh nào ở trạng thái `Sent`.<br>(2) Mọi dòng `StockPart` được duyệt đã `Issued` (không còn `Reserved`, `Shortage`, `ReturnPending`).<br>(3) Mọi dòng `BuyInPart` được duyệt đã `ReceivedBuyIn`.<br>(4) Mọi dòng `Labor` được duyệt đã `Completed` hoặc `QcVerified`. | Giải phóng cầu nâng (`ServiceBay.Status = Available`), đặt `KanbanStage = QualityCheck`. |
| `QC` | `InProgress` | `ServiceAdvisor`, `Admin` | Đánh trượt nghiệm thu kèm ghi chú lỗi kỹ thuật (`QcNote`). | Chuyển các hạng mục `Labor` cần sửa lại sang `Rework`, trả RO về `InProgress`, `KanbanStage = OnBay`. |
| `QC` | `Completed` | `ServiceAdvisor`, `Admin` | Nghiệm thu chất lượng đạt 100%. | Chuyển toàn bộ dòng `Labor` được duyệt sang `QcVerified` (đủ điều kiện hưởng hoa hồng), tính ngày hết hạn bảo hành `WarrantyExpiresAt` cho phụ tùng, đặt `KanbanStage = ReadyForPickup`. |
| `Completed` | `Paid` | `ServiceAdvisor`, `Admin` | Tổng tiền phân bổ thanh toán khớp 100% với hóa đơn (`Sum(Allocations) == GrandTotalInclVat`); phần ghi nợ `ReceivableCredit` không vượt hạn mức công nợ còn lại của khách hàng/bảo hiểm. | Tạo `Invoice`, tạo `AccountsReceivable` (nếu có ghi nợ), khóa cứng `NetProfitSnapshot`, cập nhật mốc bảo dưỡng kế tiếp cho xe, đặt `KanbanStage = Closed`. |

> **QUY TẮC CHẶN CỨNG:** Khi `RepairOrder.Status` đã bước vào `InProgress`, `QC`, `Completed` hoặc `Paid`, tầng Domain chặn tuyệt đối lệnh hủy toàn bộ RO (`RO_CANNOT_CANCEL_AFTER_WORK_STARTED`).

---

### 3.2. Nghiệp vụ Báo giá Phát sinh (`Supplemental Quote Revision v2+`) - Quy tắc Edge Case #1
Khi xe đang sửa chữa trên cầu nâng (`Status == InProgress`) và thợ tháo rã phát hiện lỗi phát sinh mới:
1. **Giữ nguyên trạng thái `RepairOrder.Status = InProgress`** để thợ tiếp tục thi công bình thường các hạng mục thuộc báo giá gốc `v1`.
2. Hệ thống tạo mới bản ghi `RoQuoteRevision` với `RevisionNumber = 2` (`IsSupplemental = true`, `Status = Sent`), đính kèm các dòng `RoLineItem` mới cùng hình ảnh chứng minh lỗi và gửi đường dẫn Magic Link bổ sung cho khách.
3. Nếu khách bấm **Duyệt các mục trong `v2`**: các mục được chọn chuyển sang `Approved`, khóa cứng giá bán, giữ chỗ tồn kho (`Reserved` hoặc `Shortage`) và cộng gộp vào tổng giá trị thanh toán của RO.
4. Nếu khách **Từ chối toàn bộ `v2`**: bản ghi `Revision v2` chuyển sang `Declined`, các dòng thuộc `v2` có thành tiền bằng `0`, RO tiếp tục chuyển sang `QC` ngay khi phần việc `v1` hoàn tất.

---

### 3.3. Ánh xạ 5 Cột Bảng Điều Phối Kanban Xưởng (`Workshop Kanban Columns`)

| Thứ tự cột trên Kanban | Mã `KanbanStage` | Quy tắc xác định tự động |
| :--- | :--- | :--- |
| **Cột 1: Chờ duyệt** | `WaitingApproval` *(bao gồm `WaitingQuote`)* | `Status` là `Received` hoặc `Quoted`, hoặc đang có báo giá phát sinh `v2` chờ khách phản hồi |
| **Cột 2: Chờ phụ tùng** | `WaitingParts` | `Status` là `Approved` hoặc `InProgress` nhưng còn ít nhất 1 phụ tùng ở trạng thái `Reserved` (chờ Thủ kho xuất), `Shortage` (thiếu tồn) hoặc `OrderedBuyIn` (chờ giao hàng mua ngoài) |
| **Cột 3: Đang trên cầu** | `OnBay` | `Status == InProgress` và toàn bộ phụ tùng đã xuất/nhận đủ, thợ đang thực hiện kỹ thuật trên cầu nâng |
| **Cột 4: Kiểm tra QC** | `QualityCheck` | `Status == QC` |
| **Cột 5: Sẵn sàng giao** | `ReadyForPickup` | `Status == Completed` (chờ quyết toán thu tiền để chuyển sang `Paid` và đóng hồ sơ trên bảng Kanban) |

---

## 4. ĐẶC TẢ CHI TIẾT 6 PHÂN HỆ CHỨC NĂNG & CÔNG THỨC TÍNH TOÁN

### 4.1. Module 1: Khách hàng & Hồ sơ Xe (`CRM & Vehicle Registry`)
- **`FR-CRM-01` (Phân nhóm khách hàng):**
  - `Individual`: Khách hàng cá nhân (mặc định thanh toán đủ khi nhận xe, `CreditLimit = 0`).
  - `Corporate`: Khách hàng doanh nghiệp / đội xe hợp đồng - quản lý Mã số thuế (`TaxCode`), hạn mức công nợ (`CreditLimit`) và số ngày nợ cho phép (`PaymentTermDays`).
  - `Insurance`: Hãng bảo hiểm xe cơ giới (ví dụ: PVI, Bảo Việt, PTI) - dùng làm bên đồng thanh toán ghi nợ khi quyết toán xe bảo hiểm (`Split Payment`).
- **`FR-CRM-02` (Chuẩn hóa định danh xe):**
  - Lưu đồng thời `DisplayPlate` giữ nguyên định dạng dễ đọc (`30K-568.99`) và `LicensePlate` đã chuẩn hóa in hoa, loại bỏ khoảng trắng, dấu chấm, dấu gạch ngang (`30K56899` - gắn Unique Index).
  - Số khung `Vin` gắn Unique Filtered Index (`WHERE vin IS NOT NULL`).
- **`FR-CRM-03` (Tra cứu nhanh biển số & Cảnh báo bảo hành):**
  - Gõ biển số bất kỳ (`30k56899` hoặc `30K-568.99`) lập tức hiển thị: thông tin chủ xe, chuỗi lịch sử chỉ số công-tơ-mét (`OdoReading`) của mọi lần vào xưởng trước đó, danh sách phụ tùng đã từng thay tại Gara và huy hiệu cảnh báo nếu có phụ tùng vẫn đang còn hiệu lực bảo hành (`Today <= WarrantyExpiresAt` hoặc `CurrentOdo <= InstallOdo + WarrantyKm`).

---

### 4.2. Module 2: Lệnh sửa chữa (RO), Báo giá & Công thức Tiền tệ
- **`FR-RO-01` (Tiếp nhận xe đầu vào):**
  - Lưu chỉ số `IntakeOdo`, phần trăm nhiên liệu `FuelLevelPercent` (`0, 25, 50, 75, 100`), ghi chú trầy xước ngoại thất, ghi chú tài sản khách để lại trên xe và tối thiểu 4 góc ảnh chụp ngoại thất (`FrontLeft`, `FrontRight`, `RearLeft`, `RearRight`) kèm ảnh đồng hồ ODO.
- **`FR-RO-02` (3 loại dòng hạng mục trên cùng một RO):**
  1. `StockPart`: Phụ tùng xuất từ kho nội bộ (`PartId` bắt buộc). Màn hình Cố vấn hiển thị trực tiếp `AvailableQty = OnHandQty - ReservedQty` và đơn giá bán niêm yết (`DefaultSellPrice`).
  2. `BuyInPart`: Phụ tùng đặt mua ngoài lắp thẳng cho xe mà không cần tạo mã tồn kho nội bộ. Cho phép nhập trực tiếp trên RO: `ItemName`, `SupplierId`, `Quantity`, `UnitCostSnapshot` (giá nhập mua ngoài) và `UnitPriceSnapshot` (giá bán cho khách).
  3. `Labor`: Tiền công dịch vụ sửa chữa. Gán đích danh Kỹ thuật viên phụ trách (`TechnicianId`) kèm tỷ lệ hoa hồng (`CommissionPercentSnapshot`).
- **`FR-RO-03` (Công thức Làm tròn VNĐ, Chiết khấu trần 5% & VAT Đa thuế suất - Quy tắc Edge Case #4):**
  Mọi phép tính tiền hóa đơn VNĐ bắt buộc làm tròn đến hàng đơn vị đồng (`0` chữ số thập phân) bằng `MidpointRounding.AwayFromZero` theo đúng công thức C# chuẩn dưới đây:

```csharp
// 1. Tính toán trên từng dòng hạng mục (RoLineItem) với VatRate thuộc { 0m, 8m, 10m }:
decimal lineGross    = Math.Round(quantity * unitPriceSnapshot, 0, MidpointRounding.AwayFromZero);
decimal lineDiscount = Math.Round(lineGross * (lineDiscountPercent / 100m), 0, MidpointRounding.AwayFromZero);
decimal lineNet      = lineGross - lineDiscount;
decimal lineVat      = Math.Round(lineNet * (vatRate / 100m), 0, MidpointRounding.AwayFromZero);
decimal lineTotal    = lineNet + lineVat;

// 2. Tổng hợp lên cấp Lệnh sửa chữa (RepairOrder) cho các dòng hiệu lực:
decimal subtotalAmount      = activeLines.Sum(x => x.LineGross);
decimal lineDiscountsTotal  = activeLines.Sum(x => x.LineDiscount);
decimal remainingAfterLine  = subtotalAmount - lineDiscountsTotal;
decimal orderDiscountAmount = Math.Round(remainingAfterLine * (orderDiscountPercent / 100m), 0, MidpointRounding.AwayFromZero);
decimal totalDiscountAmount = lineDiscountsTotal + orderDiscountAmount;

// Tỷ lệ chiết khấu hiệu dụng toàn đơn (dùng để kiểm tra trần 5.00% của ServiceAdvisor):
decimal effectiveDiscountPercent = subtotalAmount == 0m
    ? 0m
    : Math.Round((totalDiscountAmount / subtotalAmount) * 100m, 2, MidpointRounding.AwayFromZero);
```

  - **Chốt chặn phân quyền chiết khấu:** Nếu tài khoản thao tác có vai trò `ServiceAdvisor` và `effectiveDiscountPercent > 5.00m`, hệ thống chặn thao tác gửi báo giá với mã lỗi `ADVISOR_DISCOUNT_LIMIT_EXCEEDED` cho tới khi `Admin` phê duyệt ngoại lệ (`DiscountApprovedByAdminId != null`).

---

### 4.3. Module 3: Cổng Duyệt Báo Giá Trực Tuyến (`DVI Customer Approval Portal`)
- **`FR-DVI-01` (Cơ chế Bảo mật Magic Link - Quy tắc Edge Case #5):**
  - Sinh chuỗi token ngẫu nhiên mật mã 32 bytes (`256-bit`), mã hóa `Base64Url` để gửi đường dẫn `/quote/{rawToken}` cho khách.
  - Bảng `ro_quote_revisions` chỉ lưu giá trị băm `SHA-256(rawToken)` (chuỗi hex 64 ký tự) cùng thời hạn `expires_at = sent_at + 7 ngày`.
  - API `GET /api/v1/dvi-portal/{rawToken}` tuyệt đối không làm biến đổi dữ liệu (đảm bảo bot xem trước link của Zalo/Facebook/iMessage quét qua không làm hỏng link của khách).
- **`FR-DVI-02` (Hiển thị Báo giá Khám xe Minh bạch trên Di động):**
  - Hiển thị thông tin xe, ODO lúc tiếp nhận, bộ ảnh 4 góc xe khi vào xưởng.
  - Phân loại từng hạng mục theo 3 cấp độ cảnh báo rõ ràng kèm hình ảnh/video bằng chứng lỗi thực tế:
    - **`[RED - Nguy hiểm / Cần làm ngay]`:** Hư hỏng ảnh hưởng an toàn vận hành (ví dụ: má phanh mòn trơ sắt, chảy dầu giảm xóc).
    - **`[YELLOW - Lưu ý / Nên làm sớm]`:** Hạng mục hao mòn gần tới ngưỡng bảo dưỡng (ví dụ: lọc gió điều hòa bẩn, gạt mưa lão hóa).
    - **`[GREEN - Đạt chuẩn / Đang tốt]`:** Hạng mục kiểm tra an toàn miễn phí (`0 VNĐ`) giúp gia tăng niềm tin với chủ xe.
  - Khách hàng được tự gạt chọn hoặc bỏ chọn các hạng mục không bắt buộc (`IsMandatory == false`); tổng tiền hàng, chiết khấu và thuế VAT cập nhật tức thời ngay trên màn hình điện thoại.
- **`FR-DVI-03` (Xác nhận Sửa chữa, Chống bấm đúp & Xử lý Thiếu hàng Phút chót):**
  - Khách nhập **4 chữ số cuối của số điện thoại chủ xe** để xác nhận danh tính và bấm nút **"Xác nhận sửa"** (client đính kèm header `Idempotency-Key`).
  - Nếu khách bấm lặp do mạng di động chập chờn với cùng `Idempotency-Key`, hệ thống trả lại ngay kết quả đã xử lý mà không trừ kho lặp.
  - Trong cùng một Database Transaction:
    1. Chốt trạng thái từng dòng (`Approved` hoặc `Declined`), khóa cứng `UnitPriceSnapshot`.
    2. Với mỗi dòng `StockPart` được khách chọn duyệt: đọc bản ghi `Part` kèm khóa `Version (xmin)`.
       - Nếu `Part.AvailableQty >= Line.Quantity`: tăng `Part.ReservedQty += Line.Quantity`, ghi bút toán `ReserveForRO` vào `stock_ledger`, đặt `Line.FulfillmentStatus = Reserved`.
       - **Xử lý thiếu tồn kho phút chót (`Graceful Shortage Fallback`):** Nếu đúng giây đó khách khác vừa duyệt lấy mất phụ tùng khiến `Part.AvailableQty < Line.Quantity`, hệ thống tự động giữ chỗ phần tồn còn lại (nếu `AvailableQty > 0`), đánh dấu dòng hạng mục là `FulfillmentStatus = Shortage` và **vẫn chuyển RO sang `Approved`** để giữ chân khách hàng.
    3. Ghi nhật ký `audit_logs` lưu thời điểm duyệt, địa chỉ IP, User-Agent, 4 số cuối SĐT và danh sách hạng mục đồng ý/từ chối.
  - Sau khi Transaction Commit thành công: phát sự kiện SignalR `QuoteApprovedByCustomer` (kèm `PartShortageDetected` nếu có mục `Shortage`) tới màn hình của `Admin`, `ServiceAdvisor` và `WarehouseKeeper`.

---

### 4.4. Module 4: Điều phối Xưởng Kanban & Màn hình Kỹ thuật viên (`Workshop Board`)
- **`FR-WS-01` (Bảng Kanban Xưởng Thời gian thực):**
  - Hiển thị trực quan 5 cột vận hành (`Chờ duyệt`, `Chờ phụ tùng`, `Đang trên cầu`, `Kiểm tra QC`, `Sẵn sàng giao`) và sơ đồ trạng thái các cầu nâng (`ServiceBays`).
  - Mọi biến động trạng thái tự động đồng bộ qua SignalR tới tất cả máy trạm trong xưởng không cần tải lại trang.
- **`FR-WS-02` (Giao diện Tác nghiệp Kỹ thuật viên & Tính Hoa hồng):**
  - Kỹ thuật viên chỉ nhìn thấy các hạng mục `Labor` được phân công cho mình kèm danh sách phụ tùng cần lắp trên xe đó (**ẩn sạch 100% đơn giá, thành tiền và giá vốn**).
  - Hỗ trợ 2 nút thao tác nhanh: **`Bắt đầu`** (`LaborTaskStatus = InProgress`, ghi `StartedAt`) -> **`Hoàn thành`** (`LaborTaskStatus = Completed`, ghi `CompletedAt`).
  - Công thức tính hoa hồng kỹ thuật viên cho hạng mục `Labor`:

```csharp
decimal commissionAmountSnapshot = isWarrantyRework
    ? 0m
    : Math.Round(lineNet * (commissionPercentSnapshot / 100m), 0, MidpointRounding.AwayFromZero);
```

  - Hoa hồng chỉ được hạch toán vào thu nhập thực tế và tính vào chi phí RO khi hạng mục đạt nghiệm thu chất lượng (`LaborTaskStatus == QcVerified`).

---

### 4.5. Module 5: Kho Phụ tùng Lai (`Hybrid Inventory`), WAC & Sổ cái Bất biến
- **`FR-INV-01` (Tách bạch 3 chỉ số tồn kho):**
  - Lưu trữ `OnHandQty` (tồn thực tế trên kệ) và `ReservedQty` (đang giữ chỗ cho RO đã duyệt).
  - Tồn khả dụng: `AvailableQty = OnHandQty - ReservedQty`.
  - Ràng buộc bất biến ở cả Domain và PostgreSQL `CHECK` constraint: `OnHandQty >= 0`, `ReservedQty >= 0`, và `OnHandQty >= ReservedQty`.
- **`FR-INV-02` (Nhập kho Nhà cung cấp & Giá vốn Bình quân Gia quyền Di động - WAC):**
  - Khi Thủ kho xác nhận Phiếu nhập kho NCC với số lượng nhập `importQty > 0` và đơn giá nhập `importUnitCost >= 0`, hệ thống tính lại `WeightedAvgCost` lấy chính xác `4` chữ số thập phân:

```csharp
decimal totalCurrentValue = currentOnHandQty * currentWeightedAvgCost;
decimal totalImportValue  = importQty * importUnitCost;
decimal newOnHandQty      = currentOnHandQty + importQty;

decimal newWeightedAvgCost = Math.Round(
    (totalCurrentValue + totalImportValue) / newOnHandQty,
    4,
    MidpointRounding.AwayFromZero);
```

  - Đồng thời tăng `OnHandQty = newOnHandQty`, ghi bản ghi bất biến `PurchaseIn` vào `stock_ledger` và tự động sinh khoản Công nợ Phải trả (`AccountsPayable`, `SourceType = PurchaseReceipt`) cho Nhà cung cấp.
- **`FR-INV-03` (Xuất kho cho RO & Khóa Giá vốn - Quy tắc Edge Case #3):**
  - Thủ kho thực hiện xuất kho (`IssueToRO`) cho các dòng `StockPart` thuộc RO đang ở trạng thái `Approved` hoặc `InProgress`:
    1. Kiểm tra khóa đồng thời `xmin` (`Version`) trên bảng `parts`.
    2. Trừ `OnHandQty -= issueQty` và giải tỏa tương ứng `ReservedQty`.
    3. **Khóa cứng `RoLineItem.UnitCostSnapshot = Part.WeightedAvgCost`** ngay tại giây xuất kho.
    4. Ghi bản ghi `IssueToRO` vào `stock_ledger` kèm số dư sau giao dịch.
    5. Chuyển `FulfillmentStatus = Issued` và phát SignalR `PartsReadyForBay` khi toàn bộ phụ tùng của RO đã đủ.
- **`FR-INV-04` (Hoàn trả Phụ tùng Một phần khi đang `InProgress` - Quy tắc Edge Case #2):**
  - Nếu phụ tùng mới ở mức `Reserved` / `Shortage` (chưa xuất kho): Cố vấn hủy dòng hạng mục -> hệ thống tự giải phóng `ReservedQty` (`ReleaseReserve` trong `stock_ledger`), chuyển dòng sang `Cancelled`.
  - Nếu phụ tùng **đã xuất kho (`Issued`)**: Cố vấn không được tự xóa dòng mà phải bấm **Yêu cầu trả kho (`ReturnPending`)**. Khi Thủ kho kiểm nhận hàng nguyên vẹn và bấm **Xác nhận hoàn nhập**, hệ thống cộng trả `OnHandQty`, ghi bút toán `ReturnFromRO` vào `stock_ledger` theo đúng `UnitCostSnapshot` lúc xuất (tính lại WAC tương ứng), sau đó mới chuyển dòng sang `Cancelled` và khấu trừ khỏi hóa đơn RO.
- **`FR-INV-05` (Tự động hóa Phụ tùng Mua ngoài `BuyInPart`):**
  - Khi Thủ kho bấm xác nhận đã nhận món `BuyInPart` từ người giao hàng: không đẩy mã hàng này vào danh mục kho nội bộ `parts`, khóa cứng `UnitCostSnapshot` trên dòng RO, chuyển trạng thái sang `ReceivedBuyIn` và **tự động ghi tăng Công nợ Phải trả (`AccountsPayable`, `SourceType = BuyInPart`)** cho Nhà cung cấp tương ứng.

---

### 4.6. Module 6: Quyết toán Tách nguồn, Công nợ AR/AP, QuestPDF & Báo cáo Lãi thực
- **`FR-FIN-01` (Quyết toán Tách nguồn tiền `Split Payment` & Kiểm soát Hạn mức nợ):**
  - Một Hóa đơn (`Invoice`) của RO ở trạng thái `Completed` hỗ trợ nhiều dòng thanh toán (`PaymentAllocation`) từ các nguồn khác nhau (ví dụ: Chủ xe trả phí miễn thường bằng Tiền mặt + Chuyển khoản; Hãng bảo hiểm ghi nợ 30 ngày), miễn sao tổng các nguồn khớp đúng `GrandTotalInclVat`:

```csharp
// Điều kiện cân bằng thanh toán bắt buộc:
bool isBalanced = allocations.Sum(x => x.Amount) == invoice.GrandTotalInclVat;

// Kiểm tra hạn mức công nợ cho từng khoản ghi nợ ReceivableCredit:
bool withinCreditLimit = (payerCustomer.CurrentReceivableBalance + creditAllocationAmount) <= payerCustomer.CreditLimit;
```

  - Nếu vượt `CreditLimit`, hệ thống chặn giao dịch với mã lỗi `CREDIT_LIMIT_EXCEEDED` (chỉ `Admin` có quyền nâng hạn mức).
- **`FR-FIN-02` (Quản lý Công nợ `AR`/`AP` & Xử lý Chế tài Bảo hiểm - Quy tắc Edge Case #6):**
  - Quản lý tách biệt Sổ Phải thu (`AccountsReceivable`) và Sổ Phải trả (`AccountsPayable`) theo 3 trạng thái: `Unpaid`, `Partial`, `Paid`.
  - Khi Hãng bảo hiểm thanh toán thực tế thấp hơn số ghi nợ ban đầu do chế tài hồ sơ bồi thường, `Admin` thực hiện nghiệp vụ **Ghi giảm trừ chế tài (`AR_ClaimWriteOff`)** kèm lý do bắt buộc (lưu `AuditLog`). Số tiền giảm trừ này tự động cộng vào `Invoice.ClaimAdjustmentAmount` và khấu trừ trực tiếp vào lãi thực của RO đó.
- **`FR-FIN-03` (Công thức Lãi Gộp Thực tế từng Đầu xe `NetProfit` - Quy tắc Edge Case #6):**
  - Thuế VAT đầu ra không phải doanh thu của Gara nên bị loại khỏi công thức tính lãi thực. Hệ thống tính toán chính xác như sau:

```csharp
decimal netRevenueExclVat   = approvedLines.Sum(x => x.NetAmount) - orderDiscountAmount;
decimal actualRevenue       = netRevenueExclVat - claimAdjustmentAmount;

decimal stockPartsCostTotal = approvedStockPartLines.Sum(x =>
    Math.Round(x.IssuedQty * x.UnitCostSnapshot, 0, MidpointRounding.AwayFromZero));

decimal buyInPartsCostTotal = approvedBuyInPartLines.Sum(x =>
    Math.Round(x.Quantity * x.UnitCostSnapshot, 0, MidpointRounding.AwayFromZero));

decimal techCommissionTotal = verifiedLaborLines.Sum(x => x.CommissionAmountSnapshot);

decimal netProfitSnapshot   = actualRevenue - (stockPartsCostTotal + buyInPartsCostTotal) - techCommissionTotal;
```

- **`FR-FIN-04` (Xuất 3 Mẫu Chứng từ PDF bằng QuestPDF):**
  1. **Mẫu 1 - Báo giá Khám xe & Sửa chữa (`Quote PDF`):** Hiển thị đầy đủ thông tin Gara, xe, ODO, danh sách hạng mục gắn nhãn mức rủi ro DVI, bảng giá chi tiết, VAT và mã QR dẫn tới trang duyệt Magic Link.
  2. **Mẫu 2 - Phiếu Giao việc cho Thợ (`Technician Job Card PDF`):** In biển số cỡ lớn, tên cầu nâng, triệu chứng xe, bảng phụ tùng cần lĩnh (mã SKU, kệ kho, số lượng) và danh sách công việc kỹ thuật kèm ô ký nhận QC. **Tuyệt đối ẩn 100% các cột đơn giá, chiết khấu, thuế và thành tiền trên phiếu này.**
  3. **Mẫu 3 - Hóa đơn Quyết toán & Phiếu Bảo hành (`Settlement Invoice PDF`):** Bảng tổng hợp chi phí nghiệm thu, chi tiết từng nguồn thanh toán (`Split Payment`: đã thu, còn ghi nợ), thời hạn & số km bảo hành cho từng hạng mục.

---

## 5. KIẾN TRÚC POLYREPO & THIẾT KẾ CSDL VẬT LÝ (POSTGRESQL 16)

### 5.1. Cấu trúc 2 Repositories Độc lập (Polyrepo) tại `E:\Code\garageflow`

Không gian làm việc `E:\Code\garageflow` chứa tài liệu đặc tả gốc `SRS.md` và **2 thư mục Git Repository tách biệt hoàn toàn** để có thể đẩy lên 2 kho mã nguồn độc lập trên GitHub/GitLab:

```text
E:\Code\garageflow\
|-- SRS.md                                      # Tài liệu đặc tả kiến trúc chuẩn (Single Source of Truth)
|
|-- garageflow-backend/                         # [REPO 1 - Độc lập 100%] Backend .NET 8 & Hạ tầng dữ liệu
|   |-- .git/
|   |-- .gitignore
|   |-- README.md                               # Hướng dẫn chạy Backend API, Swagger, Hangfire & Tests
|   |-- Dockerfile                              # Multi-stage build cho GarageFlow.Api
|   |-- docker-compose.yml                      # postgres:16-alpine + minio + minio-init + garageflow-api
|   |-- GarageFlow.sln
|   |-- src/
|   |   |-- GarageFlow.Domain/                  # net8.0 (Thuần C#, Rich Domain Entities & State Machine)
|   |   |-- GarageFlow.Application/             # net8.0 (CQRS MediatR, FluentValidation, Role DTOs)
|   |   |-- GarageFlow.Infrastructure/          # net8.0 (EF Core Npgsql, MinIO S3, QuestPDF, Hangfire)
|   |   '-- GarageFlow.Api/                     # net8.0 (REST Controllers, SignalR Hub, CORS, RBAC)
|   '-- tests/
|       |-- GarageFlow.Domain.UnitTests/        # net8.0 (xUnit: State Machine, WAC, Pricing/VAT, Profit)
|       '-- GarageFlow.IntegrationTests/        # net8.0 (xUnit + Testcontainers.PostgreSql: Race Condition)
|
'-- garageflow-frontend/                        # [REPO 2 - Độc lập 100%] React 19 TypeScript Web App
    |-- .git/
    |-- .gitignore
    |-- .env.example                            # VITE_API_BASE_URL & VITE_SIGNALR_HUB_URL
    |-- README.md                               # Hướng dẫn chạy Frontend Dev, Docker Nginx & Demo
    |-- Dockerfile                              # Multi-stage Node build + Nginx SPA fallback
    |-- nginx.conf                              # Cấu hình định tuyến SPA (/app/* và /quote/:token)
    |-- docker-compose.yml                      # Chạy container garageflow-frontend độc lập
    |-- package.json
    '-- src/
        |-- shared/                             # HTTP Axios/Fetch client, định dạng tiền VNĐ, UI cơ bản
        |-- apps/
        |   |-- erp/                            # Lazy-loaded chunk riêng cho Nhân viên xưởng (/app/*)
        |   |   |-- auth/                       # Login + 1-Click Demo Login Role Switcher
        |   |   |-- crm/                        # Khách hàng, Hồ sơ Xe, Tra cứu biển số & Bảo hành
        |   |   |-- repair-orders/              # Tiếp nhận xe, Lập báo giá DVI, Supplemental Quote, PDF
        |   |   |-- workshop/                   # Bảng Kanban 5 cột Real-time, Cầu nâng & Màn hình Thợ
        |   |   |-- inventory/                  # Danh mục kho, Nhập NCC, Xuất/Hoàn RO, Nhận BuyIn, Thẻ kho
        |   |   '-- finance/                    # Split Payment, Công nợ AR/AP, Dashboard Lãi thực, AuditLog
        |   '-- dvi-portal/                     # Lazy-loaded chunk siêu nhẹ riêng cho Khách (/quote/:token)
        '-- main.tsx                            # Entry point phân luồng Code-Splitting
```

---

### 5.2. Thiết kế Chi tiết 18 Bảng PostgreSQL 16 (`snake_case`)
Sử dụng `UseSnakeCaseNamingConvention()`. Mọi bảng có ghi chú *(Optimistic Lock: `xmin`)* đều khai báo thuộc tính `public uint Version { get; private set; }` cấu hình `.IsRowVersion()`.

#### 1. Bảng `users`
- `id` (`uuid`, PK)
- `username` (`varchar(50)`, NOT NULL, Unique `ux_users_username`)
- `password_hash` (`varchar(255)`, NOT NULL)
- `full_name` (`varchar(120)`, NOT NULL)
- `phone` (`varchar(20)`, NOT NULL)
- `email` (`varchar(120)`, NULL)
- `role` (`varchar(30)`, NOT NULL - `'Admin' | 'ServiceAdvisor' | 'WarehouseKeeper' | 'Technician'`)
- `default_commission_percent` (`numeric(5,2)`, NOT NULL, DEFAULT `0`)
- `specialty` (`varchar(80)`, NULL - ví dụ: `'Máy - Gầm'`, `'Điện - Điều hòa'`, `'Đồng - Sơn'`)
- `is_demo_account` (`boolean`, NOT NULL, DEFAULT `false`)
- `is_active` (`boolean`, NOT NULL, DEFAULT `true`)
- `created_at` (`timestamptz`, NOT NULL)

#### 2. Bảng `audit_logs` *(Immutable - Append-only)*
- `id` (`bigint` GENERATED ALWAYS AS IDENTITY, PK)
- `user_id` (`uuid`, NULL - bằng `null` nếu hành động thực hiện bởi khách qua Magic Link)
- `actor_name` (`varchar(120)`, NOT NULL)
- `actor_role` (`varchar(40)`, NOT NULL)
- `ip_address` (`varchar(45)`, NULL)
- `action` (`varchar(80)`, NOT NULL - ví dụ: `'RO_CANCELLED'`, `'DISCOUNT_OVERRIDE'`, `'STOCK_ADJUSTED'`, `'DVI_APPROVED'`, `'INVOICE_VOIDED'`, `'AR_WRITEOFF'`)
- `entity_name` (`varchar(80)`, NOT NULL)
- `entity_id` (`varchar(64)`, NOT NULL)
- `old_values` (`jsonb`, NULL)
- `new_values` (`jsonb`, NULL)
- `reason` (`varchar(500)`, NULL)
- `created_at` (`timestamptz`, NOT NULL)
- *Indexes:* `ix_audit_logs_entity (entity_name, entity_id)`, `ix_audit_logs_created_at (created_at DESC)`

#### 3. Bảng `customers` *(Optimistic Lock: `xmin`)*
- `id` (`uuid`, PK)
- `code` (`varchar(20)`, NOT NULL, Unique `ux_customers_code`)
- `customer_type` (`varchar(20)`, NOT NULL - `'Individual' | 'Corporate' | 'Insurance'`)
- `full_name` (`varchar(200)`, NOT NULL)
- `phone` (`varchar(20)`, NOT NULL)
- `email` (`varchar(120)`, NULL)
- `address` (`varchar(300)`, NULL)
- `tax_code` (`varchar(30)`, NULL)
- `credit_limit` (`numeric(18,2)`, NOT NULL, DEFAULT `0`, CHECK `credit_limit >= 0`)
- `payment_term_days` (`integer`, NOT NULL, DEFAULT `0`)
- `current_receivable_balance` (`numeric(18,2)`, NOT NULL, DEFAULT `0`, CHECK `current_receivable_balance >= 0`)
- `notes` (`varchar(500)`, NULL)
- `created_at` (`timestamptz`, NOT NULL)
- *Indexes:* `ix_customers_phone (phone)`, `ix_customers_type (customer_type)`

#### 4. Bảng `vehicles` *(Optimistic Lock: `xmin`)*
- `id` (`uuid`, PK)
- `customer_id` (`uuid`, NOT NULL, FK -> `customers.id`)
- `license_plate` (`varchar(20)`, NOT NULL, Unique `ux_vehicles_license_plate` - chuỗi chuẩn hóa viết liền in hoa)
- `display_plate` (`varchar(25)`, NOT NULL)
- `vin` (`varchar(30)`, NULL, Unique Filtered `ux_vehicles_vin WHERE vin IS NOT NULL`)
- `brand` (`varchar(60)`, NOT NULL)
- `model` (`varchar(80)`, NOT NULL)
- `model_year` (`integer`, NULL)
- `color` (`varchar(40)`, NULL)
- `engine_number` (`varchar(50)`, NULL)
- `latest_odo` (`integer`, NOT NULL, DEFAULT `0`, CHECK `latest_odo >= 0`)
- `last_service_paid_at` (`timestamptz`, NULL)
- `next_maintenance_due_date` (`date`, NULL)
- `next_maintenance_odo` (`integer`, NULL)
- `created_at` (`timestamptz`, NOT NULL)
- *Indexes:* `ix_vehicles_customer_id (customer_id)`, `ix_vehicles_next_maint (next_maintenance_due_date)`

#### 5. Bảng `vehicle_odo_histories`
- `id` (`uuid`, PK)
- `vehicle_id` (`uuid`, NOT NULL, FK -> `vehicles.id`)
- `repair_order_id` (`uuid`, NOT NULL, FK -> `repair_orders.id`)
- `odo_reading` (`integer`, NOT NULL, CHECK `odo_reading >= 0`)
- `recorded_by_user_id` (`uuid`, NOT NULL, FK -> `users.id`)
- `is_meter_reset_override` (`boolean`, NOT NULL, DEFAULT `false`)
- `recorded_at` (`timestamptz`, NOT NULL)
- *Indexes:* `ix_odo_histories_vehicle (vehicle_id, recorded_at DESC)`

#### 6. Bảng `service_bays` *(Optimistic Lock: `xmin`)*
- `id` (`uuid`, PK)
- `code` (`varchar(20)`, NOT NULL, Unique `ux_service_bays_code`)
- `name` (`varchar(80)`, NOT NULL)
- `bay_type` (`varchar(30)`, NOT NULL - `'QuickService' | 'GeneralRepair' | 'Alignment' | 'BodyPaint'`)
- `status` (`varchar(20)`, NOT NULL - `'Available' | 'Occupied' | 'OutOfService'`)
- `current_repair_order_id` (`uuid`, NULL)
- `sort_order` (`integer`, NOT NULL, DEFAULT `0`)

#### 7. Bảng `repair_orders` *(Aggregate Root - Optimistic Lock: `xmin`)*
- `id` (`uuid`, PK)
- `ro_number` (`varchar(25)`, NOT NULL, Unique `ux_repair_orders_ro_number`)
- `vehicle_id` (`uuid`, NOT NULL, FK -> `vehicles.id`)
- `customer_id` (`uuid`, NOT NULL, FK -> `customers.id`)
- `service_advisor_id` (`uuid`, NOT NULL, FK -> `users.id`)
- `qc_inspector_id` (`uuid`, NULL, FK -> `users.id`)
- `service_bay_id` (`uuid`, NULL, FK -> `service_bays.id`)
- `status` (`varchar(20)`, NOT NULL - `'Received' | 'Quoted' | 'Approved' | 'InProgress' | 'QC' | 'Completed' | 'Paid' | 'Cancelled' | 'Expired'`)
- `kanban_stage` (`varchar(25)`, NOT NULL - `'WaitingQuote' | 'WaitingApproval' | 'WaitingParts' | 'OnBay' | 'QualityCheck' | 'ReadyForPickup' | 'Closed'`)
- `intake_odo` (`integer`, NOT NULL, CHECK `intake_odo >= 0`)
- `fuel_level_percent` (`smallint`, NOT NULL, CHECK `fuel_level_percent BETWEEN 0 AND 100`)
- `customer_symptoms` (`varchar(1000)`, NOT NULL)
- `exterior_condition_note` (`varchar(500)`, NULL)
- `personal_belongings_note` (`varchar(500)`, NULL)
- `diagnostic_summary` (`varchar(1500)`, NULL)
- `qc_note` (`varchar(500)`, NULL)
- `subtotal_amount` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `order_discount_percent` (`numeric(5,2)`, NOT NULL, DEFAULT `0`)
- `order_discount_amount` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `total_discount_amount` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `discount_approved_by_admin_id` (`uuid`, NULL, FK -> `users.id`)
- `vat_amount` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `grand_total_amount` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `received_at` (`timestamptz`, NOT NULL)
- `quoted_at` (`timestamptz`, NULL)
- `approved_at` (`timestamptz`, NULL)
- `in_progress_at` (`timestamptz`, NULL)
- `qc_submitted_at` (`timestamptz`, NULL)
- `completed_at` (`timestamptz`, NULL)
- `paid_at` (`timestamptz`, NULL)
- `cancelled_at` (`timestamptz`, NULL)
- `expired_at` (`timestamptz`, NULL)
- `cancel_reason` (`varchar(500)`, NULL)
- *Indexes:* `ix_ro_status_kanban (status, kanban_stage)`, `ix_ro_vehicle_received (vehicle_id, received_at DESC)`, `ix_ro_customer (customer_id)`, `ix_ro_quoted_expiry (quoted_at) WHERE status = 'Quoted'`

#### 8. Bảng `ro_intake_media`
- `id` (`uuid`, PK)
- `repair_order_id` (`uuid`, NOT NULL, FK -> `repair_orders.id` ON DELETE CASCADE)
- `slot` (`varchar(30)`, NOT NULL - `'FrontLeft' | 'FrontRight' | 'RearLeft' | 'RearRight' | 'OdoCluster' | 'DamageExtra'`)
- `object_key` (`varchar(300)`, NOT NULL)
- `content_type` (`varchar(60)`, NOT NULL)
- `file_size_bytes` (`bigint`, NOT NULL)
- `caption` (`varchar(200)`, NULL)
- `uploaded_by_user_id` (`uuid`, NOT NULL, FK -> `users.id`)
- `uploaded_at` (`timestamptz`, NOT NULL)

#### 9. Bảng `ro_quote_revisions` *(Optimistic Lock: `xmin`)*
- `id` (`uuid`, PK)
- `repair_order_id` (`uuid`, NOT NULL, FK -> `repair_orders.id` ON DELETE CASCADE)
- `revision_number` (`integer`, NOT NULL - `1, 2, ...`)
- `is_supplemental` (`boolean`, NOT NULL, DEFAULT `false`)
- `status` (`varchar(20)`, NOT NULL - `'Draft' | 'Sent' | 'Approved' | 'Declined' | 'Expired' | 'Withdrawn'`)
- `token_hash` (`char(64)`, NULL, Unique Filtered `ux_quote_rev_token_hash WHERE token_hash IS NOT NULL`)
- `demo_raw_token` (`varchar(100)`, NULL - **chỉ điền giá trị cho bản ghi Seed Data mẫu** phục vụ nút mở nhanh trên giao diện Demo; đối với RO tạo thực tế luôn để `NULL` và chỉ trả raw token lúc phát hành link)
- `sent_at` (`timestamptz`, NULL)
- `expires_at` (`timestamptz`, NULL)
- `responded_at` (`timestamptz`, NULL)
- `verified_phone_last4` (`char(4)`, NULL)
- `client_ip` (`varchar(45)`, NULL)
- `client_user_agent` (`varchar(300)`, NULL)
- `customer_feedback` (`varchar(500)`, NULL)
- `idempotency_key` (`varchar(64)`, NULL)
- *Unique Constraint:* `ux_ro_quote_revision_no (repair_order_id, revision_number)`

#### 10. Bảng `ro_line_items` *(Optimistic Lock: `xmin`)*
- `id` (`uuid`, PK)
- `repair_order_id` (`uuid`, NOT NULL, FK -> `repair_orders.id` ON DELETE CASCADE)
- `quote_revision_id` (`uuid`, NOT NULL, FK -> `ro_quote_revisions.id`)
- `line_item_type` (`varchar(20)`, NOT NULL - `'StockPart' | 'BuyInPart' | 'Labor'`)
- `dvi_risk_level` (`varchar(15)`, NOT NULL - `'Red' | 'Yellow' | 'Green'`)
- `is_mandatory` (`boolean`, NOT NULL, DEFAULT `false`)
- `is_warranty_rework` (`boolean`, NOT NULL, DEFAULT `false`)
- `approval_status` (`varchar(20)`, NOT NULL - `'Pending' | 'Approved' | 'Declined' | 'Cancelled'`)
- `part_id` (`uuid`, NULL, FK -> `parts.id` - bắt buộc có nếu là `StockPart`)
- `supplier_id` (`uuid`, NULL, FK -> `suppliers.id` - dùng cho `BuyInPart`)
- `technician_id` (`uuid`, NULL, FK -> `users.id` - dùng cho `Labor`)
- `item_code` (`varchar(50)`, NOT NULL)
- `item_name` (`varchar(250)`, NOT NULL)
- `dvi_finding_note` (`varchar(500)`, NULL)
- `unit` (`varchar(20)`, NOT NULL)
- `quantity` (`numeric(18,2)`, NOT NULL, CHECK `quantity > 0`)
- `reserved_qty` (`numeric(18,2)`, NOT NULL, DEFAULT `0`, CHECK `reserved_qty >= 0`)
- `issued_qty` (`numeric(18,2)`, NOT NULL, DEFAULT `0`, CHECK `issued_qty >= 0`)
- `estimated_unit_cost` (`numeric(18,4)`, NOT NULL, DEFAULT `0`)
- `unit_cost_snapshot` (`numeric(18,4)`, NOT NULL, DEFAULT `0`)
- `unit_price_snapshot` (`numeric(18,2)`, NOT NULL, DEFAULT `0`, CHECK `unit_price_snapshot >= 0`)
- `discount_percent` (`numeric(5,2)`, NOT NULL, DEFAULT `0`, CHECK `discount_percent BETWEEN 0 AND 100`)
- `discount_amount` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `net_amount` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `vat_rate` (`numeric(5,2)`, NOT NULL, DEFAULT `8`)
- `vat_amount` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `total_amount` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `commission_percent_snapshot` (`numeric(5,2)`, NOT NULL, DEFAULT `0`)
- `commission_amount_snapshot` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `fulfillment_status` (`varchar(25)`, NOT NULL - `'NotApplicable' | 'PendingApproval' | 'Reserved' | 'Shortage' | 'OrderedBuyIn' | 'Issued' | 'ReceivedBuyIn' | 'ReturnPending' | 'Returned'`)
- `labor_task_status` (`varchar(25)`, NOT NULL - `'NotApplicable' | 'Assigned' | 'InProgress' | 'Completed' | 'QcVerified' | 'Rework'`)
- `started_at` (`timestamptz`, NULL)
- `completed_at` (`timestamptz`, NULL)
- `warranty_months` (`integer`, NOT NULL, DEFAULT `0`)
- `warranty_km` (`integer`, NOT NULL, DEFAULT `0`)
- `warranty_expires_at` (`date`, NULL)
- *Indexes:* `ix_ro_items_ro (repair_order_id)`, `ix_ro_items_tech (technician_id, labor_task_status)`, `ix_ro_items_part (part_id)`

#### 11. Bảng `ro_line_item_media`
- `id` (`uuid`, PK)
- `ro_line_item_id` (`uuid`, NOT NULL, FK -> `ro_line_items.id` ON DELETE CASCADE)
- `media_type` (`varchar(15)`, NOT NULL - `'Image' | 'Video'`)
- `object_key` (`varchar(300)`, NOT NULL)
- `content_type` (`varchar(60)`, NOT NULL)
- `caption` (`varchar(250)`, NULL)
- `uploaded_at` (`timestamptz`, NOT NULL)

#### 12. Bảng `suppliers` *(Optimistic Lock: `xmin`)*
- `id` (`uuid`, PK)
- `code` (`varchar(20)`, NOT NULL, Unique `ux_suppliers_code`)
- `name` (`varchar(200)`, NOT NULL)
- `contact_name` (`varchar(120)`, NULL)
- `phone` (`varchar(20)`, NOT NULL)
- `tax_code` (`varchar(30)`, NULL)
- `payment_term_days` (`integer`, NOT NULL, DEFAULT `30`)
- `current_payable_balance` (`numeric(18,2)`, NOT NULL, DEFAULT `0`, CHECK `current_payable_balance >= 0`)
- `is_active` (`boolean`, NOT NULL, DEFAULT `true`)

#### 13. Bảng `parts` *(Optimistic Lock: `xmin` - Trọng tâm kiểm soát Race Condition)*
- `id` (`uuid`, PK)
- `sku` (`varchar(50)`, NOT NULL, Unique `ux_parts_sku`)
- `oem_code` (`varchar(60)`, NULL)
- `name` (`varchar(200)`, NOT NULL)
- `category` (`varchar(80)`, NOT NULL)
- `unit` (`varchar(20)`, NOT NULL)
- `shelf_location` (`varchar(40)`, NULL)
- `on_hand_qty` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `reserved_qty` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `weighted_avg_cost` (`numeric(18,4)`, NOT NULL, DEFAULT `0`, CHECK `weighted_avg_cost >= 0`)
- `default_sell_price` (`numeric(18,2)`, NOT NULL, CHECK `default_sell_price >= 0`)
- `default_vat_rate` (`numeric(5,2)`, NOT NULL, DEFAULT `10`)
- `min_stock` (`numeric(18,2)`, NOT NULL, DEFAULT `0`)
- `default_warranty_months` (`integer`, NOT NULL, DEFAULT `6`)
- `default_warranty_km` (`integer`, NOT NULL, DEFAULT `10000`)
- `is_active` (`boolean`, NOT NULL, DEFAULT `true`)
- *Check Constraint bắt buộc:* `ck_parts_stock_invariants CHECK (on_hand_qty >= 0 AND reserved_qty >= 0 AND on_hand_qty >= reserved_qty)`
- *Indexes:* `ix_parts_oem (oem_code)`, `ix_parts_low_stock (on_hand_qty, min_stock) WHERE is_active = true`

#### 14. Bảng `stock_purchase_receipts` & 15. Bảng `stock_purchase_receipt_items`
- **`stock_purchase_receipts`**: `id` (`uuid`, PK), `receipt_number` (`varchar(25)`, Unique), `supplier_id` (`uuid`, FK -> `suppliers.id`), `supplier_invoice_no` (`varchar(50)`, NULL), `total_amount` (`numeric(18,2)`), `received_by_user_id` (`uuid`, FK -> `users.id`), `received_at` (`timestamptz`), `notes` (`varchar(500)`, NULL).
- **`stock_purchase_receipt_items`**: `id` (`uuid`, PK), `receipt_id` (`uuid`, FK -> `stock_purchase_receipts.id` ON DELETE CASCADE), `part_id` (`uuid`, FK -> `parts.id`), `quantity` (`numeric(18,2)`, CHECK `quantity > 0`), `import_unit_cost` (`numeric(18,4)`, CHECK `import_unit_cost >= 0`), `line_total` (`numeric(18,2)`).

#### 16. Bảng `stock_ledger` *(Immutable Sổ cái Kho - Append-only)*
- `id` (`bigint` GENERATED ALWAYS AS IDENTITY, PK)
- `part_id` (`uuid`, NOT NULL, FK -> `parts.id`)
- `movement_type` (`varchar(25)`, NOT NULL - `'PurchaseIn' | 'ReserveForRO' | 'ReleaseReserve' | 'IssueToRO' | 'ReturnFromRO' | 'AdjustmentIn' | 'AdjustmentOut'`)
- `reference_type` (`varchar(25)`, NOT NULL - `'PurchaseReceipt' | 'RepairOrder' | 'ManualAdjustment'`)
- `reference_id` (`uuid`, NOT NULL)
- `reference_code` (`varchar(30)`, NOT NULL)
- `ro_line_item_id` (`uuid`, NULL)
- `on_hand_delta` (`numeric(18,2)`, NOT NULL)
- `reserved_delta` (`numeric(18,2)`, NOT NULL)
- `on_hand_balance_after` (`numeric(18,2)`, NOT NULL)
- `reserved_balance_after` (`numeric(18,2)`, NOT NULL)
- `unit_cost` (`numeric(18,4)`, NOT NULL)
- `performed_by_user_id` (`uuid`, NULL, FK -> `users.id` - bằng `null` nếu tự động giữ chỗ lúc khách duyệt qua DVI Portal)
- `notes` (`varchar(300)`, NULL)
- `created_at` (`timestamptz`, NOT NULL)
- *Indexes:* `ix_stock_ledger_part_time (part_id, created_at DESC)`, `ix_stock_ledger_ref (reference_type, reference_id)`

#### 17. Bảng `invoices` & `payment_allocations` *(Optimistic Lock: `xmin`)*
- **`invoices`**:
  - `id` (`uuid`, PK), `invoice_number` (`varchar(25)`, Unique), `repair_order_id` (`uuid`, FK -> `repair_orders.id`, Unique Filtered `WHERE status = 'Issued'`), `customer_id` (`uuid`, FK -> `customers.id`), `status` (`varchar(15)` - `'Issued' | 'Voided'`).
  - Các cột tiền tệ (`numeric(18,2)`): `subtotal_excl_vat`, `discount_total`, `net_revenue_excl_vat`, `vat_total`, `grand_total_incl_vat`, `stock_parts_cost_total`, `buy_in_parts_cost_total`, `technician_commission_total`, `claim_adjustment_amount`, `net_profit_snapshot`.
  - `issued_by_user_id` (`uuid`, FK -> `users.id`), `issued_at` (`timestamptz`), `voided_by_admin_id` (`uuid`, NULL, FK -> `users.id`), `voided_at` (`timestamptz`, NULL), `void_reason` (`varchar(500)`, NULL).
- **`payment_allocations`**:
  - `id` (`uuid`, PK), `invoice_id` (`uuid`, FK -> `invoices.id` ON DELETE CASCADE), `payer_type` (`varchar(25)` - `'VehicleOwner' | 'InsuranceCompany' | 'CorporateAccount'`), `payer_customer_id` (`uuid`, FK -> `customers.id`), `payment_method` (`varchar(25)` - `'Cash' | 'BankTransfer' | 'Card' | 'ReceivableCredit'`), `amount` (`numeric(18,2)`, CHECK `amount > 0`), `transaction_ref` (`varchar(80)`, NULL), `receivable_id` (`uuid`, NULL, FK -> `accounts_receivable.id`), `recorded_by_user_id` (`uuid`, FK -> `users.id`), `paid_at` (`timestamptz`).

#### 18. Nhóm bảng Công nợ & Chăm sóc Sau bán (`accounts_receivable`, `accounts_payable`, `debt_settlements`, `maintenance_reminders`)
- **`accounts_receivable`** *(Optimistic Lock: `xmin`)*: `id` (`uuid`, PK), `ar_number` (`varchar(25)`, Unique), `customer_id` (`uuid`, FK -> `customers.id`), `repair_order_id` (`uuid`, FK -> `repair_orders.id`), `invoice_id` (`uuid`, FK -> `invoices.id`), `original_amount` (`numeric(18,2)`), `paid_amount` (`numeric(18,2)`, DEFAULT `0`), `write_off_amount` (`numeric(18,2)`, DEFAULT `0`), `remaining_amount` (`numeric(18,2)`, CHECK `remaining_amount >= 0`), `due_date` (`date`), `status` (`varchar(15)` - `'Unpaid' | 'Partial' | 'Paid'`), `created_at` (`timestamptz`).
- **`accounts_payable`** *(Optimistic Lock: `xmin`)*: `id` (`uuid`, PK), `ap_number` (`varchar(25)`, Unique), `supplier_id` (`uuid`, FK -> `suppliers.id`), `source_type` (`varchar(20)` - `'PurchaseReceipt' | 'BuyInPart'`), `purchase_receipt_id` (`uuid`, NULL, FK -> `stock_purchase_receipts.id`), `repair_order_id` (`uuid`, NULL, FK -> `repair_orders.id`), `ro_line_item_id` (`uuid`, NULL, FK -> `ro_line_items.id`), `original_amount` (`numeric(18,2)`), `paid_amount` (`numeric(18,2)`, DEFAULT `0`), `remaining_amount` (`numeric(18,2)`, CHECK `remaining_amount >= 0`), `due_date` (`date`), `status` (`varchar(15)` - `'Unpaid' | 'Partial' | 'Paid'`), `created_at` (`timestamptz`).
- **`debt_settlements`**: `id` (`uuid`, PK), `settlement_type` (`varchar(25)` - `'AR_Collection' | 'AP_Payment' | 'AR_ClaimWriteOff'`), `receivable_id` (`uuid`, NULL, FK -> `accounts_receivable.id`), `payable_id` (`uuid`, NULL, FK -> `accounts_payable.id`), `amount` (`numeric(18,2)`, CHECK `amount > 0`), `payment_method` (`varchar(25)`), `reference_no` (`varchar(80)`, NULL), `processed_by_user_id` (`uuid`, FK -> `users.id`), `processed_at` (`timestamptz`), `notes` (`varchar(300)`, NULL).
- **`maintenance_reminders`**: `id` (`uuid`, PK), `vehicle_id` (`uuid`, FK -> `vehicles.id`), `customer_id` (`uuid`, FK -> `customers.id`), `last_repair_order_id` (`uuid`, FK -> `repair_orders.id`), `trigger_reason` (`varchar(30)` - `'SixMonthCycle' | 'MileageDue'`), `due_date` (`date`), `status` (`varchar(20)` - `'Pending' | 'Sent' | 'ConvertedToRO' | 'Dismissed'`), `created_at` (`timestamptz`), `sent_at` (`timestamptz`, NULL). Unique `ux_reminder_vehicle_ro (vehicle_id, last_repair_order_id)`.

---

## 6. HỢP ĐỒNG API (`REST + SIGNALR`) & CHUẨN MÃ LỖI

### 6.1. Quy ước Chung REST API & Xử lý Lỗi (`RFC 7807 ProblemDetails`)
- Tiền tố đường dẫn: `/api/v1/...`
- Cơ chế xác thực: `Authorization: Bearer <jwt>` (ngoại trừ `/api/v1/auth/*` và `/api/v1/dvi-portal/*`).
- Mọi lỗi trả về định dạng chuẩn `application/problem+json` kèm trường mở rộng `errorCode`:
  - `400 Bad Request` (`VALIDATION_ERROR`): Dữ liệu đầu vào không hợp lệ theo FluentValidation.
  - `401 Unauthorized` / `403 Forbidden`: Chưa xác thực hoặc không đủ quyền trong Policy.
  - `404 Not Found` (`RESOURCE_NOT_FOUND` / `DVI_TOKEN_INVALID`).
  - `409 Conflict` (`CONCURRENCY_CONFLICT` / `DUPLICATE_LICENSE_PLATE` / `BAY_ALREADY_OCCUPIED`): Xung đột khóa `xmin` hoặc trùng dữ liệu duy nhất.
  - `422 Unprocessable Entity`: Vi phạm quy tắc nghiệp vụ Domain (`RO_INVALID_STATE_TRANSITION`, `RO_CANNOT_CANCEL_AFTER_WORK_STARTED`, `ADVISOR_DISCOUNT_LIMIT_EXCEEDED`, `CREDIT_LIMIT_EXCEEDED`, `MANDATORY_ITEM_CANNOT_DECLINE`, `DVI_QUOTE_EXPIRED`, `INSUFFICIENT_STOCK_TO_ISSUE`).

### 6.2. Danh sách Endpoints Bắt buộc

1. **Auth & 1-Click Demo (`/api/v1/auth`):**
   - `POST /login` - Đăng nhập bằng tên tài khoản & mật khẩu.
   - `GET /demo-personas` - Lấy danh sách 4 tài khoản mẫu phục vụ **1-Click Demo Login** (`Admin`, `ServiceAdvisor`, `WarehouseKeeper`, `Technician`).
   - `POST /demo-login/{username}` - Cấp JWT tức thì cho nhân vật Demo được chọn.
   - `GET /me` - Thông tin người dùng hiện tại.

2. **CRM & Vehicles (`/api/v1/customers`, `/api/v1/vehicles`):**
   - `GET /customers`, `GET /customers/{id}`, `POST /customers`, `PUT /customers/{id}`.
   - `GET /vehicles`, `GET /vehicles/lookup?plate={plate}` *(trả hồ sơ xe + chuỗi lịch sử ODO + lịch sử thay phụ tùng + trạng thái còn hạn bảo hành)*, `POST /vehicles`, `PUT /vehicles/{id}`.

3. **Repair Orders & Media (`/api/v1/repair-orders`):**
   - `GET /repair-orders` *(lọc theo trạng thái, biển số, khách hàng, khoảng ngày; tự động áp dụng DTO Masking theo Role)*.
   - `GET /repair-orders/{id}` *(trả DTO riêng theo Role: `AdminRoDetailDto`, `AdvisorRoDetailDto`, `WarehouseRoDetailDto`, `TechnicianTaskDto`)*.
   - `POST /repair-orders` *(Tiếp nhận xe -> chuyển trạng thái sang `Received`)*.
   - `POST /repair-orders/{id}/media/presign-upload` & `POST /repair-orders/{id}/media/confirm` *(Upload ảnh 4 góc xe & ảnh lỗi DVI lên MinIO)*.
   - `PUT /repair-orders/{id}/quote-draft` *(Lưu nháp danh sách hạng mục `StockPart`, `BuyInPart`, `Labor`, chiết khấu, VAT, mức độ rủi ro DVI)*.
   - `POST /repair-orders/{id}/approve-discount-override` *(`AdminOnly` - Phê duyệt ngoại lệ chiết khấu > 5%)*.
   - `POST /repair-orders/{id}/send-quote` *(Chốt Revision v1, sinh Magic Link `/quote/{rawToken}`, chuyển `Received -> Quoted`)*.
   - `POST /repair-orders/{id}/supplemental-quotes` *(Tạo và gửi báo giá phát sinh v2+ khi xe đang `InProgress`)*.
   - `POST /repair-orders/{id}/assign-bay-and-start` *(Gán cầu nâng `ServiceBay` & chuyển `Approved -> InProgress`)*.
   - `POST /repair-orders/{id}/submit-qc` *(Chuyển `InProgress -> QC`)*.
   - `POST /repair-orders/{id}/qc-review` *(`Pass`: `QC -> Completed` | `Fail`: `QC -> InProgress`)*.
   - `POST /repair-orders/{id}/cancel` *(Hủy trước `InProgress`; nếu đang ở `Approved` tự động giải phóng `ReservedQty`)*.
   - `GET /repair-orders/{id}/pdf/{type}` *(`type` nhận một trong 3 giá trị: `quote`, `job-card`, `invoice` - kiểm tra phân quyền trước khi xuất PDF)*.

4. **DVI Customer Portal (`/api/v1/dvi-portal` - Anonymous + Rate Limiting):**
   - `GET /dvi-portal/{token}` *(Đọc thông tin xe, ảnh 4 góc, danh sách hạng mục Red/Yellow/Green kèm Presigned URL ảnh lỗi - Read-only 100%)*.
   - `POST /dvi-portal/{token}/approve` *(Body: `phoneLast4`, `selectedLineItemIds[]`, `customerFeedback`; Header: `Idempotency-Key`)*.
   - `POST /dvi-portal/{token}/decline-all` *(Khách xác thực 4 số cuối SĐT và từ chối sửa chữa)*.

5. **Workshop & Technician (`/api/v1/workshop`):**
   - `GET /workshop/kanban` *(Trả 5 cột Kanban + danh sách trạng thái `ServiceBays`)*.
   - `GET /workshop/bays` & `PUT /workshop/bays/{id}`.
   - `GET /workshop/my-tasks` *(`Technician` - ẩn 100% đơn giá, chiết khấu, VAT, thành tiền và giá vốn)*.
   - `POST /workshop/tasks/{lineItemId}/start` & `POST /workshop/tasks/{lineItemId}/complete`.

6. **Hybrid Inventory & Suppliers (`/api/v1/inventory`, `/api/v1/suppliers`):**
   - `GET /suppliers`, `POST /suppliers`, `PUT /suppliers/{id}`.
   - `GET /inventory/parts` *(ẩn `weightedAvgCost` khi người gọi là `ServiceAdvisor`)*, `POST /inventory/parts`, `PUT /inventory/parts/{id}`.
   - `GET /inventory/parts/{id}/ledger` *(Tra cứu sổ cái bất biến `stock_ledger` của từng mã phụ tùng)*.
   - `POST /inventory/purchase-receipts` *(Nhập kho NCC -> tính lại WAC + ghi `stock_ledger` + tạo `AccountsPayable`)*.
   - `POST /inventory/ro/{roId}/issue-parts` *(Thủ kho xuất phụ tùng cho RO -> trừ `OnHandQty` & `ReservedQty`, khóa `UnitCostSnapshot`, ghi `stock_ledger`)*.
   - `POST /inventory/ro/{roId}/receive-buy-in/{lineItemId}` *(Thủ kho xác nhận nhận phụ tùng `BuyInPart` -> tự sinh `AccountsPayable`)*.
   - `POST /inventory/ro/{roId}/request-return/{lineItemId}` *(Cố vấn tạo yêu cầu hoàn kho)* & `POST /inventory/ro/{roId}/confirm-return/{lineItemId}` *(Thủ kho xác nhận nhập lại kho)*.
   - `POST /inventory/parts/{id}/adjust` *(`AdminOnly` - kiểm kê điều chỉnh tồn kho bắt buộc kèm lý do -> ghi `stock_ledger` + `audit_logs`)*.

7. **Finance, Reports & Audit (`/api/v1/finance`, `/api/v1/reports`, `/api/v1/audit-logs`):**
   - `POST /finance/ro/{roId}/checkout` *(Quyết toán `Split Payment` -> sinh `Invoice` + `AccountsReceivable` + chốt `NetProfitSnapshot` + chuyển `Completed -> Paid`)*.
   - `POST /finance/invoices/{id}/void` *(`AdminOnly` - hủy hóa đơn đã thu tiền + đảo công nợ + ghi `AuditLog`)*.
   - `GET /finance/receivables`, `POST /finance/receivables/{id}/collect`, `POST /finance/receivables/{id}/write-off` *(`AdminOnly` - duyệt giảm trừ chế tài bảo hiểm)*.
   - `GET /finance/payables`, `POST /finance/payables/{id}/pay`.
   - `GET /reports/dashboard` *(`AdminOnly` - Doanh thu thuần vs. Lãi thực theo ngày/tháng, bảng hoa hồng Kỹ thuật viên, danh sách phụ tùng dưới `MinStock`, tuổi nợ quá hạn)*.
   - `GET /reports/maintenance-reminders` *(Danh sách xe đến kỳ nhắc bảo dưỡng 180 ngày)*.
   - `GET /audit-logs` *(`AdminOnly` - lọc theo người dùng, hành động, thực thể, khoảng thời gian)*.

### 6.3. Danh sách Sự kiện SignalR (`/hubs/workshop`)
- **`QuoteApprovedByCustomer`**: gửi tới `role:Admin`, `role:ServiceAdvisor`, `role:WarehouseKeeper`.
- **`PartShortageDetected`**: gửi tới `role:Admin`, `role:ServiceAdvisor`, `role:WarehouseKeeper`.
- **`KanbanUpdated`**: gửi tới `role:Admin`, `role:ServiceAdvisor`, `role:WarehouseKeeper`.
- **`PartsReadyForBay`**: gửi tới `role:ServiceAdvisor`, `user:{technicianId}`.
- **`TechnicianTaskChanged`**: gửi tới `role:Admin`, `role:ServiceAdvisor`.

---

## 7. BACKGROUND JOBS, KIỂM THỬ TỰ ĐỘNG & DEMO-READINESS

### 7.1. Hai Tác vụ Định kỳ Hangfire (`RecurringJobs`)
1. **`ExpireStaleQuotesJob` (Cron: `0 1 * * *` - chạy lúc 01:00 sáng hàng ngày + hỗ trợ Trigger tay trên `/hangfire`):**
   - Quét các bản ghi `ro_quote_revisions` có `status = 'Sent'` và `expires_at < TimeProvider.GetUtcNow()`.
   - Chuyển `ro_quote_revisions.status = 'Expired'`. Nếu là báo giá gốc (`is_supplemental = false`) và `RepairOrder.Status == 'Quoted'`, chuyển `RepairOrder.Status = 'Expired'`, `KanbanStage = 'Closed'` và lưu `AuditLog`.
2. **`MaintenanceReminderScanJob` (Cron: `0 2 * * *` - chạy lúc 02:00 sáng hàng ngày + hỗ trợ Trigger tay trên `/hangfire`):**
   - Quét các xe có `RepairOrder` hoàn tất thanh toán gần nhất (`Paid`) đã đủ **180 ngày** (`paid_at <= UtcNow - 180 ngày`) hoặc đã chạm ngày `next_maintenance_due_date` mà chưa phát sinh RO mới và chưa tạo lịch nhắc tương ứng trong `maintenance_reminders`.
   - Sinh bản ghi `maintenance_reminders (status = 'Pending')` và gửi thông báo nhắc lịch bảo dưỡng định kỳ hiển thị cho Cố vấn Dịch vụ.

### 7.2. Bộ Kiểm thử Tự động Bắt buộc (`Automated Test Suite`)
Trước khi nghiệm thu dự án, câu lệnh `dotnet test` bắt buộc vượt qua 100% các bài kiểm thử sau:
1. **`GarageFlow.Domain.UnitTests` (Tối thiểu 25 kịch bản Unit Test):**
   - Kiểm thử toàn bộ các bước chuyển trạng thái hợp lệ và bị chặn của `RepairOrder` State Machine (chặn hủy khi đang `InProgress`, tự giải phóng `ReservedQty` khi hủy ở `Approved`, chặn chuyển sang `QC` khi còn `Supplemental Quote` chưa chốt hoặc còn phụ tùng chưa xuất kho).
   - Kiểm thử công thức Bình quân gia quyền di động (`WAC`) qua chuỗi: Nhập lô 1 -> Nhập lô 2 khác đơn giá -> Xuất cho RO -> Hoàn nhập lại kho.
   - Kiểm thử làm tròn VNĐ, đa mức thuế VAT (`0%`, `8%`, `10%`), trần chiết khấu `5%` của `ServiceAdvisor`, công thức hoa hồng thợ và công thức `NetProfit` (loại trừ VAT & khấu trừ khoản chế tài `WriteOff`).
2. **`GarageFlow.IntegrationTests` sử dụng `Testcontainers.PostgreSql` (Tối thiểu 4 kịch bản tích hợp thực tế):**
   - **Test 1 - Concurrency Race Condition (Trọng tâm bắt buộc):** Khởi tạo 1 mã phụ tùng có `OnHandQty = 1, ReservedQty = 0` và bắn đồng thời (`Task.WhenAll`) **10 luồng song song** tranh giữ chỗ / xuất kho món phụ tùng cuối cùng đó. Khẳng định: chỉ duy nhất **1 luồng** chiếm được hàng vật lý (`OnHandQty >= 0`, `ReservedQty <= OnHandQty`), sổ cái `stock_ledger` khớp tuyệt đối với số dư bảng `parts`, không bao giờ âm kho.
   - **Test 2 - DVI Magic Link & Graceful Shortage Fallback:** Hai khách hàng cùng mở Magic Link cho 1 phụ tùng chỉ còn tồn `1` cái; khách thứ nhất bấm duyệt -> `Reserved`; khách thứ hai bấm duyệt ngay sau đó -> RO thứ hai vẫn được chốt `Approved` nhưng dòng phụ tùng tự động chuyển sang `Shortage`.
   - **Test 3 - RBAC & Physical DTO Masking:** Gọi cùng endpoint `GET /api/v1/repair-orders/{id}` bằng 4 JWT của `Admin`, `ServiceAdvisor`, `WarehouseKeeper`, `Technician` và kiểm tra trực tiếp chuỗi JSON trả về để chứng minh `ServiceAdvisor` không nhận được giá vốn/lãi thực và `Technician` không nhận được bất kỳ con số tiền tệ nào.
   - **Test 4 - Split Payment & NetProfit End-to-End:** Thực thi trọn vẹn vòng đời 1 RO từ `Received` đến `Paid` (Chủ xe trả tiền mặt + Bảo hiểm ghi nợ AR -> Admin duyệt chế tài 500,000 VNĐ) và đối chiếu `NetProfitSnapshot` chính xác từng đồng.

### 7.3. Dữ liệu Mẫu (`DemoDataSeeder`) & Trải nghiệm 1-Click Demo
Khi khởi chạy `docker compose up --build` trong repo `garageflow-backend` lần đầu tiên, hệ thống tự động thực thi EF Core Migrations, khởi tạo bucket `garageflow-media` trên MinIO (kèm ảnh minh họa xe/linh kiện) và nạp sẵn dữ liệu thực tế:
- **4 Tài khoản 1-Click Demo Login** hiển thị ngay tại màn hình Đăng nhập (kèm thanh chuyển nhanh vai trò ở chế độ Demo):
  1. `admin` - **Nguyễn Minh Quân** (Chủ Gara)
  2. `advisor` - **Trần Hoàng Nam** (Cố vấn Dịch vụ)
  3. `warehouse` - **Lê Văn Hùng** (Thủ kho Phụ tùng)
  4. `tech.hung` - **Phạm Quốc Hưng** (Kỹ thuật viên Máy - Gầm, hoa hồng 12%) *(kèm thêm 2 Kỹ thuật viên Điện & Đồng sơn)*
- **Master Data chuẩn Gara Việt Nam:** 15 khách hàng (10 Cá nhân, 3 Doanh nghiệp vận tải có MST & hạn mức nợ, 2 Hãng bảo hiểm PVI & Bảo Việt), **18 xe ô tô** biển số Việt Nam (`30K-568.99`, `51K-882.15`, `43A-612.34`... các dòng Toyota Camry, Mazda CX-5, Hyundai SantaFe, Mercedes C300, VinFast VF8, Ford Everest), **6 cầu nâng**, **5 nhà cung cấp**, **50 mã phụ tùng** có vị trí kệ (trong đó có 4 mã dưới ngưỡng `MinStock` và 1 mã để `AvailableQty = 1` phục vụ test tranh chấp).
- **12 Lệnh sửa chữa (RO) trải đều khắp các trạng thái:**
  - `2` RO ở `Received` (vừa tiếp nhận xe, chờ lập báo giá).
  - `2` RO ở `Quoted` (**tích hợp sẵn nút "Mở thử Magic Link Khách hàng"** trên giao diện Demo để nhà tuyển dụng bấm duyệt trực tiếp và quan sát hiệu ứng nhảy bảng Kanban qua SignalR).
  - `2` RO ở `Approved` (đang nằm ở cột `Chờ phụ tùng` để Thủ kho vào bấm Xuất kho / Nhận hàng `BuyInPart`).
  - `2` RO ở `InProgress` (đang trên cầu nâng, trong đó 1 xe đang có báo giá phát sinh `Supplemental Quote v2` chờ duyệt).
  - `1` RO ở `QC` (chờ nghiệm thu chất lượng cuối).
  - `1` RO ở `Completed` (sẵn sàng để bấm thử Quyết toán tách nguồn `Split Payment` giữa Chủ xe và Bảo hiểm PVI).
  - `2` RO ở `Paid` (đã quyết toán xong - trong đó 1 RO đặt mốc `paid_at` lùi 185 ngày trước để bấm thử nút Trigger trên Hangfire Dashboard là sinh ngay thông báo Nhắc bảo dưỡng định kỳ).

---

## 8. LỘ TRÌNH TRIỂN KHAI & CHECKLIST NGHIỆM THU 5 PHASES

AI Agent và Chủ dự án thực hiện cuốn chiếu tuần tự theo **5 Phases**. Kết thúc mỗi Phase bắt buộc biên dịch sạch (`0 errors`) và vượt qua kiểm thử trước khi bước sang Phase tiếp theo:

### Phase 1: Foundation, Clean Architecture, Auth/RBAC, Audit Log & Master Data (CRM + Vehicles + Parts Catalog)
- [ ] Khởi tạo Repo 1 `E:\Code\garageflow\garageflow-backend`: `GarageFlow.sln` (4 tầng Clean Architecture + 2 Test projects), `docker-compose.yml` (`postgres:16-alpine`, `minio`, `minio-init`), cấu hình EF Core 8 Npgsql (`UseSnakeCaseNamingConvention`, khóa đồng thời `xmin`), CORS Policy cho Polyrepo và sinh Migration khởi tạo đủ 18 bảng.
- [ ] Xây dựng JWT Authentication, 4 Role Policies, API **1-Click Demo Login**, Global Exception Handler (`RFC 7807`) và `AuditableEntitySaveChangesInterceptor`.
- [ ] Hoàn thiện Backend APIs cho Module 1 (`Customers`, `Vehicles`, tra cứu nhanh biển số kèm lịch sử ODO & bảo hành) cùng danh mục nền (`Suppliers`, `Parts`, `ServiceBays`).
- [ ] Khởi tạo Repo 2 `E:\Code\garageflow\garageflow-frontend` (React 19 + TypeScript + Vite + Tailwind + shadcn/ui): cấu trúc tách bundle `apps/erp` & `apps/dvi-portal`, cấu hình `.env`, màn hình **1-Click Demo Login**, khung điều hướng phân quyền theo Role, giao diện Quản lý Khách hàng, Hồ sơ Xe & Tra cứu biển số.

### Phase 2: Core RO State Machine, Hybrid Inventory, Stock Ledger & Automated Concurrency Tests
- [ ] Hiện thực đầy đủ trong `garageflow-backend`: Aggregate `RepairOrder` (State Machine 9 trạng thái), `RoQuoteRevision` (bản gốc v1 & phát sinh v2+), `RoLineItem` (3 loại hạng mục, công thức tính tiền/VAT/chiết khấu trần 5%, Price & Cost Snapshotting).
- [ ] Hiện thực đầy đủ nghiệp vụ Kho Phụ tùng Lai (`PurchaseReceipt` cập nhật WAC + sinh `AP`, `Reserve`, `IssueToRO` khóa giá vốn, `ReceiveBuyIn` sinh `AP`, hoàn trả kho một phần `Partial Return`, kiểm kê `Admin Stock Adjustment`) gắn chặt với sổ cái bất biến `stock_ledger`.
- [ ] Viết và chạy pass 100% bộ **`GarageFlow.Domain.UnitTests`** và **`GarageFlow.IntegrationTests`** (`Testcontainers.PostgreSql` kiểm chứng 10 luồng tranh chấp `xmin` trên phụ tùng cuối cùng + kiểm chứng RBAC Physical DTO Masking).

### Phase 3: MinIO Storage, Mobile DVI Customer Portal (Magic Link) & Real-time Workshop Kanban (SignalR)
- [ ] Tích hợp `MinioS3StorageService` (Presigned Upload/Download URL) lưu trữ ảnh 4 góc xe lúc tiếp nhận và ảnh/video minh chứng lỗi DVI.
- [ ] Hoàn thiện trên cả 2 repo (`garageflow-backend` & `garageflow-frontend`): luồng Tiếp nhận xe, Lập báo giá trực quan và **Cổng duyệt báo giá Mobile-first (`/quote/:token`)** (phân nhóm Red/Yellow/Green, tự tích chọn hạng mục, xác thực 4 số cuối SĐT, Idempotency & Graceful Shortage Fallback).
- [ ] Xây dựng `WorkshopHub` (SignalR hỗ trợ xác thực JWT cross-origin) và hoàn thiện trên `garageflow-frontend`: **Bảng Kanban 5 cột thời gian thực**, Quản lý Cầu nâng, Màn hình Xuất kho cho Thủ kho, và **Màn hình riêng cho Kỹ thuật viên** (ẩn 100% giá tiền, bấm `Bắt đầu / Hoàn thành`).

### Phase 4: Finance (`Split Payment`, `AR/AP`), QuestPDF (3 Mẫu), Executive Dashboard & Hangfire Jobs
- [ ] Hiện thực hóa luồng Quyết toán tách nguồn tiền (`Split Payment`), kiểm tra hạn mức công nợ (`CreditLimit`), quản lý Sổ Phải thu (`AR` + duyệt chế tài `WriteOff`) & Sổ Phải trả (`AP`), hủy hóa đơn có kiểm toán (`Void Invoice`).
- [ ] Thiết kế 3 mẫu chứng từ PDF chuyên nghiệp bằng **QuestPDF** nhúng font tiếng Việt (`Quote PDF` có mã QR Magic Link trỏ đúng domain `garageflow-frontend`, `Job Card PDF` ẩn sạch giá cho thợ, `Settlement Invoice PDF`).
- [ ] Xây dựng **Executive Dashboard** cho `Admin` (Doanh thu thuần vs. **Lãi thực `NetProfit`**, bảng hoa hồng Kỹ thuật viên, cảnh báo phụ tùng dưới `MinStock`, công nợ quá hạn, trình tra cứu `AuditLogs`).
- [ ] Cấu hình **Hangfire** + Dashboard `/hangfire` chạy 2 Recurring Jobs (`ExpireStaleQuotesJob` quá hạn 7 ngày & `MaintenanceReminderScanJob` nhắc bảo dưỡng 180 ngày) kèm kiểm thử tích hợp luồng quyết toán.

### Phase 5: Rich Seed Data, End-to-End Verification & Dual-Repo Portfolio Packaging
- [ ] Hoàn thiện `DemoDataSeeder` trong `garageflow-backend` nạp tự động 18 xe, 50 phụ tùng, 12 RO rải đều đủ trạng thái + bộ ảnh mẫu trên MinIO + nút mở nhanh Magic Link Demo.
- [ ] Hoàn thiện `Dockerfile` tối ưu multi-stage và `docker-compose.yml` độc lập cho cả `garageflow-backend` lẫn `garageflow-frontend` (kết nối mượt mà qua mạng Docker `garageflow-network` hoặc biến môi trường).
- [ ] Biên soạn `README.md` chuẩn Portfolio kỹ sư cấp cao cho từng repo (`garageflow-backend/README.md` tập trung vào Domain Modeling, Concurrency, Clean Architecture & Tests; `garageflow-frontend/README.md` tập trung vào Real-time Kanban, Mobile DVI UX, Role-based UI & Code Splitting), kèm kịch bản thuyết trình Demo 5 phút liên kết chéo giữa 2 repo.
