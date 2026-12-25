-- Nominal refund per hari kirim + indeks untuk Laporan Penjualan.
--
-- Sebelumnya order_days hanya mencatat BAHWA refund sudah dilakukan (refunded_at), bukan berapa nominalnya.
-- refund_amount NULL pada hari yang sudah direfund = data lama; laporan memakai perkiraan: subtotal hari itu
-- dikurangi bagian vouchernya (ongkir & biaya layanan tidak termasuk).

ALTER TABLE order_days ADD COLUMN IF NOT EXISTS refund_amount NUMERIC(12,2) NULL CHECK (refund_amount >= 0);

-- Laporan penjualan: uang masuk menurut tanggal bayar, refund menurut tanggal refund
CREATE INDEX IF NOT EXISTS idx_orders_paid_at ON orders (paid_at) WHERE paid_at IS NOT NULL;
CREATE INDEX IF NOT EXISTS idx_order_days_refunded_at ON order_days (refunded_at) WHERE refunded_at IS NOT NULL;
