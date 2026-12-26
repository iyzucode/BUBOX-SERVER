using Bubox.Application.DTOs.Order;
using Bubox.Domain.Constants;
using Bubox.Domain.Interfaces;

namespace Bubox.Application.Services.Export;

/// <summary>Lembar Excel Laporan Penjualan & Tutup Buku.</summary>
public static class SalesReportSheets
{
    private static string FulfillmentLabel(string? code) => code switch
    {
        null => "Semua",
        FulfillmentTypes.Delivery => "Pesan Antar",
        _ => "Ambil Sendiri"
    };

    public static XlsxSheet Summary(SalesReportDto report, string? fulfillment)
    {
        var sheet = new XlsxSheet("Ringkasan",
        [
            new("Keterangan", Width: 34),
            new("Periode ini", XlsxType.Number, 26),
            new("Periode sebelumnya", XlsxType.Number, 26)
        ]);
        var (now, before) = (report.Current, report.Previous);
        sheet.AddRow("Periode", $"{report.DateFrom:dd/MM/yyyy} - {report.DateTo:dd/MM/yyyy}",
            $"{report.PreviousFrom:dd/MM/yyyy} - {report.PreviousTo:dd/MM/yyyy}");
        sheet.AddRow("Cara terima", FulfillmentLabel(fulfillment), FulfillmentLabel(fulfillment));
        sheet.AddRow("Pesanan lunas", now.Orders, before.Orders);
        sheet.AddRow("Porsi terjual (tanggal kirim)", now.Portions, before.Portions);
        sheet.AddRow("Rata-rata per pesanan (Rp)", now.AverageOrder, before.AverageOrder);
        sheet.AddRow("Harga menu (Rp)", now.MenuSales, before.MenuSales);
        sheet.AddRow("Potongan voucher (Rp)", -now.Discount, -before.Discount);
        sheet.AddRow("Refund (Rp)", -now.Refund, -before.Refund);
        sheet.AddRow("Penjualan bersih (Rp)", now.NetSales, before.NetSales);
        sheet.AddRow("Ongkir (Rp)", now.DeliveryFee, before.DeliveryFee);
        sheet.AddRow("Biaya layanan (Rp)", now.ServiceFee, before.ServiceFee);
        sheet.AddRow("Pajak (Rp)", now.Tax, before.Tax);
        sheet.AddRow("Total diterima (Rp)", now.TotalReceived, before.TotalReceived);
        if (now.GrossProfit != null)
        {
            sheet.AddRow("HPP menu (Rp)", -now.Cost, -before.Cost);
            sheet.AddRow("Laba kotor (Rp)", now.GrossProfit, before.GrossProfit);
            sheet.AddRow("Margin laba kotor (%)", MarginPercent(now), MarginPercent(before));
            sheet.AddRow("Porsi tanpa HPP", report.PortionsWithoutCost, null);
        }
        return sheet;
    }

    /// <summary>Ringkasan tutup buku: periode ini, penyesuaian periode lalu, dan hasil akhirnya.</summary>
    public static XlsxSheet Closing(BookClosingDto closing, TimeZoneInfo tz)
    {
        var sheet = new XlsxSheet("Tutup buku",
        [
            new("Keterangan", Width: 34),
            new("Periode ini", XlsxType.Number, 26),
            new("Penyesuaian periode lalu", XlsxType.Number, 26),
            new("Hasil tutup buku", XlsxType.Number, 26)
        ]);
        sheet.AddRow("Periode", $"{closing.DateFrom:dd/MM/yyyy} - {closing.DateTo:dd/MM/yyyy}", null, null);
        sheet.AddRow("Ditutup", $"{SalesPeriod.ToLocal(closing.ClosedAt, tz):dd/MM/yyyy HH:mm}", null, closing.ClosedByName);
        if (closing.Note != null) sheet.AddRow("Catatan", closing.Note, null, null);
        if (closing.ReopenedAt is { } reopenedAt)
        {
            sheet.AddRow("DIBATALKAN", $"{SalesPeriod.ToLocal(reopenedAt, tz):dd/MM/yyyy HH:mm}", closing.ReopenReason, closing.ReopenedByName);
        }

        Add("Pesanan lunas", t => t.Orders);
        Add("Porsi terjual (tanggal kirim)", t => t.Portions);
        Add("Harga menu (Rp)", t => t.MenuSales);
        Add("Potongan voucher (Rp)", t => -t.Discount);
        Add("Refund (Rp)", t => -t.Refund);
        Add("Penjualan bersih (Rp)", t => t.NetSales);
        Add("HPP menu (Rp)", t => -t.Cost);
        Add("Laba kotor (Rp)", t => t.GrossProfit);
        sheet.AddRow("Margin laba kotor (%)", MarginPercent(closing.Totals.Period), null, MarginPercent(closing.Totals.Result));
        Add("Ongkir (Rp)", t => t.DeliveryFee);
        Add("Biaya layanan (Rp)", t => t.ServiceFee);
        Add("Pajak (Rp)", t => t.Tax);
        Add("Total diterima (Rp)", t => t.TotalReceived);
        return sheet;

        void Add(string label, Func<SalesTotalsDto, decimal?> value) => sheet.AddRow(label, value(closing.Totals.Period),
            closing.Totals.Adjustment is { } adjustment ? value(adjustment) : 0m, value(closing.Totals.Result));
    }

    private static decimal? MarginPercent(SalesTotalsDto totals) =>
        totals.NetSales <= 0 ? null : Math.Round((totals.GrossProfit ?? 0) / totals.NetSales * 100, 0, MidpointRounding.AwayFromZero);

    public static XlsxSheet Daily(SalesReportDto report, bool includeProfit)
    {
        List<XlsxColumn> columns =
        [
            new("Tanggal", XlsxType.Date, 15),
            new("Pesanan lunas", XlsxType.Number, 14, Sum: true),
            new("Porsi (tanggal kirim)", XlsxType.Number, 20, Sum: true),
            new("Harga menu (Rp)", XlsxType.Number, 18, Sum: true),
            new("Voucher (Rp)", XlsxType.Number, 16, Sum: true),
            new("Refund (Rp)", XlsxType.Number, 16, Sum: true),
            new("Penjualan bersih (Rp)", XlsxType.Number, 22, Sum: true)
        ];
        if (includeProfit) columns.Add(new("Laba kotor (Rp)", XlsxType.Number, 18, Sum: true));

        var sheet = new XlsxSheet("Per hari", columns);
        foreach (var d in report.Daily)
        {
            List<object?> row = [d.Date, d.Orders, d.Portions, d.MenuSales, d.Discount, d.Refund, d.NetSales];
            if (includeProfit) row.Add(d.GrossProfit);
            sheet.AddRow([.. row]);
        }
        return sheet;
    }

    public static XlsxSheet Menus(SalesReportDto report, bool includeProfit)
    {
        List<XlsxColumn> columns =
        [
            new("Menu", Width: 36),
            new("Kategori", Width: 20),
            new("Porsi", XlsxType.Number, 10, Sum: true),
            new("Harga menu (Rp)", XlsxType.Number, 18, Sum: true),
            new("Menu aktif", Width: 12)
        ];
        if (includeProfit) columns.Add(new("Laba sebelum voucher (Rp)", XlsxType.Number, 26, Sum: true));

        var sheet = new XlsxSheet("Per menu", columns);
        foreach (var m in report.Menus)
        {
            List<object?> row = [m.MenuName, m.CategoryName, m.Portions, m.Sales, m.IsActive ? "Ya" : "Tidak"];
            if (includeProfit) row.Add(m.GrossProfit is { } profit ? profit : m.Portions > 0 ? "HPP belum diisi" : null);
            sheet.AddRow([.. row]);
        }
        return sheet;
    }

    public static XlsxSheet Transactions(IReadOnlyList<SalesTransactionRow> rows, TimeZoneInfo tz)
    {
        var sheet = new XlsxSheet("Transaksi",
        [
            new("Dibayar pada", XlsxType.DateTime, 18),
            new("No. pesanan", Width: 24),
            new("Pelanggan", Width: 24),
            new("Cara terima", Width: 14),
            new("Voucher", Width: 14),
            new("Harga menu (Rp)", XlsxType.Number, 18, Sum: true),
            new("Potongan voucher (Rp)", XlsxType.Number, 22, Sum: true),
            new("Ongkir (Rp)", XlsxType.Number, 14, Sum: true),
            new("Biaya layanan (Rp)", XlsxType.Number, 18, Sum: true),
            new("Pajak (Rp)", XlsxType.Number, 14, Sum: true),
            new("Total dibayar (Rp)", XlsxType.Number, 18, Sum: true)
        ]);
        foreach (var r in rows)
        {
            sheet.AddRow(SalesPeriod.ToLocal(r.PaidAt, tz), r.OrderNumber, r.CustomerName, FulfillmentLabel(r.FulfillmentType), r.VoucherCode,
                r.Subtotal, r.DiscountAmount, r.DeliveryFee, r.ServiceFee, r.TaxAmount, r.GrandTotal);
        }
        return sheet;
    }

    public static XlsxSheet Refunds(IReadOnlyList<SalesRefundRow> rows, TimeZoneInfo tz)
    {
        var sheet = new XlsxSheet("Refund",
        [
            new("Direfund pada", XlsxType.DateTime, 18),
            new("No. pesanan", Width: 24),
            new("Pelanggan", Width: 24),
            new("Tanggal kirim", XlsxType.Date, 14),
            new("Nominal (Rp)", XlsxType.Number, 16, Sum: true),
            new("Keterangan nominal", Width: 20),
            new("Catatan", Width: 36)
        ]);
        foreach (var r in rows)
        {
            sheet.AddRow(SalesPeriod.ToLocal(r.RefundedAt, tz), r.OrderNumber, r.CustomerName, OrderMapper.ToDateOnly(r.DeliveryDate),
                r.Amount, r.IsEstimated ? "Perkiraan" : "Tercatat", r.Note);
        }
        return sheet;
    }
}
