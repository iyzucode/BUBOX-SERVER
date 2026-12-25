-- Pencatatan refund untuk pembayaran yang "perlu ditinjau".
--
-- needs_review (sudah ada) = uang masuk tetapi pesanannya tidak jadi (dibayar setelah pesanan batal / kedaluwarsa,
-- atau nominalnya tidak sama). Sebelumnya tanda ini tidak pernah bisa ditutup.
-- Kolom baru mencatat bahwa admin sudah mengembalikan uangnya: kapan, oleh siapa, dan catatannya.
-- Setelah ditandai: needs_review = FALSE dan review_note tetap disimpan sebagai riwayat.

ALTER TABLE payments ADD COLUMN IF NOT EXISTS refunded_at TIMESTAMPTZ NULL;
ALTER TABLE payments ADD COLUMN IF NOT EXISTS refunded_by UUID NULL REFERENCES users(id) ON DELETE SET NULL;
ALTER TABLE payments ADD COLUMN IF NOT EXISTS refund_note VARCHAR(300) NULL;
