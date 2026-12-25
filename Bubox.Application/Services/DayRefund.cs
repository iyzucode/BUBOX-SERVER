namespace Bubox.Application.Services;

/// <summary>Nominal refund satu hari kirim yang dibatalkan setelah dibayar.</summary>
public static class DayRefund
{
    /// <summary>
    /// Saran nominal: harga menu hari itu dikurangi bagian vouchernya. Ongkir & biaya layanan tidak termasuk;
    /// admin bisa mengubahnya saat menandai refund. Rumus yang sama dipakai SalesReportRepository.
    /// </summary>
    public static decimal Suggest(decimal daySubtotal, decimal orderSubtotal, decimal orderDiscount) =>
        Math.Round(
            daySubtotal - (orderSubtotal == 0 ? 0 : orderDiscount * daySubtotal / orderSubtotal),
            0, MidpointRounding.AwayFromZero);
}
