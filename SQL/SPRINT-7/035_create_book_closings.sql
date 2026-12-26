-- Tutup buku: hasil Laporan Penjualan & laba kotor satu periode yang disimpan permanen.
--
-- result = angka akhir (periode ini, penyesuaian periode lalu, hasil); detail = laporan lengkap per hari, per menu,
--   transaksi, dan refund. Keduanya salinan saat ditutup: perubahan HPP, menu, atau pesanan sesudahnya tidak mengubahnya.
-- Perubahan pada periode yang sudah ditutup masuk sebagai penyesuaian di tutup buku berikutnya.
-- Tutup buku yang dibatalkan (reopened_at terisi) tetap disimpan sebagai riwayat.

CREATE TABLE IF NOT EXISTS book_closings (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    date_from DATE NOT NULL,
    date_to DATE NOT NULL,
    result JSONB NOT NULL,
    detail JSONB NOT NULL,
    note VARCHAR(300) NULL,
    closed_at TIMESTAMPTZ NOT NULL,
    closed_by UUID NULL REFERENCES users(id) ON DELETE SET NULL,
    closed_by_name VARCHAR(255) NOT NULL,
    reopened_at TIMESTAMPTZ NULL,
    reopened_by UUID NULL REFERENCES users(id) ON DELETE SET NULL,
    reopened_by_name VARCHAR(255) NULL,
    reopen_reason VARCHAR(300) NULL,
    CONSTRAINT chk_book_closings_range CHECK (date_to >= date_from),
    -- Satu tanggal hanya boleh ada di satu tutup buku yang berlaku
    CONSTRAINT ex_book_closings_overlap EXCLUDE USING gist (daterange(date_from, date_to, '[]') WITH &&)
        WHERE (reopened_at IS NULL)
);
