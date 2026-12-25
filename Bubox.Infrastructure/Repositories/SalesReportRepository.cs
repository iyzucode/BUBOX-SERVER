using Dapper;
using Bubox.Domain.Interfaces;
using Bubox.Infrastructure.Data;

namespace Bubox.Infrastructure.Repositories;

/// <summary>
/// Sumber data Laporan Penjualan. Penjualan = pesanan yang benar-benar dibayar (orders.paid_at terisi).
/// Uang yang masuk setelah pesanan batal / kedaluwarsa (payments.needs_review) tidak mengisi orders.paid_at,
/// jadi tidak ikut terhitung.
/// </summary>
public class SalesReportRepository(IDbConnectionFactory connectionFactory) : ISalesReportRepository
{
    private const string PaidInRange = """
        o.paid_at >= @FromUtc AND o.paid_at < @ToUtc
        AND (@FulfillmentType::text IS NULL OR o.fulfillment_type = @FulfillmentType)
        """;

    private const string DayNotCancelled = "d.status_code NOT IN ('CANCELLED', 'CANCELLED_BY_ADMIN')";

    private const string DeliveredInRange = $"""
        o.paid_at IS NOT NULL
        AND d.delivery_date >= @DateFrom::date AND d.delivery_date <= @DateTo::date
        AND {DayNotCancelled}
        AND (@FulfillmentType::text IS NULL OR o.fulfillment_type = @FulfillmentType)
        """;

    // Sama dengan DayRefund.Suggest di Application
    private const string SuggestedRefund =
        "ROUND(d.day_subtotal - COALESCE(o.discount_amount * d.day_subtotal / NULLIF(o.subtotal, 0), 0))";

    public async Task<IReadOnlyList<SalesDayRow>> GetDailySalesAsync(SalesReportRange range)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = $"""
            SELECT
                (o.paid_at AT TIME ZONE @TimeZoneId)::date AS Date,
                COUNT(*)::int AS Orders,
                SUM(o.subtotal) AS MenuSales,
                SUM(o.discount_amount) AS Discount,
                SUM(o.delivery_fee) AS DeliveryFee,
                SUM(o.service_fee) AS ServiceFee,
                SUM(o.tax_amount) AS Tax
            FROM orders o
            WHERE {PaidInRange}
            GROUP BY 1
            ORDER BY 1;
            """;
        return (await connection.QueryAsync<SalesDayRow>(sql, range)).ToList();
    }

    public async Task<IReadOnlyList<SalesPortionRow>> GetDailyPortionsAsync(SalesReportRange range)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = $"""
            SELECT d.delivery_date AS Date, SUM(i.qty)::int AS Portions
            FROM orders o
            JOIN order_days d ON d.order_id = o.id
            JOIN order_items i ON i.order_day_id = d.id
            WHERE {DeliveredInRange}
            GROUP BY d.delivery_date;
            """;
        return (await connection.QueryAsync<SalesPortionRow>(sql, range)).ToList();
    }

    public async Task<IReadOnlyList<SalesCostRow>> GetDailyCostsAsync(SalesReportRange range)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = $"""
            SELECT
                (o.paid_at AT TIME ZONE @TimeZoneId)::date AS Date,
                COALESCE(SUM(i.qty * i.unit_cost), 0) AS Cost,
                COALESCE(SUM(i.qty) FILTER (WHERE i.unit_cost IS NULL), 0)::int AS PortionsWithoutCost
            FROM orders o
            JOIN order_days d ON d.order_id = o.id
            JOIN order_items i ON i.order_day_id = d.id
            WHERE {PaidInRange} AND {DayNotCancelled}
            GROUP BY 1;
            """;
        return (await connection.QueryAsync<SalesCostRow>(sql, range)).ToList();
    }

    public async Task<IReadOnlyList<SalesRefundRow>> GetRefundsAsync(SalesReportRange range)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = $"""
            SELECT
                d.refunded_at AS RefundedAt,
                o.order_number AS OrderNumber,
                u.full_name AS CustomerName,
                d.delivery_date AS DeliveryDate,
                COALESCE(d.refund_amount, {SuggestedRefund}) AS Amount,
                d.refund_amount IS NULL AS IsEstimated,
                d.refund_note AS Note
            FROM order_days d
            JOIN orders o ON o.id = d.order_id
            JOIN users u ON u.id = o.user_id
            WHERE d.refunded_at >= @FromUtc AND d.refunded_at < @ToUtc
              AND o.paid_at IS NOT NULL
              AND (@FulfillmentType::text IS NULL OR o.fulfillment_type = @FulfillmentType)
            ORDER BY d.refunded_at, o.order_number;
            """;
        return (await connection.QueryAsync<SalesRefundRow>(sql, range)).ToList();
    }

    public async Task<IReadOnlyList<SalesMenuRow>> GetMenuSalesAsync(SalesReportRange range)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = $"""
            WITH sold AS (
                SELECT i.menu_id,
                       MAX(i.menu_name) AS menu_name,
                       MAX(i.category_name) AS category_name,
                       SUM(i.qty)::int AS portions,
                       SUM(i.line_total) AS sales,
                       CASE WHEN COUNT(*) = COUNT(i.unit_cost) THEN SUM(i.qty * i.unit_cost) END AS cost
                FROM orders o
                JOIN order_days d ON d.order_id = o.id
                JOIN order_items i ON i.order_day_id = d.id
                WHERE {DeliveredInRange}
                GROUP BY i.menu_id
            )
            SELECT
                COALESCE(m.id, s.menu_id) AS MenuId,
                COALESCE(m.name, s.menu_name) AS MenuName,
                COALESCE(k.name, s.category_name, '-') AS CategoryName,
                COALESCE(s.portions, 0) AS Portions,
                COALESCE(s.sales, 0) AS Sales,
                s.cost AS Cost,
                COALESCE(m.is_active AND NOT m.is_deleted, FALSE) AS IsActive
            FROM sold s
            FULL JOIN menus m ON m.id = s.menu_id
            LEFT JOIN rf_menu_categories k ON k.id = m.category_id
            WHERE s.menu_id IS NOT NULL OR (m.is_active AND NOT m.is_deleted)
            ORDER BY Portions DESC, Sales DESC, MenuName;
            """;
        return (await connection.QueryAsync<SalesMenuRow>(sql, range)).ToList();
    }

    public async Task<IReadOnlyList<SalesTransactionRow>> GetTransactionsAsync(SalesReportRange range)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = $"""
            SELECT
                o.paid_at AS PaidAt,
                o.order_number AS OrderNumber,
                u.full_name AS CustomerName,
                o.fulfillment_type AS FulfillmentType,
                o.voucher_code AS VoucherCode,
                o.subtotal AS Subtotal,
                o.discount_amount AS DiscountAmount,
                o.delivery_fee AS DeliveryFee,
                o.service_fee AS ServiceFee,
                o.tax_amount AS TaxAmount,
                o.grand_total AS GrandTotal
            FROM orders o
            JOIN users u ON u.id = o.user_id
            WHERE {PaidInRange}
            ORDER BY o.paid_at, o.order_number;
            """;
        return (await connection.QueryAsync<SalesTransactionRow>(sql, range)).ToList();
    }

    public async Task<PendingRefundSummary> GetPendingRefundsAsync(string? fulfillmentType)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = $"""
            SELECT COUNT(*)::int AS Days, COALESCE(SUM({SuggestedRefund}), 0) AS Amount
            FROM order_days d
            JOIN orders o ON o.id = d.order_id
            WHERE d.requires_manual_refund AND d.refunded_at IS NULL AND o.paid_at IS NOT NULL
              AND (@FulfillmentType::text IS NULL OR o.fulfillment_type = @FulfillmentType);
            """;
        return await connection.QuerySingleAsync<PendingRefundSummary>(sql, new { FulfillmentType = fulfillmentType });
    }
}
