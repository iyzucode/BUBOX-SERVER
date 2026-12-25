namespace Bubox.Domain.Interfaces;

/// <summary>
/// Satu periode dalam dua bentuk: [FromUtc, ToUtc) untuk waktu bayar & refund, [DateFrom, DateTo] (inklusif)
/// untuk tanggal kirim.
/// </summary>
public sealed record SalesReportRange(
    DateTime FromUtc, DateTime ToUtc, DateTime DateFrom, DateTime DateTo, string TimeZoneId, string? FulfillmentType);

/// <summary>Pesanan yang dibayar pada satu tanggal.</summary>
public class SalesDayRow
{
    public DateTime Date { get; set; }
    public int Orders { get; set; }
    public decimal MenuSales { get; set; }
    public decimal Discount { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal Tax { get; set; }
}

/// <summary>Porsi dari pesanan lunas yang dijadwalkan kirim pada satu tanggal.</summary>
public class SalesPortionRow
{
    public DateTime Date { get; set; }
    public int Portions { get; set; }
}

/// <summary>HPP pesanan yang dibayar pada satu tanggal, tanpa hari yang dibatalkan.</summary>
public class SalesCostRow
{
    public DateTime Date { get; set; }
    public decimal Cost { get; set; }
    /// <summary>Porsi yang HPP-nya belum diisi (terhitung nol di Cost).</summary>
    public int PortionsWithoutCost { get; set; }
}

/// <summary>Satu refund hari kirim. IsEstimated = nominal tidak tercatat (data lama), dihitung dari subtotal hari.</summary>
public class SalesRefundRow
{
    public DateTime RefundedAt { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public DateTime DeliveryDate { get; set; }
    public decimal Amount { get; set; }
    public bool IsEstimated { get; set; }
    public string? Note { get; set; }
}

public class SalesMenuRow
{
    public Guid MenuId { get; set; }
    public string MenuName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public int Portions { get; set; }
    public decimal Sales { get; set; }
    /// <summary>Null = tidak ada porsi, atau ada porsi yang HPP-nya belum diisi.</summary>
    public decimal? Cost { get; set; }
    public bool IsActive { get; set; }
}

public class SalesTransactionRow
{
    public DateTime PaidAt { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string FulfillmentType { get; set; } = string.Empty;
    public string? VoucherCode { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal GrandTotal { get; set; }
}

public class PendingRefundSummary
{
    public int Days { get; set; }
    public decimal Amount { get; set; }
}

public interface ISalesReportRepository
{
    /// <summary>Uang masuk per tanggal bayar.</summary>
    Task<IReadOnlyList<SalesDayRow>> GetDailySalesAsync(SalesReportRange range);
    /// <summary>Porsi per tanggal kirim, tanpa hari yang dibatalkan.</summary>
    Task<IReadOnlyList<SalesPortionRow>> GetDailyPortionsAsync(SalesReportRange range);
    /// <summary>HPP per tanggal bayar, sejajar dengan GetDailySalesAsync.</summary>
    Task<IReadOnlyList<SalesCostRow>> GetDailyCostsAsync(SalesReportRange range);
    Task<IReadOnlyList<SalesRefundRow>> GetRefundsAsync(SalesReportRange range);
    /// <summary>Porsi per menu menurut tanggal kirim, ditambah menu aktif yang tidak terjual.</summary>
    Task<IReadOnlyList<SalesMenuRow>> GetMenuSalesAsync(SalesReportRange range);
    Task<IReadOnlyList<SalesTransactionRow>> GetTransactionsAsync(SalesReportRange range);
    Task<PendingRefundSummary> GetPendingRefundsAsync(string? fulfillmentType);
}
