-- HPP (harga pokok) per porsi untuk menghitung laba kotor di Laporan Penjualan.
--
-- menus.cost_price      = HPP yang berlaku sekarang; NULL = belum diisi.
-- order_items.unit_cost = HPP saat pesanan dibuat, tidak ikut berubah bila HPP menu diubah (sama seperti harga).
--   NULL = HPP menu belum diisi saat dipesan; terisi otomatis saat HPP menu itu pertama kali diisi.
--
-- Hanya Owner & Super Admin yang boleh melihatnya: jangan ikutkan di query menu / pesanan untuk pelanggan & admin.

ALTER TABLE menus ADD COLUMN IF NOT EXISTS cost_price NUMERIC(12,2) NULL CHECK (cost_price >= 0);
ALTER TABLE order_items ADD COLUMN IF NOT EXISTS unit_cost NUMERIC(12,2) NULL CHECK (unit_cost >= 0);
