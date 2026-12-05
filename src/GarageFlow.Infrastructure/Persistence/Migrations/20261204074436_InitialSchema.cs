using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GarageFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_logs",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    actor_role = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    entity_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    entity_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    old_values = table.Column<string>(type: "jsonb", nullable: true),
                    new_values = table.Column<string>(type: "jsonb", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "customers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    customer_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    email = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    tax_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    credit_limit = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    payment_term_days = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    current_receivable_balance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_customers", x => x.id);
                    table.CheckConstraint("ck_customers_credit_limit", "credit_limit >= 0");
                    table.CheckConstraint("ck_customers_receivable_balance", "current_receivable_balance >= 0");
                });

            migrationBuilder.CreateTable(
                name: "parts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sku = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    oem_code = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    shelf_location = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    on_hand_qty = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    reserved_qty = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    weighted_avg_cost = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false, defaultValue: 0m),
                    default_sell_price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    default_vat_rate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 10m),
                    min_stock = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    default_warranty_months = table.Column<int>(type: "integer", nullable: false, defaultValue: 6),
                    default_warranty_km = table.Column<int>(type: "integer", nullable: false, defaultValue: 10000),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_parts", x => x.id);
                    table.CheckConstraint("ck_parts_sell_price_non_negative", "default_sell_price >= 0");
                    table.CheckConstraint("ck_parts_stock_invariants", "on_hand_qty >= 0 AND reserved_qty >= 0 AND on_hand_qty >= reserved_qty");
                    table.CheckConstraint("ck_parts_wac_non_negative", "weighted_avg_cost >= 0");
                });

            migrationBuilder.CreateTable(
                name: "service_bays",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    bay_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    current_repair_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_service_bays", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "suppliers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    contact_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tax_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    payment_term_days = table.Column<int>(type: "integer", nullable: false, defaultValue: 30),
                    current_payable_balance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_suppliers", x => x.id);
                    table.CheckConstraint("ck_suppliers_payable_balance", "current_payable_balance >= 0");
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    username = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    password_hash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    full_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    email = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    role = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    default_commission_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    specialty = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    is_demo_account = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "vehicles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    license_plate = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    display_plate = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    vin = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    brand = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    model = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    model_year = table.Column<int>(type: "integer", nullable: true),
                    color = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    engine_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    latest_odo = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    last_service_paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    next_maintenance_due_date = table.Column<DateOnly>(type: "date", nullable: true),
                    next_maintenance_odo = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicles", x => x.id);
                    table.CheckConstraint("ck_vehicles_latest_odo", "latest_odo >= 0");
                    table.ForeignKey(
                        name: "fk_vehicles_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_ledger",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    part_id = table.Column<Guid>(type: "uuid", nullable: false),
                    movement_type = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    reference_type = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    reference_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reference_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ro_line_item_id = table.Column<Guid>(type: "uuid", nullable: true),
                    on_hand_delta = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    reserved_delta = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    on_hand_balance_after = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    reserved_balance_after = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    unit_cost = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    performed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_ledger", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_ledger_parts_part_id",
                        column: x => x.part_id,
                        principalTable: "parts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_ledger_users_performed_by_user_id",
                        column: x => x.performed_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_purchase_receipts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_number = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    supplier_id = table.Column<Guid>(type: "uuid", nullable: false),
                    supplier_invoice_no = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    total_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    received_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_purchase_receipts", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_purchase_receipts_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_purchase_receipts_users_received_by_user_id",
                        column: x => x.received_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "repair_orders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ro_number = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    service_advisor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    qc_inspector_id = table.Column<Guid>(type: "uuid", nullable: true),
                    service_bay_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    kanban_stage = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    intake_odo = table.Column<int>(type: "integer", nullable: false),
                    fuel_level_percent = table.Column<short>(type: "smallint", nullable: false),
                    customer_symptoms = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    exterior_condition_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    personal_belongings_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    diagnostic_summary = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: true),
                    qc_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    subtotal_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    order_discount_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    order_discount_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    total_discount_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    discount_approved_by_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    vat_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    grand_total_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    quoted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    in_progress_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    qc_submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expired_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancel_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_repair_orders", x => x.id);
                    table.CheckConstraint("ck_ro_fuel_level", "fuel_level_percent BETWEEN 0 AND 100");
                    table.CheckConstraint("ck_ro_intake_odo", "intake_odo >= 0");
                    table.ForeignKey(
                        name: "fk_repair_orders_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_repair_orders_service_bays_service_bay_id",
                        column: x => x.service_bay_id,
                        principalTable: "service_bays",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_repair_orders_users_discount_approved_by_admin_id",
                        column: x => x.discount_approved_by_admin_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_repair_orders_users_qc_inspector_id",
                        column: x => x.qc_inspector_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_repair_orders_users_service_advisor_id",
                        column: x => x.service_advisor_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_repair_orders_vehicles_vehicle_id",
                        column: x => x.vehicle_id,
                        principalTable: "vehicles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_purchase_receipt_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    part_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    import_unit_cost = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    line_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_purchase_receipt_items", x => x.id);
                    table.CheckConstraint("ck_receipt_items_cost", "import_unit_cost >= 0");
                    table.CheckConstraint("ck_receipt_items_quantity", "quantity > 0");
                    table.ForeignKey(
                        name: "fk_stock_purchase_receipt_items_parts_part_id",
                        column: x => x.part_id,
                        principalTable: "parts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_purchase_receipt_items_stock_purchase_receipts_receip",
                        column: x => x.receipt_id,
                        principalTable: "stock_purchase_receipts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "invoices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_number = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    repair_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    subtotal_excl_vat = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    discount_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    net_revenue_excl_vat = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    vat_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    grand_total_incl_vat = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    stock_parts_cost_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    buy_in_parts_cost_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    technician_commission_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    claim_adjustment_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    net_profit_snapshot = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    issued_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    voided_by_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    voided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    void_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_invoices", x => x.id);
                    table.ForeignKey(
                        name: "fk_invoices_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_invoices_repair_orders_repair_order_id",
                        column: x => x.repair_order_id,
                        principalTable: "repair_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_invoices_users_issued_by_user_id",
                        column: x => x.issued_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_invoices_users_voided_by_admin_id",
                        column: x => x.voided_by_admin_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "maintenance_reminders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_repair_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trigger_reason = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    due_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_maintenance_reminders", x => x.id);
                    table.ForeignKey(
                        name: "fk_maintenance_reminders_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_maintenance_reminders_repair_orders_last_repair_order_id",
                        column: x => x.last_repair_order_id,
                        principalTable: "repair_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_maintenance_reminders_vehicles_vehicle_id",
                        column: x => x.vehicle_id,
                        principalTable: "vehicles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ro_intake_media",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    repair_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    slot = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    object_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    content_type = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    file_size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    caption = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    uploaded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ro_intake_media", x => x.id);
                    table.ForeignKey(
                        name: "fk_ro_intake_media_repair_orders_repair_order_id",
                        column: x => x.repair_order_id,
                        principalTable: "repair_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_ro_intake_media_users_uploaded_by_user_id",
                        column: x => x.uploaded_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ro_quote_revisions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    repair_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision_number = table.Column<int>(type: "integer", nullable: false),
                    is_supplemental = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    token_hash = table.Column<string>(type: "char(64)", nullable: true),
                    demo_raw_token = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    responded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    verified_phone_last4 = table.Column<string>(type: "char(4)", nullable: true),
                    client_ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    client_user_agent = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    customer_feedback = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    idempotency_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ro_quote_revisions", x => x.id);
                    table.ForeignKey(
                        name: "fk_ro_quote_revisions_repair_orders_repair_order_id",
                        column: x => x.repair_order_id,
                        principalTable: "repair_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_odo_histories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    repair_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    odo_reading = table.Column<int>(type: "integer", nullable: false),
                    recorded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_meter_reset_override = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_odo_histories", x => x.id);
                    table.CheckConstraint("ck_odo_histories_reading", "odo_reading >= 0");
                    table.ForeignKey(
                        name: "fk_vehicle_odo_histories_repair_orders_repair_order_id",
                        column: x => x.repair_order_id,
                        principalTable: "repair_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicle_odo_histories_users_recorded_by_user_id",
                        column: x => x.recorded_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicle_odo_histories_vehicles_vehicle_id",
                        column: x => x.vehicle_id,
                        principalTable: "vehicles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "accounts_receivable",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ar_number = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    repair_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    paid_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    write_off_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    remaining_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    due_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_accounts_receivable", x => x.id);
                    table.CheckConstraint("ck_ar_remaining_non_negative", "remaining_amount >= 0");
                    table.ForeignKey(
                        name: "fk_accounts_receivable_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_accounts_receivable_invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_accounts_receivable_repair_orders_repair_order_id",
                        column: x => x.repair_order_id,
                        principalTable: "repair_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ro_line_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    repair_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quote_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_item_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    dvi_risk_level = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    is_mandatory = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    is_warranty_rework = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    approval_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    part_id = table.Column<Guid>(type: "uuid", nullable: true),
                    supplier_id = table.Column<Guid>(type: "uuid", nullable: true),
                    technician_id = table.Column<Guid>(type: "uuid", nullable: true),
                    item_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    item_name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    dvi_finding_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    reserved_qty = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    issued_qty = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    estimated_unit_cost = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false, defaultValue: 0m),
                    unit_cost_snapshot = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false, defaultValue: 0m),
                    unit_price_snapshot = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    discount_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    discount_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    net_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    vat_rate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 8m),
                    vat_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    total_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    commission_percent_snapshot = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    commission_amount_snapshot = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    fulfillment_status = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    labor_task_status = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    warranty_months = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    warranty_km = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    warranty_expires_at = table.Column<DateOnly>(type: "date", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ro_line_items", x => x.id);
                    table.CheckConstraint("ck_ro_items_discount_percent", "discount_percent BETWEEN 0 AND 100");
                    table.CheckConstraint("ck_ro_items_issued_qty", "issued_qty >= 0");
                    table.CheckConstraint("ck_ro_items_quantity", "quantity > 0");
                    table.CheckConstraint("ck_ro_items_reserved_qty", "reserved_qty >= 0");
                    table.CheckConstraint("ck_ro_items_unit_price", "unit_price_snapshot >= 0");
                    table.ForeignKey(
                        name: "fk_ro_line_items_parts_part_id",
                        column: x => x.part_id,
                        principalTable: "parts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ro_line_items_repair_orders_repair_order_id",
                        column: x => x.repair_order_id,
                        principalTable: "repair_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_ro_line_items_ro_quote_revisions_quote_revision_id",
                        column: x => x.quote_revision_id,
                        principalTable: "ro_quote_revisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ro_line_items_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ro_line_items_users_technician_id",
                        column: x => x.technician_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payment_allocations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payer_type = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    payer_customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_method = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    transaction_ref = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    receivable_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recorded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payment_allocations", x => x.id);
                    table.CheckConstraint("ck_payment_allocations_amount", "amount > 0");
                    table.ForeignKey(
                        name: "fk_payment_allocations_accounts_receivables_receivable_id",
                        column: x => x.receivable_id,
                        principalTable: "accounts_receivable",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payment_allocations_customers_payer_customer_id",
                        column: x => x.payer_customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payment_allocations_invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_payment_allocations_users_recorded_by_user_id",
                        column: x => x.recorded_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "accounts_payable",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ap_number = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    supplier_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    purchase_receipt_id = table.Column<Guid>(type: "uuid", nullable: true),
                    repair_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ro_line_item_id = table.Column<Guid>(type: "uuid", nullable: true),
                    original_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    paid_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    remaining_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    due_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_accounts_payable", x => x.id);
                    table.CheckConstraint("ck_ap_remaining_non_negative", "remaining_amount >= 0");
                    table.ForeignKey(
                        name: "fk_accounts_payable_repair_orders_repair_order_id",
                        column: x => x.repair_order_id,
                        principalTable: "repair_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_accounts_payable_ro_line_items_ro_line_item_id",
                        column: x => x.ro_line_item_id,
                        principalTable: "ro_line_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_accounts_payable_stock_purchase_receipts_purchase_receipt_id",
                        column: x => x.purchase_receipt_id,
                        principalTable: "stock_purchase_receipts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_accounts_payable_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ro_line_item_media",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ro_line_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    media_type = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    object_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    content_type = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    caption = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ro_line_item_media", x => x.id);
                    table.ForeignKey(
                        name: "fk_ro_line_item_media_ro_line_items_ro_line_item_id",
                        column: x => x.ro_line_item_id,
                        principalTable: "ro_line_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "debt_settlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    settlement_type = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    receivable_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payable_id = table.Column<Guid>(type: "uuid", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    payment_method = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    reference_no = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    processed_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    notes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_debt_settlements", x => x.id);
                    table.CheckConstraint("ck_debt_settlements_amount", "amount > 0");
                    table.ForeignKey(
                        name: "fk_debt_settlements_accounts_payables_payable_id",
                        column: x => x.payable_id,
                        principalTable: "accounts_payable",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_debt_settlements_accounts_receivables_receivable_id",
                        column: x => x.receivable_id,
                        principalTable: "accounts_receivable",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_debt_settlements_users_processed_by_user_id",
                        column: x => x.processed_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_accounts_payable_purchase_receipt_id",
                table: "accounts_payable",
                column: "purchase_receipt_id");

            migrationBuilder.CreateIndex(
                name: "ix_accounts_payable_repair_order_id",
                table: "accounts_payable",
                column: "repair_order_id");

            migrationBuilder.CreateIndex(
                name: "ix_accounts_payable_ro_line_item_id",
                table: "accounts_payable",
                column: "ro_line_item_id");

            migrationBuilder.CreateIndex(
                name: "ix_accounts_payable_supplier_id",
                table: "accounts_payable",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ux_accounts_payable_number",
                table: "accounts_payable",
                column: "ap_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_accounts_receivable_customer_id",
                table: "accounts_receivable",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_accounts_receivable_invoice_id",
                table: "accounts_receivable",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "ix_accounts_receivable_repair_order_id",
                table: "accounts_receivable",
                column: "repair_order_id");

            migrationBuilder.CreateIndex(
                name: "ux_accounts_receivable_number",
                table: "accounts_receivable",
                column: "ar_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_created_at",
                table: "audit_logs",
                column: "created_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_entity",
                table: "audit_logs",
                columns: new[] { "entity_name", "entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_customers_phone",
                table: "customers",
                column: "phone");

            migrationBuilder.CreateIndex(
                name: "ix_customers_type",
                table: "customers",
                column: "customer_type");

            migrationBuilder.CreateIndex(
                name: "ux_customers_code",
                table: "customers",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_debt_settlements_payable_id",
                table: "debt_settlements",
                column: "payable_id");

            migrationBuilder.CreateIndex(
                name: "ix_debt_settlements_processed_by_user_id",
                table: "debt_settlements",
                column: "processed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_debt_settlements_receivable_id",
                table: "debt_settlements",
                column: "receivable_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_customer_id",
                table: "invoices",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_issued_by_user_id",
                table: "invoices",
                column: "issued_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_voided_by_admin_id",
                table: "invoices",
                column: "voided_by_admin_id");

            migrationBuilder.CreateIndex(
                name: "ux_invoices_active_ro",
                table: "invoices",
                column: "repair_order_id",
                unique: true,
                filter: "status = 'Issued'");

            migrationBuilder.CreateIndex(
                name: "ux_invoices_number",
                table: "invoices",
                column: "invoice_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_maintenance_reminders_customer_id",
                table: "maintenance_reminders",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_maintenance_reminders_last_repair_order_id",
                table: "maintenance_reminders",
                column: "last_repair_order_id");

            migrationBuilder.CreateIndex(
                name: "ux_reminder_vehicle_ro",
                table: "maintenance_reminders",
                columns: new[] { "vehicle_id", "last_repair_order_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_parts_low_stock",
                table: "parts",
                columns: new[] { "on_hand_qty", "min_stock" },
                filter: "is_active = true");

            migrationBuilder.CreateIndex(
                name: "ix_parts_oem",
                table: "parts",
                column: "oem_code");

            migrationBuilder.CreateIndex(
                name: "ux_parts_sku",
                table: "parts",
                column: "sku",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_payment_allocations_invoice_id",
                table: "payment_allocations",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "ix_payment_allocations_payer_customer_id",
                table: "payment_allocations",
                column: "payer_customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_payment_allocations_receivable_id",
                table: "payment_allocations",
                column: "receivable_id");

            migrationBuilder.CreateIndex(
                name: "ix_payment_allocations_recorded_by_user_id",
                table: "payment_allocations",
                column: "recorded_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_repair_orders_discount_approved_by_admin_id",
                table: "repair_orders",
                column: "discount_approved_by_admin_id");

            migrationBuilder.CreateIndex(
                name: "ix_repair_orders_qc_inspector_id",
                table: "repair_orders",
                column: "qc_inspector_id");

            migrationBuilder.CreateIndex(
                name: "ix_repair_orders_service_advisor_id",
                table: "repair_orders",
                column: "service_advisor_id");

            migrationBuilder.CreateIndex(
                name: "ix_repair_orders_service_bay_id",
                table: "repair_orders",
                column: "service_bay_id");

            migrationBuilder.CreateIndex(
                name: "ix_ro_customer",
                table: "repair_orders",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_ro_quoted_expiry",
                table: "repair_orders",
                column: "quoted_at",
                filter: "status = 'Quoted'");

            migrationBuilder.CreateIndex(
                name: "ix_ro_status_kanban",
                table: "repair_orders",
                columns: new[] { "status", "kanban_stage" });

            migrationBuilder.CreateIndex(
                name: "ix_ro_vehicle_received",
                table: "repair_orders",
                columns: new[] { "vehicle_id", "received_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ux_repair_orders_ro_number",
                table: "repair_orders",
                column: "ro_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ro_intake_media_repair_order_id",
                table: "ro_intake_media",
                column: "repair_order_id");

            migrationBuilder.CreateIndex(
                name: "ix_ro_intake_media_uploaded_by_user_id",
                table: "ro_intake_media",
                column: "uploaded_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_ro_line_item_media_ro_line_item_id",
                table: "ro_line_item_media",
                column: "ro_line_item_id");

            migrationBuilder.CreateIndex(
                name: "ix_ro_items_part",
                table: "ro_line_items",
                column: "part_id");

            migrationBuilder.CreateIndex(
                name: "ix_ro_items_ro",
                table: "ro_line_items",
                column: "repair_order_id");

            migrationBuilder.CreateIndex(
                name: "ix_ro_items_tech",
                table: "ro_line_items",
                columns: new[] { "technician_id", "labor_task_status" });

            migrationBuilder.CreateIndex(
                name: "ix_ro_line_items_quote_revision_id",
                table: "ro_line_items",
                column: "quote_revision_id");

            migrationBuilder.CreateIndex(
                name: "ix_ro_line_items_supplier_id",
                table: "ro_line_items",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ux_quote_rev_token_hash",
                table: "ro_quote_revisions",
                column: "token_hash",
                unique: true,
                filter: "token_hash IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_ro_quote_revision_no",
                table: "ro_quote_revisions",
                columns: new[] { "repair_order_id", "revision_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_service_bays_code",
                table: "service_bays",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_ledger_part_time",
                table: "stock_ledger",
                columns: new[] { "part_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_stock_ledger_performed_by_user_id",
                table: "stock_ledger",
                column: "performed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_ledger_ref",
                table: "stock_ledger",
                columns: new[] { "reference_type", "reference_id" });

            migrationBuilder.CreateIndex(
                name: "ix_stock_purchase_receipt_items_part_id",
                table: "stock_purchase_receipt_items",
                column: "part_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_purchase_receipt_items_receipt_id",
                table: "stock_purchase_receipt_items",
                column: "receipt_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_purchase_receipts_received_by_user_id",
                table: "stock_purchase_receipts",
                column: "received_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_purchase_receipts_supplier_id",
                table: "stock_purchase_receipts",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ux_stock_purchase_receipts_number",
                table: "stock_purchase_receipts",
                column: "receipt_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_suppliers_code",
                table: "suppliers",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_users_username",
                table: "users",
                column: "username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_odo_histories_vehicle",
                table: "vehicle_odo_histories",
                columns: new[] { "vehicle_id", "recorded_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_odo_histories_recorded_by_user_id",
                table: "vehicle_odo_histories",
                column: "recorded_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_odo_histories_repair_order_id",
                table: "vehicle_odo_histories",
                column: "repair_order_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicles_customer_id",
                table: "vehicles",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicles_next_maint",
                table: "vehicles",
                column: "next_maintenance_due_date");

            migrationBuilder.CreateIndex(
                name: "ux_vehicles_license_plate",
                table: "vehicles",
                column: "license_plate",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_vehicles_vin",
                table: "vehicles",
                column: "vin",
                unique: true,
                filter: "vin IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_logs");

            migrationBuilder.DropTable(
                name: "debt_settlements");

            migrationBuilder.DropTable(
                name: "maintenance_reminders");

            migrationBuilder.DropTable(
                name: "payment_allocations");

            migrationBuilder.DropTable(
                name: "ro_intake_media");

            migrationBuilder.DropTable(
                name: "ro_line_item_media");

            migrationBuilder.DropTable(
                name: "stock_ledger");

            migrationBuilder.DropTable(
                name: "stock_purchase_receipt_items");

            migrationBuilder.DropTable(
                name: "vehicle_odo_histories");

            migrationBuilder.DropTable(
                name: "accounts_payable");

            migrationBuilder.DropTable(
                name: "accounts_receivable");

            migrationBuilder.DropTable(
                name: "ro_line_items");

            migrationBuilder.DropTable(
                name: "stock_purchase_receipts");

            migrationBuilder.DropTable(
                name: "invoices");

            migrationBuilder.DropTable(
                name: "parts");

            migrationBuilder.DropTable(
                name: "ro_quote_revisions");

            migrationBuilder.DropTable(
                name: "suppliers");

            migrationBuilder.DropTable(
                name: "repair_orders");

            migrationBuilder.DropTable(
                name: "service_bays");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "vehicles");

            migrationBuilder.DropTable(
                name: "customers");
        }
    }
}
