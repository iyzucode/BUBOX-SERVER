-- "Tentang kami" di beranda: bagian baru ABOUT di home_contents berupa teks saja (body), tanpa gambar.
-- Gambar jadi opsional di tabel, tetapi tetap wajib untuk semua bagian selain ABOUT.
-- Yang tampil di beranda hanya teks ABOUT aktif dengan urutan paling atas.

ALTER TABLE home_contents ALTER COLUMN image_content_type DROP NOT NULL;
ALTER TABLE home_contents ALTER COLUMN image_data DROP NOT NULL;

ALTER TABLE home_contents DROP CONSTRAINT IF EXISTS home_contents_section_check;
ALTER TABLE home_contents ADD CONSTRAINT home_contents_section_check
    CHECK (section IN ('NEWS', 'PRIDE', 'TESTIMONIAL', 'POPUP', 'ABOUT'));

ALTER TABLE home_contents DROP CONSTRAINT IF EXISTS chk_home_contents_image;
ALTER TABLE home_contents ADD CONSTRAINT chk_home_contents_image
    CHECK (section = 'ABOUT' OR (image_content_type IS NOT NULL AND image_data IS NOT NULL));
