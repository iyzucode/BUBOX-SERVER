-- Pengetahuan: materi PDF yang diatur admin dan tampil di menu Profil > Pengetahuan (tanpa login).
--
-- PDF disimpan di database seperti gambar beranda, supaya tidak butuh volume file terpisah saat deploy.
-- file_updated_at dipakai sebagai versi URL PDF (cache-busting); hanya berubah saat PDF-nya diganti.

CREATE TABLE IF NOT EXISTS knowledges (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    title VARCHAR(100) NOT NULL,
    file_name VARCHAR(150) NOT NULL,
    file_size INT NOT NULL,
    file_data BYTEA NOT NULL,
    file_updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    sort_order INT NOT NULL DEFAULT 0,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_by UUID NULL REFERENCES users(id) ON DELETE SET NULL,
    updated_by UUID NULL REFERENCES users(id) ON DELETE SET NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- PDF sudah terkompresi: simpan apa adanya agar baca/tulis lebih cepat
ALTER TABLE knowledges ALTER COLUMN file_data SET STORAGE EXTERNAL;
