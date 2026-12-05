# GarageFlow ERP — Backend (.NET 8 Clean Architecture)

**GarageFlow ERP** is a production-oriented Vertical ERP backend engineered for multi-bay automotive repair and maintenance workshops. Built with **.NET 8 LTS (C# 12)**, **Clean Architecture**, **CQRS (MediatR + FluentValidation)**, **PostgreSQL 16**, **MinIO (S3)**, **SignalR**, **QuestPDF**, and **Hangfire**.

> **Polyrepo Architecture:** `garageflow-backend` runs autonomously as an independent Git repository on port `5000` (API + SignalR + Swagger + Hangfire), designed to pair with `garageflow-frontend` (React 19 + TypeScript) via explicit CORS and environment-configured endpoints.

---

## Architecture Overview

### Clean Architecture & CQRS Layering

```mermaid
flowchart LR
    Client["Client / SPA / DVI Mobile Portal"] --> API["GarageFlow.Api\nControllers, SignalR Hub, JWT RBAC,\nRFC 7807 Exception Handler, Rate Limiting"]
    API --> App["GarageFlow.Application\nMediatR CQRS, FluentValidation,\nRole-Shaped DTOs (Physical Masking)"]
    App --> Domain["GarageFlow.Domain\nRich Aggregates, 9-State RO Machine,\nMoney/VAT/WAC/NetProfit Invariants"]
    Infra["GarageFlow.Infrastructure\nEF Core 8 (Npgsql snake_case + xmin),\nMinIO S3, QuestPDF, Hangfire Jobs"] --> App
    Infra --> Domain
    API --> Infra
    Infra --> PG[("PostgreSQL 16\n18 Tables + hangfire schema")]
    Infra --> MinIO[("MinIO S3\ngarageflow-media")]
```

### Repair Order 9-State Machine & 5-Column Kanban

```mermaid
stateDiagram-v2
    [*] --> Received : Vehicle Intake (ODO + 4 Corners)
    Received --> Quoted : Send Quote v1 (256-bit Magic Link)
    Received --> Cancelled : Cancel before quote

    Quoted --> Approved : Customer DVI Approve (Reserve Stock)
    Quoted --> Expired : 7-Day Hangfire Job
    Quoted --> Cancelled : Customer Decline / Cancel

    Expired --> Quoted : Re-quote & Resend
    Expired --> Cancelled : Close Expired RO

    Approved --> InProgress : Assign Service Bay (Occupy)
    Approved --> Cancelled : Cancel (Auto Release ReservedQty)

    InProgress --> QC : All Parts Issued + Labor Done + No Sent v2+
    QC --> InProgress : QC Fail (Rework)
    QC --> Completed : QC Pass (Accrue Tech Commission + Warranty)
    Completed --> Paid : Split Payment Checkout (Invoice + AR + NetProfit)
    Paid --> Completed : Admin Void Invoice (AuditLog + Reopen)
```

| Kanban Column | `KanbanStage` | Automatic Mapping Rule |
| :--- | :--- | :--- |
| **Chờ duyệt** | `WaitingQuote` / `WaitingApproval` | `Received`, `Quoted`, or `InProgress` with a `Sent` supplemental quote `v2+` |
| **Chờ phụ tùng** | `WaitingParts` | `Approved` or `InProgress` with `Reserved`, `Shortage`, `OrderedBuyIn`, or `ReturnPending` parts |
| **Đang trên cầu** | `OnBay` | `InProgress` with all parts fulfilled and mechanics working on bay |
| **Kiểm tra QC** | `QualityCheck` | `QC` (bay automatically released) |
| **Sẵn sàng giao** | `ReadyForPickup` | `Completed` (awaiting split-payment checkout to `Paid` / `Closed`) |

---

## Key Engineering Highlights

1. **PostgreSQL `xmin` Optimistic Concurrency Control:**
   - Every concurrency-sensitive aggregate (`Part`, `RepairOrder`, `RoQuoteRevision`, `RoLineItem`, `ServiceBay`, `Customer`, `Supplier`, `Invoice`, `AccountsReceivable`, `AccountsPayable`) maps `uint Version` to PostgreSQL's system `xmin` column via `.IsRowVersion()`.
   - Simultaneous parallel approvals or stock issues against the final unit of stock resolve deterministically without negative inventory or server `500` errors.
2. **Immutable Stock Ledger & Moving Weighted Average Cost (WAC):**
   - `OnHandQty` and `ReservedQty` on `parts` are guarded by domain invariants and PostgreSQL `CHECK (on_hand_qty >= 0 AND reserved_qty >= 0 AND on_hand_qty >= reserved_qty)`.
   - Every movement (`PurchaseIn`, `ReserveForRO`, `ReleaseReserve`, `IssueToRO`, `ReturnFromRO`, `AdjustmentIn`, `AdjustmentOut`) writes an append-only row in `stock_ledger`, keeping `SUM(on_hand_delta) == on_hand_qty` and `SUM(reserved_delta) == reserved_qty`.
3. **Two-Phase Price & Cost Snapshotting:**
   - Customer sell prices (`UnitPriceSnapshot`) lock upon quote approval.
   - Stock part cost (`UnitCostSnapshot`) locks exclusively to `Part.WeightedAvgCost` at the exact transaction when WarehouseKeeper executes `IssueToRO` (avoiding stale quote-time cost distortion).
4. **Physical DTO Masking (Zero Sensitive Leakage):**
   - Role separation is enforced at the C# type system level (`AdminRoDetailDto`, `AdvisorRoDetailDto`, `WarehouseRoDetailDto`, `TechnicianRoDetailDto`):
     - `ServiceAdvisor` never receives `EstimatedUnitCost`, `UnitCostSnapshot`, `WeightedAvgCost`, `CommissionAmountSnapshot`, or `NetProfitSnapshot`.
     - `Technician` receives zero monetary fields (no prices, discounts, VAT, totals, or costs).
5. **Bot-Safe DVI Magic Link, Idempotency & Graceful Shortage Fallback:**
   - Tokens are 256-bit cryptographically random `Base64Url` strings; the database persists only the 64-character `SHA-256` hex digest (`DemoRawToken` is populated solely for seeded demo records).
   - `GET /api/v1/dvi-portal/{token}` is strictly read-only so link-preview bots (Zalo, Messenger, iMessage) cannot consume or invalidate customer links.
   - `POST /api/v1/dvi-portal/{token}/approve` verifies the owner's last 4 phone digits, enforces `Idempotency-Key` replay safety, and applies **Graceful Shortage Fallback** (marking out-of-stock lines as `Shortage` while still approving the RO and emitting `PartShortageDetected` over SignalR).
6. **Split Payment, AR/AP & Claim Write-Off `NetProfit`:**
   - Supports multi-payer checkout (`Cash`, `BankTransfer`, `Card`, `ReceivableCredit`) with strict credit-limit enforcement (`CREDIT_LIMIT_EXCEEDED`).
   - Insurance claim deductions (`AR_ClaimWriteOff`, Admin-only with mandatory `AuditLog`) increase `Invoice.ClaimAdjustmentAmount` and automatically recalculate `Invoice.NetProfitSnapshot` (excluding output VAT).
7. **QuestPDF Vietnamese Documents in Linux Containers:**
   - Generates 3 role-aware A4 PDFs (`quote` with embedded Magic Link QR code, `job-card` with zero pricing fields, `invoice` with split-payment & warranty breakdown) using embedded `Roboto-Regular.ttf` and `Roboto-Bold.ttf` (`Assets/Fonts/`).
8. **Hangfire Recurring Jobs with `TimeProvider` Testability:**
   - `ExpireStaleQuotesJob` (`0 1 * * *` UTC) expires unapproved quotes after 7 days.
   - `MaintenanceReminderScanJob` (`0 2 * * *` UTC) generates `Pending` reminders when a vehicle's latest `Paid` RO crosses 180 days or mileage thresholds.

---

## One-Command Docker Quickstart

Start the full 4-container stack (`postgres`, `minio`, `minio-init`, `garageflow-api`) with a single command:

```bash
docker compose up -d --build
```

On first boot, `garageflow-api` automatically applies EF Core migrations, creates the Hangfire schema, uploads sample PNG intake/DVI images to MinIO (`garageflow-media`), and seeds the full Vietnamese demo dataset.

### Service Endpoints

| Service | URL | Notes |
| :--- | :--- | :--- |
| **Health Check** | `http://localhost:5000/health` | Anonymous JSON DB connectivity check |
| **Swagger / OpenAPI** | `http://localhost:5000/swagger` | Interactive API documentation & JWT auth |
| **Hangfire Dashboard** | `http://localhost:5000/hangfire` | Trigger `expire-stale-quotes` or `maintenance-reminder-scan` |
| **SignalR Hub** | `http://localhost:5000/hubs/workshop` | Supports `?access_token=<jwt>` for cross-origin WebSockets |
| **MinIO S3 API / Console** | `http://localhost:9000` / `http://localhost:9001` | Credentials: `garageflow` / `garageflow_minio_password` |

---

## Demo Accounts & Seeded Dataset

### 1-Click Demo Login Accounts (Password: `Password123!`)

| Username | Full Name | Role | Scope / Highlight |
| :--- | :--- | :--- | :--- |
| `admin` | Nguyễn Minh Quân | `Admin` | Full visibility: WAC costs, `NetProfit`, discount override, invoice void, AR write-off, Audit Logs |
| `advisor` | Trần Hoàng Nam | `ServiceAdvisor` | Intake, DVI quoting (max 5% discount), Kanban, QC review, Split-Payment checkout |
| `warehouse` | Lê Văn Hùng | `WarehouseKeeper` | Purchase receipts (WAC), RO stock issue, Buy-In receive, partial return confirm, stock ledger |
| `tech.hung` | Phạm Quốc Hưng | `Technician` (12%) | Mechanic task board (`Máy - Gầm`), zero monetary fields, start/complete tasks |

*Additional seeded technicians (non-demo switcher):* `tech.tuan` (Điện - Điều hòa, 12%) and `tech.minh` (Đồng - Sơn, 10%).

### Seeded Vietnamese Garage Dataset

- **15 Customers:** 10 Individual owners, 3 Corporate fleets (`Vận tải Sao Việt`, `TM Hoàng Gia`, `Logistics Đông Á`) with `TaxCode` & `CreditLimit`, 2 Insurance companies (`PVI`, `Bảo Việt`).
- **18 Vehicles:** Realistic Vietnamese plates (`30K-568.99`, `51K-882.15`, `43A-612.34`, `30H-901.55`, `51H-339.88`, etc.).
- **6 Service Bays & 5 Suppliers** (`BAY-01`..`BAY-06`, `NCC-01`..`NCC-05`).
- **50 Automotive Parts:** Categorized with OEM codes & shelf locations, backed by purchase receipts and balanced `stock_ledger` entries (includes 5 low-stock parts below `MinStock` and `PT-SUS-SHK01` at exact `AvailableQty = 1` for live contention demos).
- **12 Repair Orders (`RO-DEMO-0001` .. `RO-DEMO-0012`):**
  - `2` `Received` (ready to draft quotes)
  - `2` `Quoted` (with `DemoMagicLinkPath` for 1-click DVI approval: `/quote/demo-quote-cx5-51k88215-v1` [phone last4: `4321`] and `/quote/demo-quote-santafe-43a61234-v1` [phone last4: `7890`])
  - `2` `Approved` (`WaitingParts` with both `Reserved` StockParts and `OrderedBuyIn` BuyInParts)
  - `2` `InProgress` (occupying `BAY-03` & `BAY-04`; `RO-DEMO-0008` has Supplemental Quote v2 `Sent` at `/quote/demo-supp-c300-51h33988-v2` [phone last4: `5678`])
  - `1` `QC` (all parts issued & labor completed, ready for QC Pass/Fail)
  - `1` `Completed` (`RO-DEMO-0010` VinFast VF 8 ready for Split-Payment checkout with Customer + PVI Insurance)
  - `2` `Paid` (`RO-DEMO-0011` Camry with active warranty & PVI AR; `RO-DEMO-0012` Tucson paid 185 days ago with no reminder yet — click **Trigger Now** on `maintenance-reminder-scan` in `/hangfire` to generate its reminder immediately).

---

## Automated Tests

Prerequisites: **.NET 8 SDK** and **Docker** (for `Testcontainers.PostgreSql` integration tests).

```bash
# Build entire solution in Release mode
dotnet build GarageFlow.sln -c Release

# Run Domain Unit Tests
dotnet test tests/GarageFlow.Domain.UnitTests/GarageFlow.Domain.UnitTests.csproj -c Release

# Run full test suite (Domain Unit Tests + Testcontainers PostgreSQL 16 Integration Tests)
dotnet test GarageFlow.sln -c Release
```
