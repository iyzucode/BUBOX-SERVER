-- Bagian "Tentang kami" (ABOUT, dari 030) tidak jadi dipakai: hapus datanya dan kembalikan aturan tabel
-- seperti sebelum 030 (semua konten wajib bergambar, bagian hanya NEWS/PRIDE/TESTIMONIAL/POPUP).

DELETE FROM home_contents WHERE section = 'ABOUT';

ALTER TABLE home_contents DROP CONSTRAINT IF EXISTS chk_home_contents_image;
ALTER TABLE home_contents DROP CONSTRAINT IF EXISTS home_contents_section_check;
ALTER TABLE home_contents ADD CONSTRAINT home_contents_section_check
  CHECK (section IN ('NEWS', 'PRIDE', 'TESTIMONIAL', 'POPUP'));

ALTER TABLE home_contents ALTER COLUMN image_content_type SET NOT NULL;
ALTER TABLE home_contents ALTER COLUMN image_data SET NOT NULL;
