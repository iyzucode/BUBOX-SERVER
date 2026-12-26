using System.Text.Json.Serialization;

namespace Bubox.Application.DTOs.Order;

/// <summary>Kriteria Laporan Penjualan. Periode berlaku untuk tanggal bayar, tanggal refund, dan (porsi) tanggal kirim.</summary>
public record SalesReportRequest(
    DateOnly? DateFrom = null,
    DateOnly? DateTo = null,
    /// <summary>DELIVERY, PICKUP, atau kosong (semua).</summary>
    string? Fulfillment = null
);

/// <summary>
/// Angka utama satu periode. NetSales = MenuSales − Discount − Refund;
/// TotalReceived = NetSales + DeliveryFee + ServiceFee + Tax.
/// </summary>
public record SalesTotalsDto(
    int Orders,
    /// <summary>Porsi pesanan lunas menurut tanggal kirim, tanpa hari yang dibatalkan.</summary>
    int Portions,
    decimal MenuSales,
    decimal Discount,
    /// <summary>Refund yang dilakukan di periode ini (menurut tanggal refund).</summary>
    decimal Refund,
    decimal NetSales,
    /// <summary>(MenuSales − Discount) / Orders: refund tidak ikut karena bisa berasal dari pesanan periode lain.</summary>
    decimal AverageOrder,
    decimal DeliveryFee,
    decimal ServiceFee,
    decimal Tax,
    decimal TotalReceived,
    /// <summary>HPP porsi dari pesanan yang dibayar di periode ini, tanpa hari yang dibatalkan. Null = tidak berhak melihat.</summary>
    decimal? Cost,
    /// <summary>NetSales − Cost. Null = tidak berhak melihat.</summary>
    decimal? GrossProfit
)
{
    public static SalesTotalsDto Create(
        int orders, int portions, decimal menuSales, decimal discount, decimal refund,
        decimal deliveryFee, decimal serviceFee, decimal tax, decimal? cost)
    {
        var net = menuSales - discount - refund;
        return new SalesTotalsDto(
            orders, portions, menuSales, discount, refund, net,
            AverageOrder: orders <= 0 ? 0 : Math.Round((menuSales - discount) / orders, 0, MidpointRounding.AwayFromZero),
            deliveryFee, serviceFee, tax,
            TotalReceived: net + deliveryFee + serviceFee + tax,
            Cost: cost,
            GrossProfit: net - cost);
    }

    public SalesTotalsDto Plus(SalesTotalsDto other) => Combine(other, 1);
    public SalesTotalsDto Minus(SalesTotalsDto other) => Combine(other, -1);

    private SalesTotalsDto Combine(SalesTotalsDto o, int sign) => Create(
        Orders + sign * o.Orders, Portions + sign * o.Portions, MenuSales + sign * o.MenuSales, Discount + sign * o.Discount,
        Refund + sign * o.Refund, DeliveryFee + sign * o.DeliveryFee, ServiceFee + sign * o.ServiceFee, Tax + sign * o.Tax,
        Cost + sign * o.Cost);

    [JsonIgnore]
    public bool IsZero => this == Create(0, 0, 0, 0, 0, 0, 0, 0, Cost.HasValue ? 0 : null);
}

/// <summary>Semua angka menurut tanggal bayar / refund, kecuali Portions menurut tanggal kirim.</summary>
public record SalesDailyDto(
    DateOnly Date,
    int Orders,
    int Portions,
    decimal MenuSales,
    decimal Discount,
    decimal Refund,
    decimal NetSales,
    decimal? GrossProfit
);

public record SalesMenuDto(
    Guid MenuId,
    string MenuName,
    string CategoryName,
    int Portions,
    /// <summary>Harga menu × porsi, sebelum voucher.</summary>
    decimal Sales,
    bool IsActive,
    /// <summary>Sales − HPP, sebelum voucher. Null = tidak berhak melihat, atau ada porsi yang HPP-nya belum diisi.</summary>
    decimal? GrossProfit
);

public record SalesReportDto(
    DateOnly DateFrom,
    DateOnly DateTo,
    /// <summary>Periode pembanding: sepanjang periode ini, tepat sebelumnya.</summary>
    DateOnly PreviousFrom,
    DateOnly PreviousTo,
    SalesTotalsDto Current,
    SalesTotalsDto Previous,
    /// <summary>Satu baris per tanggal, termasuk tanggal tanpa penjualan.</summary>
    IReadOnlyList<SalesDailyDto> Daily,
    /// <summary>Menu terjual + menu aktif yang belum terjual (0 porsi), terbanyak dulu.</summary>
    IReadOnlyList<SalesMenuDto> Menus,
    /// <summary>Refund yang belum dilakukan (semua periode); belum mengurangi penjualan.</summary>
    int PendingRefundDays,
    decimal PendingRefundAmount,
    /// <summary>Refund di periode ini yang nominalnya perkiraan (data lama tanpa nominal).</summary>
    int EstimatedRefunds,
    /// <summary>Porsi yang ikut dihitung di laba periode ini tetapi HPP-nya belum diisi. Null = tidak berhak melihat laba.</summary>
    int? PortionsWithoutCost
);
