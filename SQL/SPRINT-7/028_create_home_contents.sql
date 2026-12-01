-- Konten beranda yang diatur admin:
--   NEWS        : "Info terbaru"   → carousel banner (gambar saja)
--   PRIDE       : "Kebanggaan kami" → gambar saja
--   TESTIMONIAL : "Testimoni"       → foto + nama (title) + kutipan (body)
--   POPUP       : pop-up promo (ditambahkan di 029)
--   ABOUT       : "Tentang kami", teks saja (ditambahkan di 030)
--
-- Gambar disimpan di database (sudah diperkecil di aplikasi admin) seperti user_avatars, supaya tidak
-- butuh volume file terpisah saat deploy. updated_at dipakai sebagai versi URL gambar (cache-busting).

CREATE TABLE IF NOT EXISTS home_contents (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    section VARCHAR(20) NOT NULL CHECK (section IN ('NEWS', 'PRIDE', 'TESTIMONIAL')),
    title VARCHAR(60) NULL,
    body VARCHAR(280) NULL,
    image_content_type VARCHAR(20) NOT NULL,
    image_data BYTEA NOT NULL,
    sort_order INT NOT NULL DEFAULT 0,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_by UUID NULL REFERENCES users(id) ON DELETE SET NULL,
    updated_by UUID NULL REFERENCES users(id) ON DELETE SET NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_home_contents_section_sort ON home_contents (section, sort_order);
